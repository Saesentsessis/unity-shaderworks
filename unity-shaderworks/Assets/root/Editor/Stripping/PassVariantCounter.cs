using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Counts one pass's variants and the kept ones for the preview, with whichever counter is cheaper: small passes are
	/// enumerated (<see cref="CountVariantsJob"/>); larger ones are counted from their patterns
	/// (<see cref="CountVariantsByBoxesJob"/>), falling back to enumeration when the patterns overlap into too many boxes,
	/// up to <see cref="CountLimits.EnumerationCeiling"/>.
	/// </summary>
	/// <remarks>
	/// Counting the union of patterns is as hard as counting a DNF formula's solutions in general, so no counter is fast
	/// on every input: enumeration costs ~15-75 ns per variant (Burst, i5-11400F), box counting microseconds for a handful
	/// of patterns but more than enumeration once many patterns overlap. The limits keep a failed box attempt short.
	/// </remarks>
	internal static class PassVariantCounter
	{
		/// <summary>
		/// The pass's variants and kept ones with the preview's limits; false (and only the variants) when the pass can be
		/// counted neither way.
		/// </summary>
		public static bool TryCount(NativeArray<int2> groups, NativeArray<VariantBits> keep, NativeArray<VariantBits> exclude,
			out VariantCounts result)
			=> Count(groups, keep, exclude, CountLimits.Default, out result) != CountMethod.Uncounted;

		/// <summary>
		/// Counts with <paramref name="limits"/> and says how; for <see cref="CountMethod.Uncounted"/>, only
		/// <c>result.Variants</c> is known.
		/// </summary>
		public static CountMethod Count(NativeArray<int2> groups, NativeArray<VariantBits> keep, NativeArray<VariantBits> exclude,
			in CountLimits limits, out VariantCounts result)
		{
			var variants = VariantsOf(groups);
			var counts = new NativeReference<VariantCounts>(Allocator.TempJob);
			try
			{
				var triedBoxes = variants > limits.EnumerationLimit;
				if (triedBoxes && TryCountByBoxes(groups, keep, exclude, limits, counts))
				{
					result = counts.Value;
					return CountMethod.Boxes;
				}

				if (variants > limits.EnumerationCeiling)
				{
					result = new VariantCounts(variants, 0, 0);
					return CountMethod.Uncounted;
				}

				new CountVariantsJob { Groups = groups, KeepPatterns = keep, ExcludePatterns = exclude, Counts = counts }.Run();
				result = counts.Value;
				return triedBoxes ? CountMethod.BoxesThenEnumerated : CountMethod.Enumerated;
			}
			finally
			{
				counts.Dispose();
			}
		}

		/// <summary>
		/// The product of the groups' value counts (1 without groups), saturating at <c>long.MaxValue</c>.
		/// </summary>
		public static long VariantsOf(NativeArray<int2> groups)
		{
			var variants = 1L;
			foreach (var group in groups)
				variants = group.y != 0 && variants > long.MaxValue / group.y ? long.MaxValue : variants * group.y;

			return variants;
		}

		private static bool TryCountByBoxes(NativeArray<int2> groups, NativeArray<VariantBits> keep, NativeArray<VariantBits> exclude,
			in CountLimits limits, NativeReference<VariantCounts> counts)
		{
			var overflowed = new NativeReference<bool>(Allocator.TempJob);
			try
			{
				new CountVariantsByBoxesJob
				{
					Groups = groups,
					KeepPatterns = keep,
					ExcludePatterns = exclude,
					MaxBoxes = limits.MaxBoxes,
					MaxSubtractions = limits.MaxSubtractions,
					Counts = counts,
					Overflowed = overflowed
				}.Run();

				return overflowed.Value == false;
			}
			finally
			{
				overflowed.Dispose();
			}
		}
	}
}
