using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// What makes the next build strip again.
	/// </summary>
	public class StrippingKeyTests
	{
		private const string CollectionPath = "Assets/ShaderWorksKeyTest.shadervariants";

		private readonly KeySource _source = new();

		private string Key => StrippingKey.Of(new IShaderStrippingSource[] { _source });

		[SetUp]
		public void SetUp()
		{
			_source.Settings = new ShaderStrippingSettings();
			_source.Schemas = new[] { StrippingTestShader.Schema };
		}

		[TearDown]
		public void TearDown() => AssetDatabase.DeleteAsset(CollectionPath);

		[Test]
		public void Of_EqualSettings_IsTheSame()
		{
			_source.Settings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
			var key = Key;

			_source.Settings = new ShaderStrippingSettings();
			Assert.AreNotEqual(key, Key);
			_source.Settings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
			Assert.AreEqual(key, Key);
		}

		[Test]
		public void Of_EveryKindOfSetting_ChangesIt()
		{
			var keys = new HashSet<string> { Key };
			void Changes(string what) => Assert.IsTrue(keys.Add(Key), what);

			_source.Settings.Mode = StrippingMode.Custom;
			Changes("mode");
			_source.Settings.CountInactiveSources = true;
			Changes("inactive sources");
			_source.Settings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeA);
			Changes("a denied value");
			_source.Settings.AddOverride("Android").Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
			Changes("an override");
			_source.Settings.AddExclusion(StrippingTestShader.Schema);
			Changes("an exclusion");
			_source.Settings.WriteReport = false;
			Changes("the report");
			_source.Schemas = new[] { StrippingTestShader.Schema, StrippingTestShader.StageSchema };
			Changes("a schema");
			_source.Schemas = Array.Empty<ShaderKeywordSchema>();
			Changes("no schema");
		}

		[Test]
		public void Of_ACollection_FollowsItsContentAndNotTheSession()
		{
			var collection = new ShaderVariantCollection();
			AssetDatabase.CreateAsset(collection, CollectionPath);
			var without = Key;
			_source.Settings.Collections.Add(collection);
			var empty = Key;
			Assert.AreNotEqual(without, empty);

			// An instance ID in the text would differ in the next Editor session.
			var json = EditorJsonUtility.ToJson(_source.Settings);
			StringAssert.Contains(AssetDatabase.AssetPathToGUID(CollectionPath), json);
			StringAssert.DoesNotContain("instanceID", json);

			var shader = Shader.Find(StrippingTestShader.Name);
			Assert.IsTrue(collection.Add(new ShaderVariantCollection.ShaderVariant { shader = shader, keywords = new[] { "_TEST_A" } }));
			EditorUtility.SetDirty(collection);
			AssetDatabase.SaveAssets();
			Assert.AreNotEqual(empty, Key);
		}

		[Test]
		public void Of_ASourceThatThrows_StillGivesAKey()
		{
			var key = Key;
			_source.Settings = null;
			Assert.AreNotEqual(key, Key);
			_source.Schemas = null;
			Assert.IsNotEmpty(Key);
		}

		/// <summary>
		/// Without a public constructor, so builds don't create it.
		/// </summary>
		private sealed class KeySource : IShaderStrippingSource
		{
			internal KeySource()
			{
			}

			public string Id => "test.shaderworks.key";

			public string DisplayName => "Key Test";

			public IReadOnlyList<ShaderKeywordSchema> Schemas { get; set; }

			public ShaderStrippingSettings Settings { get; set; }

			public void CollectAutomaticPatterns(StrippingContext context, ShaderKeywordSchema schema, List<VariantBits> patterns,
				List<string> sourceNames)
			{
			}
		}
	}
}
