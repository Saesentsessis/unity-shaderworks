using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Counts one pass's variants and the kept ones from the patterns, without visiting the variants: the preview's
	/// counter for large passes. Its cost depends on the number of patterns and groups, not on the number of variants.
	/// </summary>
	/// <remarks>
	/// <b>Boxes.</b> A pattern restricted to the pass's groups is a box: a set of values per group, holding the product of
	/// their counts in variants. The kept variants are the union of the keep boxes minus the union of the exclude boxes.
	/// The job turns the keep boxes into disjoint ones (each new box minus the ones before), subtracts every exclude box,
	/// and sums the products. A box minus another splits into at most one box per group.
	/// <para>
	/// Patterns that overlap in many ways can multiply the boxes; past <see cref="MaxBoxes"/> boxes or
	/// <see cref="MaxSubtractions"/> box subtractions the job stops and sets <see cref="Overflowed"/>, and the caller counts
	/// another way. Counts saturate at <c>long.MaxValue</c>.
	/// </para>
	/// </remarks>
	[BurstCompile]
	internal struct CountVariantsByBoxesJob : IJob
	{
		private static long MultiplySaturated(long a, long b) => b != 0 && a > long.MaxValue / b ? long.MaxValue : a * b;

		private static long AddSaturated(long a, long b) => a > long.MaxValue - b ? long.MaxValue : a + b;

		private static void Swap(ref NativeList<VariantBits> a, ref NativeList<VariantBits> b)
		{
			var swap = a;
			a = b;
			b = swap;
		}

		/// <summary>
		/// Per group the pass declares: first bit (x) and value count (y).
		/// </summary>
		[ReadOnly] public NativeArray<int2> Groups;

		[ReadOnly] public NativeArray<VariantBits> KeepPatterns;

		/// <summary>
		/// The exclusions that apply to the pass.
		/// </summary>
		[ReadOnly] public NativeArray<VariantBits> ExcludePatterns;

		/// <summary>
		/// The most disjoint boxes the job keeps before giving up.
		/// </summary>
		public int MaxBoxes;

		/// <summary>
		/// The most box subtractions the job does before giving up (bounds its time when few boxes split many times).
		/// </summary>
		public long MaxSubtractions;

		/// <summary>
		/// Variants of the pass and kept ones; not valid when <see cref="Overflowed"/>.
		/// </summary>
		[WriteOnly] public NativeReference<VariantCounts> Counts;

		/// <summary>
		/// Whether the boxes went past <see cref="MaxBoxes"/> or the subtractions past <see cref="MaxSubtractions"/>.
		/// </summary>
		[WriteOnly] public NativeReference<bool> Overflowed;

		public void Execute()
		{
			var declared = default(VariantBits);
			var total = 1L;
			for (var g = 0; g < Groups.Length; g++)
			{
				var group = Groups[g];
				declared.SetRange(group.x, group.y, ulong.MaxValue);
				total = MultiplySaturated(total, group.y);
			}

			var boxes = new NativeList<VariantBits>(16, Allocator.Temp);
			var pieces = new NativeList<VariantBits>(16, Allocator.Temp);
			var next = new NativeList<VariantBits>(16, Allocator.Temp);
			var budget = MaxSubtractions;

			var overflowed = AddKeepBoxes(declared, ref boxes, ref pieces, ref next, ref budget)
			                 || SubtractExcludeBoxes(declared, ref boxes, ref next, ref budget);

			var kept = 0L;
			for (var b = 0; b < boxes.Length && overflowed == false; b++)
				kept = AddSaturated(kept, Product(boxes[b]));

			Counts.Value = new VariantCounts(total, kept, 0);
			Overflowed.Value = overflowed;
		}

		/// <summary>
		/// The keep boxes, made disjoint: each new box minus every box before it. True when a limit was hit.
		/// </summary>
		private readonly bool AddKeepBoxes(in VariantBits declared, ref NativeList<VariantBits> boxes,
			ref NativeList<VariantBits> pieces, ref NativeList<VariantBits> next, ref long budget)
		{
			for (var p = 0; p < KeepPatterns.Length; p++)
			{
				var keep = KeepPatterns[p] & declared;
				if (IsEmpty(keep))
					continue;

				pieces.Clear();
				pieces.Add(keep);
				var before = boxes.Length;
				for (var b = 0; b < before && pieces.Length > 0; b++)
				{
					next.Clear();
					budget -= pieces.Length;
					for (var i = 0; i < pieces.Length; i++)
						Subtract(pieces[i], boxes[b], ref next);

					Swap(ref pieces, ref next);
					if (budget < 0 || boxes.Length + pieces.Length > MaxBoxes)
						return true;
				}

				boxes.AddRange(pieces.AsArray());
				if (boxes.Length > MaxBoxes)
					return true;
			}

			return false;
		}

		/// <summary>
		/// The disjoint boxes minus every exclude box. True when a limit was hit.
		/// </summary>
		private readonly bool SubtractExcludeBoxes(in VariantBits declared, ref NativeList<VariantBits> boxes,
			ref NativeList<VariantBits> next, ref long budget)
		{
			for (var e = 0; e < ExcludePatterns.Length; e++)
			{
				var exclude = ExcludePatterns[e] & declared;
				if (IsEmpty(exclude))
					continue;

				next.Clear();
				budget -= boxes.Length;
				for (var b = 0; b < boxes.Length; b++)
					Subtract(boxes[b], exclude, ref next);

				Swap(ref boxes, ref next);
				if (budget < 0 || boxes.Length > MaxBoxes)
					return true;
			}

			return false;
		}

		/// <summary>
		/// Whether the box holds no variant: some declared group has no value left. With no groups, a box holds the one
		/// variant without keywords.
		/// </summary>
		private readonly bool IsEmpty(in VariantBits box)
		{
			for (var g = 0; g < Groups.Length; g++)
			{
				if (box.GetRange(Groups[g].x, Groups[g].y) == 0UL)
					return true;
			}

			return false;
		}

		private readonly long Product(in VariantBits box)
		{
			var product = 1L;
			for (var g = 0; g < Groups.Length; g++)
				product = MultiplySaturated(product, math.countbits(box.GetRange(Groups[g].x, Groups[g].y)));

			return product;
		}

		/// <summary>
		/// Appends <paramref name="a"/> minus <paramref name="b"/> as disjoint boxes: per group in turn, the values of a
		/// not in b there, with the groups before it narrowed to the shared values.
		/// </summary>
		private readonly void Subtract(in VariantBits a, in VariantBits b, ref NativeList<VariantBits> output)
		{
			if (IsEmpty(a & b))
			{
				output.Add(a);
				return;
			}

			var prefix = a;
			for (var g = 0; g < Groups.Length; g++)
			{
				var start = Groups[g].x;
				var count = Groups[g].y;
				var aValues = a.GetRange(start, count);
				var bValues = b.GetRange(start, count);

				var outside = aValues & ~bValues;
				if (outside != 0UL)
				{
					var piece = prefix;
					piece.SetRange(start, count, outside);
					output.Add(piece);
				}

				prefix.SetRange(start, count, aValues & bValues);
			}
		}
	}
}
