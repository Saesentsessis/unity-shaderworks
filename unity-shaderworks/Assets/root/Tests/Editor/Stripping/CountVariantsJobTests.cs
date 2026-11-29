using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The preview's Burst enumeration agrees with a plain managed one.
	/// </summary>
	public class CountVariantsJobTests
	{
		[Test]
		public void Count_MatchesManagedEnumeration()
		{
			var a = SchemaTests.Group("a", 4);
			var b = SchemaTests.Group("b", 1);
			var c = SchemaTests.Group("c", 5);
			var schema = new ShaderKeywordSchema("s", "Hidden/Test", "Test", new[] { a, b, c });

			var keep = new[]
			{
				schema.WithValues(schema.WithValue(schema.AllValues, a, 2), c, 0b110UL),
				schema.WithValue(schema.AllValues, b, 1)
			};
			var exclude = new[] { schema.WithValue(schema.WithValue(schema.AllValues, b, 1), c, 3) };

			var expected = 0L;
			for (var va = 0; va < a.Count; va++)
			for (var vb = 0; vb < b.Count; vb++)
			for (var vc = 0; vc < c.Count; vc++)
			{
				var variant = default(VariantBits);
				variant.Set(schema.BitOf(0, va));
				variant.Set(schema.BitOf(1, vb));
				variant.Set(schema.BitOf(2, vc));
				if (VariantMatching.IsKept(variant, keep, exclude))
					expected++;
			}

			var groups = new NativeArray<int2>(new[]
			{
				new int2(schema.OffsetOf(0), a.Count), new int2(schema.OffsetOf(1), b.Count), new int2(schema.OffsetOf(2), c.Count)
			}, Allocator.TempJob);
			var keepPatterns = new NativeArray<VariantBits>(keep, Allocator.TempJob);
			var excludePatterns = new NativeArray<VariantBits>(exclude, Allocator.TempJob);
			var counts = new NativeReference<VariantCounts>(Allocator.TempJob);

			try
			{
				new CountVariantsJob { Groups = groups, KeepPatterns = keepPatterns, ExcludePatterns = excludePatterns, Counts = counts }.Run();

				Assert.AreEqual(a.Count * b.Count * c.Count, counts.Value.Variants);
				Assert.AreEqual(expected, counts.Value.Kept);
				Assert.Greater(expected, 0);
			}
			finally
			{
				groups.Dispose();
				keepPatterns.Dispose();
				excludePatterns.Dispose();
				counts.Dispose();
			}
		}

		[Test]
		public void Count_OfAPassWithoutGroups_IsOneVariant()
		{
			var schema = new ShaderKeywordSchema("s", "Hidden/Test", "Test", new[] { SchemaTests.Group("a", 1) });
			var groups = new NativeArray<int2>(0, Allocator.TempJob);
			var keep = new NativeArray<VariantBits>(new[] { schema.AllValues }, Allocator.TempJob);
			var exclude = new NativeArray<VariantBits>(0, Allocator.TempJob);
			var counts = new NativeReference<VariantCounts>(Allocator.TempJob);

			try
			{
				new CountVariantsJob { Groups = groups, KeepPatterns = keep, ExcludePatterns = exclude, Counts = counts }.Run();
				Assert.AreEqual(1, counts.Value.Variants);
				Assert.AreEqual(1, counts.Value.Kept);
			}
			finally
			{
				groups.Dispose();
				keep.Dispose();
				exclude.Dispose();
				counts.Dispose();
			}
		}

		/// <summary>
		/// Every variant of the declared groups, built one at a time from scratch (the reference the incremental job
		/// must agree with).
		/// </summary>
		private static long ReferenceKept(int2[] groups, VariantBits[] keep, VariantBits[] exclude)
		{
			long kept = 0;
			var digits = new int[groups.Length];
			while (true)
			{
				var variant = default(VariantBits);
				for (var g = 0; g < groups.Length; g++)
					variant.Set(groups[g].x + digits[g]);

				if (VariantMatching.IsKept(variant, keep, exclude))
					kept++;

				var carry = 0;
				for (; carry < groups.Length; carry++)
				{
					if (++digits[carry] < groups[carry].y)
						break;

					digits[carry] = 0;
				}

				if (carry == groups.Length)
					return kept;
			}
		}

		[Test]
		public void IncrementalEnumeration_MatchesAFreshBuildOfEveryVariant()
		{
			var random = new System.Random(99);
			for (var round = 0; round < 200; round++)
			{
				// A filler group pushes the declared ones into later words; size-1 groups exercise the carry.
				var groupCount = random.Next(1, 6);
				var list = new System.Collections.Generic.List<KeywordGroup> { SchemaTests.Group("filler", random.Next(0, 63)) };
				for (var g = 0; g < groupCount; g++)
					list.Add(SchemaTests.Group("g" + g, random.Next(0, 4)));
				var schema = new ShaderKeywordSchema("radix", "Hidden/Test", "Test", list.ToArray());

				var groups = new int2[groupCount];
				for (var g = 0; g < groupCount; g++)
					groups[g] = new int2(schema.OffsetOf(g + 1), list[g + 1].Count);

				var keep = new VariantBits[random.Next(0, 4)];
				for (var p = 0; p < keep.Length; p++)
				{
					var pattern = schema.AllValues;
					for (var g = 1; g < list.Count; g++)
					{
						if (random.NextDouble() < 0.5)
							pattern = schema.WithValue(pattern, list[g], random.Next(list[g].Count));
					}

					keep[p] = pattern;
				}

				var exclude = random.NextDouble() < 0.5
					? new[] { schema.WithValue(schema.AllValues, list[1], 0) }
					: new VariantBits[0];

				var declared = new NativeArray<int2>(groups, Allocator.TempJob);
				var keepPatterns = new NativeArray<VariantBits>(keep, Allocator.TempJob);
				var excludePatterns = new NativeArray<VariantBits>(exclude, Allocator.TempJob);
				var counts = new NativeReference<VariantCounts>(Allocator.TempJob);
				try
				{
					new CountVariantsJob { Groups = declared, KeepPatterns = keepPatterns, ExcludePatterns = excludePatterns, Counts = counts }.Run();

					var variants = 1L;
					foreach (var group in groups)
						variants *= group.y;

					Assert.AreEqual(variants, counts.Value.Variants, $"Round {round}.");
					Assert.AreEqual(ReferenceKept(groups, keep, exclude), counts.Value.Kept, $"Round {round}.");
				}
				finally
				{
					declared.Dispose();
					keepPatterns.Dispose();
					excludePatterns.Dispose();
					counts.Dispose();
				}
			}
		}
	}
}
