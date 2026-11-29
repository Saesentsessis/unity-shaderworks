using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Rules per shader compiler platform: the graphics API table, per-platform Automatic patterns, Custom overrides per
	/// build target and graphics API, and the "used, but draws nothing here" case.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class PlatformTests
	{
		private static readonly KeywordGroup Group = new("g", "G", new[] { KeywordValue.None("Off"), KeywordValue.Of("_A", "A"), KeywordValue.Of("_B", "B") });
		private static readonly ShaderKeywordSchema Schema = new("s", "Hidden/Test", "Test", new[] { Group });

		private static StrippingContext Context(BuildTarget target)
			=> new(target, Array.Empty<RenderPipelineAsset>(), false);

		private static StrippingContext Context(BuildTarget target, ShaderCompilerPlatform platform, params GraphicsDeviceType[] apis)
			=> Context(target).ForPlatform(platform, apis);

		private static ulong Kept(ShaderStrippingSettings settings, StrippingContext context)
			=> Schema.GetValues(settings.GetCustomPattern(Schema, context), 0);

		[Test]
		public void GraphicsApis_MapToTheirCompilerPlatforms()
		{
			Assert.IsTrue(GraphicsApiPlatforms.TryGetCompilerPlatform(GraphicsDeviceType.Direct3D11, out var d3d11));
			Assert.AreEqual(ShaderCompilerPlatform.D3D, d3d11);
			Assert.IsTrue(GraphicsApiPlatforms.TryGetCompilerPlatform(GraphicsDeviceType.OpenGLES3, out var gles));
			Assert.AreEqual(ShaderCompilerPlatform.GLES3x, gles);
			Assert.IsTrue(GraphicsApiPlatforms.TryGetCompilerPlatform(GraphicsDeviceType.Vulkan, out var vulkan));
			Assert.AreEqual(ShaderCompilerPlatform.Vulkan, vulkan);
			Assert.IsFalse(GraphicsApiPlatforms.TryGetCompilerPlatform(GraphicsDeviceType.Null, out _));

			// Direct3D 12 has its own platform once the Editor has one (6000.7), else shares Direct3D 11's.
			Assert.IsTrue(GraphicsApiPlatforms.TryGetCompilerPlatform(GraphicsDeviceType.Direct3D12, out var d3d12));
			var expected = Enum.TryParse("D3D12", out ShaderCompilerPlatform own) ? own : ShaderCompilerPlatform.D3D;
			Assert.AreEqual(expected, d3d12);
		}

		[Test]
		public void Context_ForPlatform_KeepsTheBuildAndNamesTheTarget()
		{
			var context = Context(BuildTarget.Android, ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3);

			Assert.AreEqual(BuildTarget.Android, context.Target);
			Assert.AreEqual("Android", context.TargetName);
			Assert.AreEqual(ShaderCompilerPlatform.GLES3x, context.CompilerPlatform);
			CollectionAssert.AreEqual(new[] { GraphicsDeviceType.OpenGLES3 }, context.GraphicsApis);
			Assert.AreEqual(ShaderCompilerPlatform.None, Context(BuildTarget.Android).CompilerPlatform);
			Assert.AreEqual(0, Context(BuildTarget.Android).GraphicsApis.Count);
		}

		[Test]
		public void Automatic_AsksTheSourcePerPlatform()
		{
			var source = new PlatformTestSource(true);
			var schema = PlatformTestSource.Schema;

			var vulkan = StrippingRules.Create(source, source.Settings, StrippingMode.Automatic, schema,
				Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan), null);
			var d3d = StrippingRules.Create(source, source.Settings, StrippingMode.Automatic, schema,
				Context(BuildTarget.StandaloneWindows64, ShaderCompilerPlatform.D3D, GraphicsDeviceType.Direct3D11), null);

			Assert.AreEqual(0b10UL, schema.GetValues(vulkan.KeptValues, 0));
			Assert.AreEqual(0b01UL, schema.GetValues(d3d.KeptValues, 0));
		}

		[Test]
		public void Automatic_NamesWithoutPatterns_StripEverything()
		{
			var source = new PlatformTestSource(true);
			var rules = StrippingRules.Create(source, source.Settings, StrippingMode.Automatic, PlatformTestSource.Schema,
				Context(BuildTarget.Android, ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3), null);

			Assert.IsTrue(rules.StripsEverything);
			Assert.IsFalse(rules.KeepsEverything);
			Assert.AreEqual(0, rules.Keep.Length);
			CollectionAssert.AreEqual(new[] { "feature" }, rules.SourceNames);
		}

		[Test]
		public void Custom_TargetOverride_ReplacesTheDefault_ApiOverride_ReplacesTheTarget()
		{
			var settings = new ShaderStrippingSettings();
			settings.DefaultSelection.Deny(Schema, 0, 2);
			settings.AddOverride("Android").Deny(Schema, 0, 1);
			var vulkanOverride = settings.AddOverride("Android", nameof(GraphicsDeviceType.Vulkan));
			vulkanOverride.Keep(Schema, 0, 1);
			vulkanOverride.Keep(Schema, 0, 2);

			Assert.AreEqual(0b011UL, Kept(settings, Context(BuildTarget.StandaloneWindows64)), "No override: the default.");
			Assert.AreEqual(0b001UL, Kept(settings, Context(BuildTarget.Android, ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3)),
				"The target's override, copied from the default and changed.");
			Assert.AreEqual(0b111UL, Kept(settings, Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan)),
				"The API's override, copied from the target's and changed.");
			Assert.AreEqual(0b001UL, Kept(settings, Context(BuildTarget.Android)), "The whole target: its own override.");
		}

		[Test]
		public void Custom_PlatformSharedByTwoApis_KeepsTheUnion()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("Standalone", nameof(GraphicsDeviceType.Direct3D11)).Deny(Schema, 0, 1);
			settings.AddOverride("Standalone", nameof(GraphicsDeviceType.Direct3D12)).Deny(Schema, 0, 2);

			var both = Context(BuildTarget.StandaloneWindows64, ShaderCompilerPlatform.D3D, GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12);
			var one = Context(BuildTarget.StandaloneWindows64, ShaderCompilerPlatform.D3D, GraphicsDeviceType.Direct3D11);

			Assert.AreEqual(0b111UL, Kept(settings, both));
			Assert.AreEqual(0b101UL, Kept(settings, one));
		}

		[Test]
		public void Custom_RemovingAnOverride_RestoresWhatItReplaced()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("Android").Deny(Schema, 0, 1);
			settings.AddOverride("Android", nameof(GraphicsDeviceType.Vulkan)).Deny(Schema, 0, 2);
			var vulkan = Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan);

			Assert.IsTrue(settings.RemoveOverride("Android", nameof(GraphicsDeviceType.Vulkan)));
			Assert.AreEqual(0b101UL, Kept(settings, vulkan), "Back to the target's override.");
			Assert.IsTrue(settings.RemoveOverride("Android"));
			Assert.AreEqual(0b111UL, Kept(settings, vulkan), "Back to the default.");
			Assert.IsFalse(settings.RemoveOverride("Android"));
		}

		[Test]
		public void Custom_OverridesOfUnknownTargets_AreKeptAndNeverApply()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("SomeFutureConsole").Deny(Schema, 0, 1);

			Assert.AreEqual(0b111UL, Kept(settings, Context(BuildTarget.Android)));
			Assert.AreEqual(1, settings.CustomOverrides.Count);
			Assert.IsTrue(settings.FindOverride("SomeFutureConsole").IsDenied(Schema, 0, 1));
		}

		[Test]
		public void Custom_Overrides_SurviveSerialization()
		{
			var settings = new ShaderStrippingSettings { Mode = StrippingMode.Custom };
			settings.SetDenied(Schema, 0, 0, true);
			settings.AddOverride("Android", nameof(GraphicsDeviceType.OpenGLES3)).Deny(Schema, 0, 1);

			var copy = UnityEngine.JsonUtility.FromJson<Holder>(UnityEngine.JsonUtility.ToJson(new Holder { settings = settings })).settings;

			Assert.IsTrue(copy.IsDenied(Schema, 0, 0), "The default selection (the 0.1 field).");
			var gles = copy.FindOverride("Android", nameof(GraphicsDeviceType.OpenGLES3));
			Assert.IsNotNull(gles);
			Assert.IsTrue(gles.IsDenied(Schema, 0, 0), "Copied from the default when it was added.");
			Assert.IsTrue(gles.IsDenied(Schema, 0, 1));
			Assert.AreEqual(0b100UL, Kept(copy, Context(BuildTarget.Android, ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3)));
		}

		[Test]
		public void Custom_RulesUseTheContextsSelection()
		{
			var source = new PlatformTestSource(true);
			var schema = PlatformTestSource.Schema;
			source.Settings.AddOverride("Android", nameof(GraphicsDeviceType.Vulkan)).Deny(schema, 0, 0);

			var vulkan = StrippingRules.Create(source, source.Settings, StrippingMode.Custom, schema,
				Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan), null);
			var gles = StrippingRules.Create(source, source.Settings, StrippingMode.Custom, schema,
				Context(BuildTarget.Android, ShaderCompilerPlatform.GLES3x, GraphicsDeviceType.OpenGLES3), null);

			Assert.AreEqual(0b10UL, schema.GetValues(vulkan.KeptValues, 0));
			Assert.AreEqual(0b11UL, schema.GetValues(gles.KeptValues, 0));
		}

		[Serializable]
		private class Holder
		{
			public ShaderStrippingSettings settings;
		}
	}
}
