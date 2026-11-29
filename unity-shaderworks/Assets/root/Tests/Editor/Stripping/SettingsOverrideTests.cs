using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Custom selections beyond <see cref="PlatformTests"/>: 0.1 settings files, override bookkeeping, unmapped APIs,
	/// copies and the default selection's wrapper.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class SettingsOverrideTests
	{
		private static readonly KeywordGroup Group = new("g", "G", new[] { KeywordValue.None("Off"), KeywordValue.Of("_A", "A"), KeywordValue.Of("_B", "B") });
		private static readonly KeywordGroup OtherGroup = new("h", "H", new[] { KeywordValue.None("Off"), KeywordValue.Of("_H", "On") });
		private static readonly ShaderKeywordSchema Schema = new("s", "Hidden/Test", "Test", new[] { Group });
		private static readonly ShaderKeywordSchema Other = new("t", "Hidden/Other", "Other", new[] { OtherGroup });

		private static StrippingContext Context(BuildTarget target, ShaderCompilerPlatform platform, params GraphicsDeviceType[] apis)
			=> new StrippingContext(target, Array.Empty<RenderPipelineAsset>(), false).ForPlatform(platform, apis);

		private static ulong Kept(ShaderStrippingSettings settings, StrippingContext context)
			=> Schema.GetValues(settings.GetCustomPattern(Schema, context), 0);

		[Test]
		public void A01SettingsFile_LoadsItsChoicesAsTheDefaultSelection()
		{
			const string json = "{\"settings\":{\"version\":1,\"mode\":1,\"countInactiveSources\":false,\"collections\":[]," +
			                    "\"logSummary\":true,\"writeReport\":true," +
			                    "\"denied\":[{\"schemaId\":\"s\",\"groupId\":\"g\",\"valueIds\":[\"_A\"]}],\"exclusions\":[]}}";

			var settings = JsonUtility.FromJson<Holder>(json).settings;

			Assert.AreEqual(StrippingMode.Custom, settings.Mode);
			Assert.IsTrue(settings.IsDenied(Schema, 0, 1));
			Assert.IsTrue(settings.DefaultSelection.IsDenied(Schema, 0, 1));
			Assert.AreEqual(0, settings.CustomOverrides.Count);
			Assert.AreEqual(0b101UL, Kept(settings, Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan)));
		}

		[Test]
		public void AddOverride_NeedsATarget_AndReturnsTheExistingOne()
		{
			var settings = new ShaderStrippingSettings();

			Assert.Throws<ArgumentException>(() => settings.AddOverride(string.Empty));
			Assert.Throws<ArgumentException>(() => settings.AddOverride(null));
			var first = settings.AddOverride("Android", "Vulkan");
			Assert.AreSame(first, settings.AddOverride("Android", "Vulkan"));
			Assert.AreEqual(1, settings.CustomOverrides.Count);
		}

		[Test]
		public void WithoutAContext_TheDefaultSelectionApplies()
		{
			var settings = new ShaderStrippingSettings();
			settings.DefaultSelection.Deny(Schema, 0, 2);
			settings.AddOverride("Android").Deny(Schema, 0, 1);

			Assert.AreEqual(settings.GetCustomPattern(Schema), settings.GetCustomPattern(Schema, null));
		}

		[Test]
		public void AnApiOverride_WithoutATargetOverride_StartsFromTheDefault()
		{
			var settings = new ShaderStrippingSettings();
			settings.DefaultSelection.Deny(Schema, 0, 2);
			var vulkan = settings.AddOverride("Android", "Vulkan");

			Assert.IsTrue(vulkan.IsDenied(Schema, 0, 2), "Copied from the default.");
			Assert.IsTrue(settings.SelectionFor("Android").IsDefault);
			Assert.AreSame(vulkan, settings.SelectionFor("Android", "Vulkan"));
			Assert.IsTrue(settings.SelectionFor("Android", "OpenGLES3").IsDefault, "Another API: the target's (here the default).");
		}

		[Test]
		public void RemovingATargetOverride_KeepsItsApiOverrides()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("Android");
			var vulkan = settings.AddOverride("Android", "Vulkan");

			Assert.IsTrue(settings.RemoveOverride("Android"));
			Assert.AreSame(vulkan, settings.FindOverride("Android", "Vulkan"));
		}

		[Test]
		public void AnUnmappedApisOverride_AppliesToPlatformsWithoutMappedApis()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("Android").Deny(Schema, 0, 1);
			var future = settings.AddOverride("Android", "SomeFutureApi");
			future.Keep(Schema, 0, 1);
			future.Deny(Schema, 0, 2);

			// A compiler platform the build's APIs don't map to: the target's selection and the unmapped API's together.
			Assert.AreEqual(0b111UL, Kept(settings, Context(BuildTarget.Android, ShaderCompilerPlatform.Metal)));

			// The whole target: its own selection only.
			Assert.AreEqual(0b101UL, Kept(settings, new StrippingContext(BuildTarget.Android, Array.Empty<RenderPipelineAsset>(), false)));

			// A mapped API: its own (here the target's) selection.
			Assert.AreEqual(0b101UL, Kept(settings, Context(BuildTarget.Android, ShaderCompilerPlatform.Vulkan, GraphicsDeviceType.Vulkan)));
		}

		[Test]
		public void APlatformOfTwoApis_OneOverridden_KeepsThatOverrideAndTheTargets()
		{
			var settings = new ShaderStrippingSettings();
			settings.AddOverride("Standalone").Deny(Schema, 0, 2);
			settings.AddOverride("Standalone", nameof(GraphicsDeviceType.Direct3D11)).Deny(Schema, 0, 1);

			var both = Context(BuildTarget.StandaloneWindows64, ShaderCompilerPlatform.D3D, GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12);

			// D3D11: its override (off only); D3D12: the target's (off, A); the platform keeps the union.
			Assert.AreEqual(0b011UL, Kept(settings, both));
		}

		[Test]
		public void CopyFrom_IsDeep_AndCopiesEverySchema()
		{
			var source = new ShaderStrippingSettings().AddOverride("Android");
			source.Deny(Schema, 0, 1);
			source.Deny(Other, 0, 1);

			var copy = new ShaderStrippingSettings().AddOverride("iPhone");
			copy.CopyFrom(source);
			source.Deny(Schema, 0, 2);
			source.Keep(Other, 0, 1);

			Assert.IsTrue(copy.IsDenied(Schema, 0, 1));
			Assert.IsFalse(copy.IsDenied(Schema, 0, 2), "Later changes to the source don't reach the copy.");
			Assert.IsTrue(copy.IsDenied(Other, 0, 1), "Other schemas' choices are copied too.");
		}

		[Test]
		public void SetPattern_OnAnOverride_LeavesTheDefaultAlone()
		{
			var settings = new ShaderStrippingSettings();
			var android = settings.AddOverride("Android");

			android.SetPattern(Schema, Schema.WithValue(Schema.AllValues, Group, 1));

			Assert.AreEqual(0b010UL, Schema.GetValues(android.GetPattern(Schema), 0));
			Assert.AreEqual(0b111UL, Schema.GetValues(settings.GetCustomPattern(Schema), 0));
		}

		[Test]
		public void TheDefaultSelection_FollowsADeserializedList()
		{
			var settings = new ShaderStrippingSettings();
			var before = settings.DefaultSelection;
			Assert.IsFalse(before.IsDenied(Schema, 0, 1));

			var donor = new ShaderStrippingSettings();
			donor.SetDenied(Schema, 0, 1, true);
			JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(donor), settings);

			Assert.IsTrue(settings.DefaultSelection.IsDenied(Schema, 0, 1));
			Assert.IsTrue(settings.IsDenied(Schema, 0, 1));
		}

		[Serializable]
		private class Holder
		{
			public ShaderStrippingSettings settings;
		}
	}
}
