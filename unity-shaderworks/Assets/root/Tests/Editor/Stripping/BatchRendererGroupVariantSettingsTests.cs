using System;
using NUnit.Framework;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The stored choices about BatchRendererGroup variants: only what the user chose, in a file that merges well.
	/// </summary>
	public class BatchRendererGroupVariantSettingsTests
	{
		private const string All = BatchRendererGroupVariantSettings.AllTargets;
		private const BatchRendererGroupVariantChoice None = BatchRendererGroupVariantChoice.None;
		private const BatchRendererGroupVariantChoice Keep = BatchRendererGroupVariantChoice.Keep;
		private const BatchRendererGroupVariantChoice Strip = BatchRendererGroupVariantChoice.Strip;

		[Test]
		public void NewSettings_AreOffAndEmpty()
		{
			var settings = new BatchRendererGroupVariantSettings();

			Assert.IsFalse(settings.ChoosePerShader, "Nobody's build changes before it's turned on.");
			Assert.IsTrue(settings.LogSummary);
			Assert.IsTrue(settings.WriteReport);
			Assert.IsEmpty(settings.Selections);
			Assert.AreEqual(None, settings.ChoiceOf(All, "A"));
			Assert.AreEqual(BatchRendererGroupVariantSettings.CurrentVersion, settings.Version);
		}

		[Test]
		public void Choose_ReplacesTheChoice_AndNoneTakesItBack()
		{
			var settings = new BatchRendererGroupVariantSettings();

			settings.Choose(All, "A", Keep);
			Assert.AreEqual(Keep, settings.ChoiceOf(All, "A"));
			settings.Choose(All, "A", Keep);
			Assert.AreEqual(1, settings.Find(All).Kept.Count, "Twice is once.");

			settings.Choose(All, "A", Strip);
			Assert.AreEqual(Strip, settings.ChoiceOf(All, "A"));
			Assert.IsEmpty(settings.Find(All).Kept);

			settings.Choose(All, "A", None);
			Assert.AreEqual(None, settings.ChoiceOf(All, "A"));
			Assert.IsEmpty(settings.Selections, "An empty selection leaves nothing in the file.");

			settings.Choose(All, "A", None);
			Assert.IsEmpty(settings.Selections);
		}

		[Test]
		public void Choose_TargetsAreSeparate()
		{
			var settings = new BatchRendererGroupVariantSettings();
			settings.Choose("Android", "A", Strip);
			settings.Choose(All, "A", Keep);

			Assert.AreEqual(Strip, settings.ChoiceOf("Android", "A"));
			Assert.AreEqual(Keep, settings.ChoiceOf(All, "A"));
			Assert.AreEqual(None, settings.ChoiceOf("Standalone", "A"));

			settings.Choose("Android", "A", None);
			Assert.IsNull(settings.Find("Android"));
			Assert.AreEqual(Keep, settings.ChoiceOf(All, "A"));
		}

		[Test]
		public void Choose_TheOrderOfClicks_DoesNotChangeTheFile()
		{
			var first = new BatchRendererGroupVariantSettings();
			first.Choose("Standalone", "B", Keep);
			first.Choose("Standalone", "A", Keep);
			first.Choose(All, "C", Strip);
			var second = new BatchRendererGroupVariantSettings();
			second.Choose(All, "C", Keep);
			second.Choose(All, "C", Strip);
			second.Choose("Standalone", "A", Keep);
			second.Choose("Standalone", "B", Keep);

			Assert.AreEqual(JsonUtility.ToJson(first), JsonUtility.ToJson(second));
			CollectionAssert.AreEqual(new[] { "A", "B" }, first.Find("Standalone").Kept);
		}

		[Test]
		public void Choose_AfterAMergeMixedUpTheOrder_StillFindsEverything()
		{
			var settings = JsonUtility.FromJson<BatchRendererGroupVariantSettings>(
				"{\"selections\":[{\"target\":\"\",\"kept\":[\"C\",\"A\",\"B\"],\"stripped\":[]}]}");

			Assert.AreEqual(Keep, settings.ChoiceOf(All, "A"));
			Assert.AreEqual(Keep, settings.ChoiceOf(All, "C"));
			settings.Choose(All, "C", Strip);
			CollectionAssert.AreEqual(new[] { "A", "B" }, settings.Find(All).Kept);
			CollectionAssert.AreEqual(new[] { "C" }, settings.Find(All).Stripped);
		}

		[Test]
		public void Choose_WithoutAShaderName_Throws()
		{
			var settings = new BatchRendererGroupVariantSettings();

			Assert.Throws<ArgumentException>(() => settings.Choose(All, string.Empty, Keep));
			Assert.Throws<ArgumentException>(() => settings.Choose(All, null, Keep));
		}

		[Test]
		public void Serialization_KeepsEverything()
		{
			var settings = new BatchRendererGroupVariantSettings { ChoosePerShader = true, LogSummary = false, WriteReport = false };
			settings.Choose(All, "Removed/Shader", Keep);
			settings.Choose("RemovedTarget", "A", Strip);

			var loaded = JsonUtility.FromJson<BatchRendererGroupVariantSettings>(JsonUtility.ToJson(settings));

			Assert.IsTrue(loaded.ChoosePerShader);
			Assert.IsFalse(loaded.LogSummary);
			Assert.IsFalse(loaded.WriteReport);
			Assert.AreEqual(Keep, loaded.ChoiceOf(All, "Removed/Shader"), "Shaders the project doesn't have now stay.");
			Assert.AreEqual(Strip, loaded.ChoiceOf("RemovedTarget", "A"), "So do targets.");
		}
	}
}
