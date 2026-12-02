using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// <see cref="StrippingPreview"/> on <c>Shaders/StrippingTest.shader</c> (pass "Both": 3 x 2 = 6 variants; pass "Soft":
	/// 2), for whole targets and per platform, and per stage on <c>Shaders/StageStrippingTest.shader</c>.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class PreviewTests
	{
		private static readonly ShaderKeywordSchema Schema = StrippingTestShader.Schema;

		private static VariantBits Type(int value) => Schema.WithValue(Schema.AllValues, StrippingTestShader.Type, value);

		private static StrippingContext Platform(ShaderCompilerPlatform platform, GraphicsDeviceType api)
			=> StrippingPreview.CreateContext(new ShaderStrippingSettings(), BuildTarget.Android).ForPlatform(platform, new[] { api });

		[Test]
		public void AMissingShader_IsAnError()
		{
			var schema = new ShaderKeywordSchema("absent", "Hidden/ShaderWorksTests/Absent", "Absent", new[] { StrippingTestShader.Soft });
			var source = new ConfigurableTestSource(schema);

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, schema, BuildTarget.StandaloneWindows64);

			StringAssert.Contains("wasn't found", preview.Error);
			Assert.AreEqual(0, preview.Counts.Variants);
			Assert.AreEqual(0, preview.StageCounts.Count);
		}

		[Test]
		public void AWholeTarget_CountsEveryPass()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Settings.DefaultSelection.Deny(Schema, 0, StrippingTestShader.TypeB);

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, Schema, BuildTarget.StandaloneWindows64);

			Assert.IsNull(preview.Error);
			Assert.AreEqual(8, preview.Counts.Variants);
			Assert.AreEqual(4 + 2, preview.Counts.Kept, "Both: {none, A} x 2; Soft: all (no type group).");
			Assert.AreEqual(ShaderCompilerPlatform.None, preview.Context.CompilerPlatform);

			// Every group is declared for both stages: each stage counts what the passes count.
			AssertStages(preview, (ShaderType.Vertex, 8, 4 + 2), (ShaderType.Fragment, 8, 4 + 2));
		}

		/// <summary>
		/// A group declared for one stage multiplies only that stage's count: 6 combinations in the pass, 2 vertex programs
		/// (soft) and 3 fragment programs (type); denying B strips fragment programs only.
		/// </summary>
		[TestCase(ShaderCompilerPlatform.None, GraphicsDeviceType.Null)]
		[TestCase(ShaderCompilerPlatform.D3D, GraphicsDeviceType.Direct3D11)]
		public void StageCounts_CountEachStagesOwnKeywords(ShaderCompilerPlatform platform, GraphicsDeviceType api)
		{
			var schema = StrippingTestShader.StageSchema;
			var source = new ConfigurableTestSource(schema);
			source.Settings.DefaultSelection.Deny(schema, 0, StrippingTestShader.TypeB);
			var context = platform == ShaderCompilerPlatform.None
				? StrippingPreview.CreateContext(source.Settings, BuildTarget.Android)
				: StrippingPreview.CreateContext(source.Settings, BuildTarget.Android).ForPlatform(platform, new[] { api });

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, schema, context);

			Assert.IsNull(preview.Error);
			Assert.AreEqual(6, preview.Counts.Variants);
			Assert.AreEqual(4, preview.Counts.Kept);
			AssertStages(preview, (ShaderType.Vertex, 2, 2), (ShaderType.Fragment, 3, 2));
		}

		/// <summary>
		/// Vulkan and OpenGL ES 3 (measured on 2022.3) declare a fragment-only group for the vertex stage too: the fragment
		/// stage still counts only its own keywords, the vertex stage every combination. The preview reports what the
		/// platform declares; either vertex count is accepted, in case an Editor version declares it for the fragment only.
		/// </summary>
		[TestCase(ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan)]
		[TestCase(ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3)]
		public void StageCounts_FollowWhatThePlatformDeclaresPerStage(ShaderCompilerPlatform platform, GraphicsDeviceType api)
		{
			var schema = StrippingTestShader.StageSchema;
			var source = new ConfigurableTestSource(schema);
			source.Settings.DefaultSelection.Deny(schema, 0, StrippingTestShader.TypeB);
			var context = StrippingPreview.CreateContext(source.Settings, BuildTarget.Android).ForPlatform(platform, new[] { api });

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, schema, context);
			foreach (var stage in preview.StageCounts)
				TestContext.WriteLine($"{platform} {stage.Stage}: {stage.Counts.Kept} of {stage.Counts.Variants}");

			Assert.AreEqual(2, preview.StageCounts.Count);
			var vertex = preview.StageCounts[0].Counts;
			Assert.IsTrue(vertex is { Variants: 2, Kept: 2 } or { Variants: 6, Kept: 4 }, $"vertex {vertex.Kept} of {vertex.Variants}");
			Assert.AreEqual(3, preview.StageCounts[1].Counts.Variants);
			Assert.AreEqual(2, preview.StageCounts[1].Counts.Kept);
		}

		private static void AssertStages(StrippingPreview preview, params (ShaderType stage, long variants, long kept)[] expected)
		{
			Assert.AreEqual(expected.Length, preview.StageCounts.Count, "Stages counted.");
			for (var i = 0; i < expected.Length; i++)
			{
				var stage = preview.StageCounts[i];
				Assert.AreEqual(expected[i].stage, stage.Stage);
				Assert.AreEqual(expected[i].variants, stage.Counts.Variants, $"{stage.Stage} variants");
				Assert.AreEqual(expected[i].kept, stage.Counts.Kept, $"{stage.Stage} kept");
			}
		}

		[Test]
		public void PerPlatform_TheSourcesAnswerForThatPlatformApplies()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Keep(ShaderCompilerPlatform.Vulkan, Type(StrippingTestShader.TypeA));
			source.DrawNothing(ShaderCompilerPlatform.GLES3x);

			var vulkan = StrippingPreview.Create(source, source.Settings, StrippingMode.Automatic, Schema,
				Platform(ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan));
			var gles = StrippingPreview.Create(source, source.Settings, StrippingMode.Automatic, Schema,
				Platform(ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3));

			Assert.IsNull(vulkan.Error);
			Assert.AreEqual(8, vulkan.Counts.Variants);
			Assert.AreEqual(2 + 2, vulkan.Counts.Kept);
			Assert.IsTrue(gles.StripsEverything);
			Assert.AreEqual(0, gles.Counts.Kept);
			CollectionAssert.AreEqual(new[] { GraphicsDeviceType.OpenGLES3 }, gles.Context.GraphicsApis);
		}

		[Test]
		public void KeepingEverything_CountsEveryVariantAsKept()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Throw(ShaderCompilerPlatform.None);

			LogAssert.Expect(LogType.Exception, new Regex("Test source failure"));
			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Automatic, Schema, BuildTarget.StandaloneWindows64);

			Assert.IsNotNull(preview.KeepEverythingReason);
			Assert.AreEqual(preview.Counts.Variants, preview.Counts.Kept);
		}

		[Test]
		public void AnExclusion_LowersTheCount_OnlyWhereItsGroupsExist()
		{
			var source = new ConfigurableTestSource(Schema);
			var exclusion = source.Settings.AddExclusion(Schema);
			exclusion.SetValue(Schema, 0, StrippingTestShader.TypeA);
			exclusion.SetValue(Schema, 1, 1);

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, Schema, BuildTarget.StandaloneWindows64);

			Assert.AreEqual(5 + 2, preview.Counts.Kept, "A + soft goes in Both; Soft has no type group.");
		}

		[Test]
		public void APassTooLargeToCount_IsReported_AndItsVariantsStillSummed()
		{
			var source = new ConfigurableTestSource(Schema);
			var noLimits = new CountLimits(0, 0, 0, 0);

			var preview = StrippingPreview.Create(source, source.Settings, StrippingMode.Custom, Schema,
				StrippingPreview.CreateContext(source.Settings, BuildTarget.StandaloneWindows64), noLimits);

			StringAssert.Contains("too many variants", preview.Error);
			Assert.AreEqual(8, preview.Counts.Variants);
			Assert.AreEqual(0, preview.Counts.Kept);
		}

		[Test]
		public void KeptValuesOf_ReadsTheRulesWithoutCounting()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Settings.DefaultSelection.Deny(Schema, 0, StrippingTestShader.TypeB);

			var kept = StrippingPreview.KeptValuesOf(source, source.Settings, StrippingMode.Custom, Schema,
				StrippingPreview.CreateContext(source.Settings, BuildTarget.StandaloneWindows64));

			Assert.AreEqual(0b011UL, Schema.GetValues(kept, 0));
		}
	}
}
