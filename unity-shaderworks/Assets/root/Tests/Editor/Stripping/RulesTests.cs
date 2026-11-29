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
	/// <see cref="StrippingRules.Create"/>: fail-open cases, patterns, names, exclusions, the shader keyword check and
	/// shader variant collections (with <c>Shaders/StrippingTest.shader</c>).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: test data.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class RulesTests
	{
		private static readonly ShaderKeywordSchema Schema = StrippingTestShader.Schema;

		private static StrippingContext Context()
			=> new StrippingContext(BuildTarget.StandaloneWindows64, Array.Empty<RenderPipelineAsset>(), false)
				.ForPlatform(ShaderCompilerPlatform.D3D, new[] { GraphicsDeviceType.Direct3D11 });

		private static StrippingRules Automatic(ConfigurableTestSource source, Shader shader = null)
			=> StrippingRules.Create(source, source.Settings, StrippingMode.Automatic, Schema, Context(), shader);

		private static VariantBits Type(int value) => Schema.WithValue(Schema.AllValues, StrippingTestShader.Type, value);

		private static Shader TestShader()
		{
			var shader = Shader.Find(StrippingTestShader.Name);
			Assert.IsNotNull(shader, "The package's test shader is imported.");
			return shader;
		}

		[Test]
		public void ASourceThatThrows_KeepsEverything_AndSaysWhy()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Throw(ShaderCompilerPlatform.D3D);

			LogAssert.Expect(LogType.Exception, new Regex("Test source failure"));
			var rules = Automatic(source);

			Assert.IsTrue(rules.KeepsEverything);
			StringAssert.Contains(nameof(InvalidOperationException), rules.KeepEverythingReason);
			CollectionAssert.IsEmpty(rules.Exclusions, "Keeping everything also ignores exclusions.");
			Assert.AreEqual(Schema.AllValues, rules.KeptValues);
		}

		[Test]
		public void NoPatternsAndNoNames_KeepEverything()
		{
			var source = new ConfigurableTestSource(Schema) { AddsNames = false };

			var rules = Automatic(source);

			Assert.IsTrue(rules.KeepsEverything);
			Assert.IsFalse(rules.StripsEverything);
			StringAssert.Contains("nothing in the build", rules.KeepEverythingReason);
		}

		[Test]
		public void PatternsWithoutNames_Strip()
		{
			var source = new ConfigurableTestSource(Schema) { AddsNames = false };
			source.KeepEverywhere(Type(StrippingTestShader.TypeA));

			var rules = Automatic(source);

			Assert.IsFalse(rules.KeepsEverything);
			Assert.IsFalse(rules.StripsEverything);
			Assert.AreEqual(1, rules.Keep.Length);
		}

		[Test]
		public void KeptValues_AreTheUnionOfThePatterns()
		{
			var source = new ConfigurableTestSource(Schema);
			source.KeepEverywhere(Type(StrippingTestShader.TypeA), Type(StrippingTestShader.TypeB));

			var rules = Automatic(source);

			Assert.AreEqual(0b110UL, Schema.GetValues(rules.KeptValues, 0));
			Assert.AreEqual(0b11UL, Schema.GetValues(rules.KeptValues, 1));
		}

		[Test]
		public void Exclusions_OfOtherSchemasOrMissingValues_AreSkipped()
		{
			var source = new ConfigurableTestSource(Schema);
			source.KeepEverywhere(Schema.AllValues);

			var other = new ShaderKeywordSchema("other", "Hidden/Other", "Other",
				new[] { new KeywordGroup("x", "X", new[] { KeywordValue.None("Off"), KeywordValue.Of("_X", "On") }) });
			source.Settings.AddExclusion(other).SetValue(other, 0, 1);

			// A value id that no longer exists in the schema.
			var stale = source.Settings.AddExclusion(Schema);
			stale.Values.Add(new GroupValue("type", "_TEST_REMOVED"));

			source.Settings.AddExclusion(Schema).SetValue(Schema, 0, StrippingTestShader.TypeA);

			var rules = Automatic(source);

			Assert.AreEqual(1, rules.Exclusions.Length, "Only this schema's valid exclusion.");
		}

		[Test]
		public void ASchemaKeywordTheShaderLacks_KeepsEverything()
		{
			var missing = new ShaderKeywordSchema("missing", StrippingTestShader.Name, "Missing", new[]
			{
				StrippingTestShader.Type,
				new KeywordGroup("missing", "Missing", new[] { KeywordValue.None("Off"), KeywordValue.Of("_TEST_MISSING", "On") })
			});
			var source = new ConfigurableTestSource(missing);
			source.KeepEverywhere(missing.AllValues);

			var rules = StrippingRules.Create(source, source.Settings, StrippingMode.Automatic, missing, Context(), TestShader());

			Assert.IsTrue(rules.KeepsEverything);
			StringAssert.Contains("_TEST_MISSING", rules.KeepEverythingReason);
		}

		[Test]
		public void ShaderVariantCollections_AddTheirVariants_AndTheirNames()
		{
			var shader = TestShader();
			var collection = new ShaderVariantCollection { name = "Test Collection" };
			var other = new ShaderVariantCollection { name = "Other Shader Only" };
			try
			{
				collection.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.Normal, "_TEST_B", "_TEST_SOFT"));
				collection.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.Normal, "_TEST_A"));

				var source = new ConfigurableTestSource(Schema);
				source.KeepEverywhere(Type(StrippingTestShader.TypeNone));
				source.Settings.Collections.Add(collection);
				source.Settings.Collections.Add(null);
				source.Settings.Collections.Add(other);

				var rules = Automatic(source, shader);

				Assert.IsFalse(rules.KeepsEverything);
				Assert.AreEqual(3, rules.Keep.Length, "The feature's pattern and the collection's two variants.");
				CollectionAssert.Contains(rules.SourceNames, "Test Collection (2 variants)");
				Assert.AreEqual(2, rules.SourceNames.Count, "No name for the null entry or a collection without this shader.");
				Assert.AreEqual(0b111UL, Schema.GetValues(rules.KeptValues, 0));
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(collection);
				UnityEngine.Object.DestroyImmediate(other);
			}
		}

		[Test]
		public void CustomMode_IgnoresTheSourceAndCollections()
		{
			var source = new ConfigurableTestSource(Schema);
			source.Throw(ShaderCompilerPlatform.D3D);
			source.Settings.DefaultSelection.Deny(Schema, 0, StrippingTestShader.TypeB);

			var rules = StrippingRules.Create(source, source.Settings, StrippingMode.Custom, Schema, Context(), null);

			Assert.IsFalse(rules.KeepsEverything);
			Assert.AreEqual(0b011UL, Schema.GetValues(rules.KeptValues, 0));
			CollectionAssert.IsEmpty(source.Calls, "The source isn't asked in Custom mode.");
		}
	}
}
