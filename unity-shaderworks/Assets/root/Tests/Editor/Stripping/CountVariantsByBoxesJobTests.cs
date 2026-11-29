using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The preview's box counting agrees with enumerating every variant.
	/// </summary>
	public class CountVariantsByBoxesJobTests
	{
		private static VariantCounts Enumerate(NativeArray<int2> groups, VariantBits[] keep, VariantBits[] exclude)
		{
			var keepPatterns = new NativeArray<VariantBits>(keep, Allocator.TempJob);
			var excludePatterns = new NativeArray<VariantBits>(exclude, Allocator.TempJob);
			var counts = new NativeReference<VariantCounts>(Allocator.TempJob);
			try
			{
				new CountVariantsJob { Groups = groups, KeepPatterns = keepPatterns, ExcludePatterns = excludePatterns, Counts = counts }.Run();
				return counts.Value;
			}
			finally
			{
				keepPatterns.Dispose();
				excludePatterns.Dispose();
				counts.Dispose();
			}
		}

		private static VariantCounts CountByBoxes(NativeArray<int2> groups, VariantBits[] keep, VariantBits[] exclude,
			int maxBoxes, out bool overflowed)
		{
			var keepPatterns = new NativeArray<VariantBits>(keep, Allocator.TempJob);
			var excludePatterns = new NativeArray<VariantBits>(exclude, Allocator.TempJob);
			var counts = new NativeReference<VariantCounts>(Allocator.TempJob);
			var overflow = new NativeReference<bool>(Allocator.TempJob);
			try
			{
				new CountVariantsByBoxesJob
				{
					Groups = groups,
					KeepPatterns = keepPatterns,
					ExcludePatterns = excludePatterns,
					MaxBoxes = maxBoxes,
					MaxSubtractions = long.MaxValue,
					Counts = counts,
					Overflowed = overflow
				}.Run();

				overflowed = overflow.Value;
				return counts.Value;
			}
			finally
			{
				keepPatterns.Dispose();
				excludePatterns.Dispose();
				counts.Dispose();
				overflow.Dispose();
			}
		}

		/// <summary>
		/// A random value set of a group: empty now and then, all values now and then.
		/// </summary>
		private static ulong RandomValues(System.Random random, KeywordGroup group, double emptyChance)
		{
			if (random.NextDouble() < emptyChance)
				return 0UL;

			return random.NextDouble() < 0.3 ? group.AllValues : (ulong)random.Next(1, 1 << group.Count) & group.AllValues;
		}

		[Test]
		public void Count_MatchesEnumeration_OnRandomSchemas()
		{
			var random = new System.Random(20261129);
			for (var round = 0; round < 400; round++)
			{
				var groupCount = random.Next(1, 7);
				var groups = new KeywordGroup[groupCount];
				for (var g = 0; g < groupCount; g++)
					groups[g] = SchemaTests.Group("g" + g, random.Next(0, 5));
				var schema = new ShaderKeywordSchema("random", "Hidden/Test", "Test", groups);

				// A pass declares a random subset of the groups (at least one).
				var declaredCount = random.Next(1, groupCount + 1);
				var declared = new NativeArray<int2>(declaredCount, Allocator.TempJob);
				for (var g = 0; g < declaredCount; g++)
					declared[g] = new int2(schema.OffsetOf(g), groups[g].Count);

				var keep = new VariantBits[random.Next(0, 7)];
				for (var p = 0; p < keep.Length; p++)
				{
					var pattern = schema.AllValues;
					foreach (var group in groups)
						pattern = schema.WithValues(pattern, group, RandomValues(random, group, 0.05));
					keep[p] = pattern;
				}

				var exclude = new VariantBits[random.Next(0, 4)];
				for (var e = 0; e < exclude.Length; e++)
				{
					var pattern = schema.AllValues;
					foreach (var group in groups)
					{
						if (random.NextDouble() < 0.5)
							pattern = schema.WithValue(pattern, group, random.Next(0, group.Count));
					}

					exclude[e] = pattern;
				}

				try
				{
					var expected = Enumerate(declared, keep, exclude);
					var actual = CountByBoxes(declared, keep, exclude, 1 << 16, out var overflowed);

					Assert.IsFalse(overflowed, $"Round {round}.");
					Assert.AreEqual(expected.Variants, actual.Variants, $"Round {round}: variants.");
					Assert.AreEqual(expected.Kept, actual.Kept, $"Round {round}: kept.");
				}
				finally
				{
					declared.Dispose();
				}
			}
		}

		[Test]
		public void Count_OfAPassWithoutGroups_IsOneVariant()
		{
			var none = new NativeArray<int2>(0, Allocator.TempJob);
			try
			{
				var kept = CountByBoxes(none, new[] { VariantBits.Empty }, new VariantBits[0], 16, out _);
				Assert.AreEqual(1, kept.Variants);
				Assert.AreEqual(1, kept.Kept);

				Assert.AreEqual(0, CountByBoxes(none, new VariantBits[0], new VariantBits[0], 16, out _).Kept, "No keep patterns.");
				Assert.AreEqual(0, CountByBoxes(none, new[] { VariantBits.Empty }, new[] { VariantBits.Empty }, 16, out _).Kept,
					"An exclusion of the pass's only variant.");
			}
			finally
			{
				none.Dispose();
			}
		}

		[Test]
		public void Count_PastMaxBoxes_ReportsOverflow()
		{
			var a = SchemaTests.Group("a", 3);
			var b = SchemaTests.Group("b", 3);
			var schema = new ShaderKeywordSchema("s", "Hidden/Test", "Test", new[] { a, b });
			var declared = new NativeArray<int2>(new[] { new int2(schema.OffsetOf(0), a.Count), new int2(schema.OffsetOf(1), b.Count) },
				Allocator.TempJob);
			try
			{
				var keep = new[] { schema.WithValue(schema.AllValues, a, 0), schema.WithValue(schema.AllValues, b, 0) };
				CountByBoxes(declared, keep, new VariantBits[0], 1, out var overflowed);
				Assert.IsTrue(overflowed);
			}
			finally
			{
				declared.Dispose();
			}
		}

		[Test]
		public void Count_OfManyVariants_IsExactWithoutEnumerating()
		{
			// 2^40 variants: far too many to enumerate.
			var groups = new KeywordGroup[40];
			for (var g = 0; g < groups.Length; g++)
				groups[g] = SchemaTests.Group("g" + g, 1);
			var schema = new ShaderKeywordSchema("large", "Hidden/Test", "Test", groups);
			var declared = new NativeArray<int2>(groups.Length, Allocator.TempJob);
			for (var g = 0; g < groups.Length; g++)
				declared[g] = new int2(schema.OffsetOf(g), 2);

			try
			{
				// Keep: group 0 at its first value (half of them); exclude: groups 1 and 2 at their second values (a quarter of
				// those).
				var keep = new[] { schema.WithValue(schema.AllValues, groups[0], 0) };
				var exclude = new[] { schema.WithValue(schema.WithValue(schema.AllValues, groups[1], 1), groups[2], 1) };
				var counts = CountByBoxes(declared, keep, exclude, 1 << 16, out var overflowed);

				Assert.IsFalse(overflowed);
				Assert.AreEqual(1L << 40, counts.Variants);
				Assert.AreEqual((1L << 39) - (1L << 37), counts.Kept);
			}
			finally
			{
				declared.Dispose();
			}
		}

		[Test]
		public void Count_MatchesEnumeration_WithMultiValueExclusionsAndScatteredGroups()
		{
			var random = new System.Random(4242);
			for (var round = 0; round < 300; round++)
			{
				var groupCount = random.Next(2, 8);
				var groups = new KeywordGroup[groupCount];
				for (var g = 0; g < groupCount; g++)
					groups[g] = SchemaTests.Group("g" + g, random.Next(0, 5));
				var schema = new ShaderKeywordSchema("scattered", "Hidden/Test", "Test", groups);

				// Any subset of the groups, not only a prefix.
				var chosen = new System.Collections.Generic.List<int>();
				for (var g = 0; g < groupCount; g++)
				{
					if (random.NextDouble() < 0.6)
						chosen.Add(g);
				}

				if (chosen.Count == 0)
					chosen.Add(random.Next(groupCount));

				var declared = new NativeArray<int2>(chosen.Count, Allocator.TempJob);
				for (var i = 0; i < chosen.Count; i++)
					declared[i] = new int2(schema.OffsetOf(chosen[i]), groups[chosen[i]].Count);

				var keep = new VariantBits[random.Next(1, 6)];
				for (var p = 0; p < keep.Length; p++)
				{
					var pattern = schema.AllValues;
					foreach (var group in groups)
						pattern = schema.WithValues(pattern, group, RandomValues(random, group, 0.05));
					keep[p] = pattern;
				}

				var exclude = new VariantBits[random.Next(0, 4)];
				for (var e = 0; e < exclude.Length; e++)
				{
					var pattern = schema.AllValues;
					foreach (var group in groups)
					{
						if (random.NextDouble() < 0.6)
							pattern = schema.WithValues(pattern, group, RandomValues(random, group, 0.0));
					}

					exclude[e] = pattern;
				}

				try
				{
					var expected = Enumerate(declared, keep, exclude);
					var actual = CountByBoxes(declared, keep, exclude, 1 << 16, out var overflowed);

					Assert.IsFalse(overflowed, $"Round {round}.");
					Assert.AreEqual(expected.Kept, actual.Kept, $"Round {round}: kept.");
				}
				finally
				{
					declared.Dispose();
				}
			}
		}

		[Test]
		public void Count_HandlesGroupsAtWordBoundaries_AndFullWords()
		{
			// Bits: a 63-value group at 0, a 1-value group at 63, a 64-value group at 64, and groups from 192 on.
			var groups = new[]
			{
				SchemaTests.Group("filler", 62), SchemaTests.Group("edge", 0), SchemaTests.Group("full", 63),
				SchemaTests.Group("filler2", 63), SchemaTests.Group("high", 2), SchemaTests.Group("higher", 1)
			};
			var schema = new ShaderKeywordSchema("words", "Hidden/Test", "Test", groups);
			Assert.AreEqual(63, schema.OffsetOf(1));
			Assert.AreEqual(64, schema.OffsetOf(2));
			Assert.GreaterOrEqual(schema.OffsetOf(4), 192);

			var declared = new NativeArray<int2>(new[]
			{
				new int2(schema.OffsetOf(1), groups[1].Count), new int2(schema.OffsetOf(2), groups[2].Count),
				new int2(schema.OffsetOf(4), groups[4].Count), new int2(schema.OffsetOf(5), groups[5].Count)
			}, Allocator.TempJob);
			try
			{
				var keep = new[]
				{
					schema.WithValues(schema.AllValues, groups[2], 0xFFFF_0000_0000_0001UL),
					schema.WithValue(schema.AllValues, groups[4], 2)
				};
				var exclude = new[] { schema.WithValue(schema.WithValue(schema.AllValues, groups[2], 0), groups[5], 1) };

				var expected = Enumerate(declared, keep, exclude);
				var actual = CountByBoxes(declared, keep, exclude, 1 << 16, out var overflowed);

				Assert.IsFalse(overflowed);
				Assert.AreEqual(1L * 64 * 3 * 2, actual.Variants);
				Assert.AreEqual(expected.Kept, actual.Kept);
			}
			finally
			{
				declared.Dispose();
			}
		}

		[Test]
		public void Count_EdgeCases()
		{
			var a = SchemaTests.Group("a", 2);
			var b = SchemaTests.Group("b", 1);
			var schema = new ShaderKeywordSchema("edges", "Hidden/Test", "Test", new[] { a, b });
			var declared = new NativeArray<int2>(new[] { new int2(schema.OffsetOf(0), a.Count), new int2(schema.OffsetOf(1), b.Count) },
				Allocator.TempJob);
			try
			{
				var aOne = schema.WithValue(schema.AllValues, a, 1);
				var none = new VariantBits[0];

				Assert.AreEqual(2, CountByBoxes(declared, new[] { aOne, aOne, aOne }, none, 16, out _).Kept, "Duplicates count once.");
				Assert.AreEqual(0, CountByBoxes(declared, new[] { schema.WithValues(schema.AllValues, a, 0) }, none, 16, out _).Kept,
					"A keep pattern with an empty group keeps nothing.");
				Assert.AreEqual(0, CountByBoxes(declared, new[] { aOne }, new[] { aOne }, 16, out _).Kept, "Excluding the keep pattern.");

				// Two disjoint boxes: exactly at the cap is fine, one under it overflows.
				var twoBoxes = new[] { schema.WithValue(schema.AllValues, a, 0), schema.WithValue(schema.AllValues, a, 2) };
				CountByBoxes(declared, twoBoxes, none, 2, out var atCap);
				CountByBoxes(declared, twoBoxes, none, 1, out var pastCap);
				Assert.IsFalse(atCap);
				Assert.IsTrue(pastCap);
			}
			finally
			{
				declared.Dispose();
			}
		}

		[Test]
		public void Count_Saturates()
		{
			// 64 binary groups: 2^64 variants, more than a long holds.
			var groups = new KeywordGroup[64];
			for (var g = 0; g < groups.Length; g++)
				groups[g] = SchemaTests.Group("g" + g, 1);
			var schema = new ShaderKeywordSchema("huge", "Hidden/Test", "Test", groups);
			var declared = new NativeArray<int2>(groups.Length, Allocator.TempJob);
			for (var g = 0; g < groups.Length; g++)
				declared[g] = new int2(schema.OffsetOf(g), 2);

			try
			{
				var counts = CountByBoxes(declared, new[] { schema.AllValues }, new VariantBits[0], 16, out var overflowed);

				Assert.IsFalse(overflowed);
				Assert.AreEqual(long.MaxValue, counts.Variants);
				Assert.AreEqual(long.MaxValue, counts.Kept);
			}
			finally
			{
				declared.Dispose();
			}
		}
	}
}
