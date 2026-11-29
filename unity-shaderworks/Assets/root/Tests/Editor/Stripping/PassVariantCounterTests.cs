using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// <see cref="PassVariantCounter"/>'s choice of counter at each limit, and its results against plain enumeration.
	/// </summary>
	public class PassVariantCounterTests
	{
		private static ShaderKeywordSchema BinarySchema(int groupCount, out KeywordGroup[] groups)
		{
			groups = new KeywordGroup[groupCount];
			for (var g = 0; g < groupCount; g++)
				groups[g] = SchemaTests.Group("g" + g, 1);

			return new ShaderKeywordSchema("binary" + groupCount, "Hidden/Test", "Test", groups);
		}

		private static NativeArray<int2> Declared(ShaderKeywordSchema schema, int groupCount)
		{
			var declared = new NativeArray<int2>(groupCount, Allocator.TempJob);
			for (var g = 0; g < groupCount; g++)
				declared[g] = new int2(schema.OffsetOf(g), schema.Groups[g].Count);

			return declared;
		}

		private static CountMethod Count(int groupCount, in CountLimits limits, out VariantCounts counts, out VariantCounts enumerated,
			int overlappingPatterns = 2)
		{
			var schema = BinarySchema(groupCount, out var groups);
			var declared = Declared(schema, groupCount);
			var keep = new NativeArray<VariantBits>(overlappingPatterns, Allocator.TempJob);
			for (var p = 0; p < overlappingPatterns; p++)
				keep[p] = schema.WithValue(schema.AllValues, groups[p % groupCount], 0);

			var exclude = new NativeArray<VariantBits>(new[] { schema.WithValue(schema.AllValues, groups[groupCount - 1], 1) }, Allocator.TempJob);
			try
			{
				var method = PassVariantCounter.Count(declared, keep, exclude, limits, out counts);
				PassVariantCounter.Count(declared, keep, exclude, new CountLimits(long.MaxValue, 0, 0, long.MaxValue), out enumerated);
				return method;
			}
			finally
			{
				declared.Dispose();
				keep.Dispose();
				exclude.Dispose();
			}
		}

		[Test]
		public void AtTheLimit_Enumerates_AndAboveIt_CountsBoxes_WithTheSameResult()
		{
			// 2^10 = 1024 variants.
			Assert.AreEqual(CountMethod.Enumerated, Count(10, new CountLimits(1024, 4096, 1L << 20, 1L << 26), out var atLimit, out var reference));
			Assert.AreEqual(CountMethod.Boxes, Count(10, new CountLimits(1023, 4096, 1L << 20, 1L << 26), out var aboveLimit, out _));

			Assert.AreEqual(reference.Variants, atLimit.Variants);
			Assert.AreEqual(reference.Kept, atLimit.Kept);
			Assert.AreEqual(reference.Kept, aboveLimit.Kept);
			Assert.AreEqual(1024, aboveLimit.Variants);
		}

		[Test]
		public void TooManyBoxesOrSubtractions_FallBackToEnumeration_BelowTheCeiling()
		{
			Assert.AreEqual(CountMethod.BoxesThenEnumerated, Count(10, new CountLimits(0, 0, 1L << 20, 1L << 26), out var tooManyBoxes, out var reference));
			Assert.AreEqual(reference.Kept, tooManyBoxes.Kept);

			Assert.AreEqual(CountMethod.BoxesThenEnumerated, Count(10, new CountLimits(0, 4096, 0, 1L << 26), out var noBudget, out _),
				"The second pattern overlaps the first, so a box must be subtracted.");
			Assert.AreEqual(reference.Kept, noBudget.Kept);
		}

		[Test]
		public void AboveTheCeiling_IsUncounted_WithOnlyItsVariants()
		{
			Assert.AreEqual(CountMethod.Uncounted, Count(10, new CountLimits(0, 0, 0, 1023), out var counts, out _));
			Assert.AreEqual(1024, counts.Variants);
			Assert.AreEqual(0, counts.Kept);
		}

		[Test]
		public void TryCount_UsesThePreviewsLimits()
		{
			var schema = BinarySchema(4, out var groups);
			var declared = Declared(schema, 4);
			var keep = new NativeArray<VariantBits>(new[] { schema.WithValue(schema.AllValues, groups[0], 1) }, Allocator.TempJob);
			var exclude = new NativeArray<VariantBits>(0, Allocator.TempJob);
			try
			{
				Assert.IsTrue(PassVariantCounter.TryCount(declared, keep, exclude, out var counts));
				Assert.AreEqual(16, counts.Variants);
				Assert.AreEqual(8, counts.Kept);
			}
			finally
			{
				declared.Dispose();
				keep.Dispose();
				exclude.Dispose();
			}
		}

		[Test]
		public void VariantsOf_IsOneWithoutGroups_AndSaturates()
		{
			var none = new NativeArray<int2>(0, Allocator.TempJob);
			var many = new NativeArray<int2>(128, Allocator.TempJob);
			try
			{
				for (var g = 0; g < many.Length; g++)
					many[g] = new int2(g * 2, 2);

				Assert.AreEqual(1, PassVariantCounter.VariantsOf(none));
				Assert.AreEqual(long.MaxValue, PassVariantCounter.VariantsOf(many), "2^128 saturates.");
			}
			finally
			{
				none.Dispose();
				many.Dispose();
			}
		}

		[Test]
		public void ManyOverlappingPatterns_GiveUpQuickly_WithTheDefaultLimits()
		{
			// 2^40 variants, 60 patterns each fixing 3 groups: the box count explodes; the budget stops it.
			var schema = BinarySchema(40, out var groups);
			var declared = Declared(schema, 40);
			var random = new System.Random(7);
			var keep = new NativeArray<VariantBits>(60, Allocator.TempJob);
			for (var p = 0; p < keep.Length; p++)
			{
				var pattern = schema.AllValues;
				for (var k = 0; k < 3; k++)
					pattern = schema.WithValue(pattern, groups[random.Next(40)], random.Next(2));
				keep[p] = pattern;
			}

			var exclude = new NativeArray<VariantBits>(0, Allocator.TempJob);
			try
			{
				var stopwatch = Stopwatch.StartNew();
				var method = PassVariantCounter.Count(declared, keep, exclude, CountLimits.Default, out _);
				stopwatch.Stop();

				Assert.That(method, Is.EqualTo(CountMethod.Boxes).Or.EqualTo(CountMethod.Uncounted));
				Assert.Less(stopwatch.Elapsed.TotalSeconds, 10.0, "A failed box attempt stays short.");
			}
			finally
			{
				declared.Dispose();
				keep.Dispose();
				exclude.Dispose();
			}
		}
	}
}
