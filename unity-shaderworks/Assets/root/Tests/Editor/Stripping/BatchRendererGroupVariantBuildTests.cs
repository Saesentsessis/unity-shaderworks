using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// What a build does before and after Unity compiles its shaders: when it touches Unity's setting, what it warns about,
	/// what it says in the end. Every unexpected warning fails a test here.
	/// </summary>
	public class BatchRendererGroupVariantBuildTests
	{
		private const string AssetPath = "Assets/ShaderWorksBuildSettingTest.asset";
		private const string RecordDirectory = "Temp/ShaderWorksBuildSettingTest";
		private const string Shader = "Test/Shader";
		private const string All = BatchRendererGroupVariantSettings.AllTargets;
		private const BatchRendererGroupVariantChoice Keep = BatchRendererGroupVariantChoice.Keep;
		private const BatchRendererGroupVariantChoice Strip = BatchRendererGroupVariantChoice.Strip;
		private const int Default = (int)BatchRendererGroupVariantMode.KeepIfEntitiesGraphics;
		private const int StripAll = (int)BatchRendererGroupVariantMode.StripAll;
		private const int KeepAll = (int)BatchRendererGroupVariantMode.KeepAll;

		private BatchRendererGroupSettingTestAsset _asset;
		private BatchRendererGroupVariantSettings _settings;
		private IBatchRendererGroupVariantSource[] _sources;

		private static BuildTarget Target => EditorUserBuildSettings.activeBuildTarget;

		[SetUp]
		public void SetUp()
		{
			if (BatchRendererGroupVariantBuild.IsEntitiesGraphicsInstalled())
				Assert.Ignore("Written for projects without Entities Graphics.");

			_asset = ScriptableObject.CreateInstance<BatchRendererGroupSettingTestAsset>();
			AssetDatabase.CreateAsset(_asset, AssetPath);
			_settings = new BatchRendererGroupVariantSettings { ChoosePerShader = true };
			_sources = Array.Empty<IBatchRendererGroupVariantSource>();
		}

		[TearDown]
		public void TearDown()
		{
			BatchRendererGroupVariantBuild.End();
			AssetDatabase.DeleteAsset(AssetPath);
			if (Directory.Exists(RecordDirectory))
				Directory.Delete(RecordDirectory, true);

			LogAssert.NoUnexpectedReceived();
		}

		private void Begin(int mode, string assetPath = AssetPath)
		{
			// Puts the last build's value back before the test sets its own.
			BatchRendererGroupVariantBuild.End();
			_asset.Mode = mode;
			BatchRendererGroupVariantBuild.Begin(Target, _settings, _sources,
				new BatchRendererGroupStrippingSwitch(assetPath, RecordDirectory + "/Record.json", () => null));
		}

		private void Request(params string[] names) => _sources = new IBatchRendererGroupVariantSource[] { new BatchRendererGroupRequestTestSource("Package", names) };

		[TestCase(Default)]
		[TestCase(StripAll)]
		[TestCase(KeepAll)]
		public void Off_NeverTouchesAnything(int mode)
		{
			_settings.ChoosePerShader = false;
			_settings.Choose(All, Shader, Keep);
			_settings.Choose(All, "Other", Strip);

			Begin(mode);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(mode, _asset.Mode);
			Assert.AreEqual(string.Empty, BatchRendererGroupVariantBuild.CurrentKey);
		}

		[TestCase(Default, true)]
		[TestCase(StripAll, true)]
		[TestCase(KeepAll, false)]
		public void Off_WithARequestThatUnityStrips_WarnsOnce(int mode, bool warns)
		{
			_settings.ChoosePerShader = false;
			Request("B", "A");
			if (warns)
				LogAssert.Expect(LogType.Warning, new Regex(@"Unity strips variants that packages need: A \(Package\); B \(Package\)\..*Choose per Shader.*Keep All"));

			Begin(mode);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(mode, _asset.Mode);
		}

		[TestCase(Default)]
		[TestCase(StripAll)]
		[TestCase(KeepAll)]
		public void On_WithNothingChosenOrRequested_LeavesItToUnity(int mode)
		{
			Begin(mode);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(mode, _asset.Mode);
		}

		[TestCase(Default)]
		[TestCase(StripAll)]
		public void Ticked_SwitchesUntilTheEnd(int mode)
		{
			_settings.Choose(All, Shader, Keep);

			Begin(mode);
			Assert.IsNotNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(KeepAll, _asset.Mode);

			BatchRendererGroupVariantBuild.End();
			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(mode, _asset.Mode);
		}

		[Test]
		public void Ticked_ForAnotherTargetOnly_LeavesItToUnity()
		{
			_settings.Choose("AnotherTarget", Shader, Keep);

			Begin(Default);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
		}

		[Test]
		public void Requested_WithUnitysDefault_SwitchesWithoutAClick()
		{
			Request(Shader);

			Begin(Default);

			Assert.AreEqual(KeepAll, _asset.Mode);
		}

		[Test]
		public void Requested_ButUnticked_LeavesItToUnity()
		{
			Request(Shader);
			_settings.Choose(All, Shader, Strip);

			Begin(Default);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(Default, _asset.Mode);
		}

		[Test]
		public void Requested_WithStripAll_IsRefusedWithAWarning()
		{
			Request(Shader);
			LogAssert.Expect(LogType.Warning, new Regex(@"Strip All, so variants that packages need are stripped: Test/Shader \(Package\)"));

			Begin(StripAll);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[Test]
		public void Requested_WithStripAll_AndTicked_IsKept()
		{
			Request(Shader);
			_settings.Choose(All, Shader, Keep);

			Begin(StripAll);

			Assert.AreEqual(KeepAll, _asset.Mode);
		}

		[Test]
		public void Unticked_WithKeepAll_StripsWithoutSwitching()
		{
			_settings.Choose(All, Shader, Strip);

			Begin(KeepAll);

			Assert.IsNotNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(KeepAll, _asset.Mode);
			Assert.IsFalse(Directory.Exists(RecordDirectory), "Nothing to put back.");
		}

		[Test]
		public void WhenTheSettingCannotBeFound_WarnsWithTheShaders_AndLeavesItToUnity()
		{
			_settings.Choose(All, Shader, Keep);
			_settings.Choose(All, "Unticked", Strip);
			LogAssert.Expect(LogType.Warning, new Regex(@"Couldn't switch Unity's setting.*lack their variants in the player: Test/Shader\."));

			Begin(Default, "Assets/Missing.asset");

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
		}

		[Test]
		public void WhenThePreparationFails_WarnsAndPutsEverythingBack()
		{
			_settings.Choose(All, Shader, Keep);
			_sources = new IBatchRendererGroupVariantSource[] { null };
			LogAssert.Expect(LogType.Warning, new Regex("The build does what Unity's setting says, because something went wrong"));

			Begin(Default);

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(Default, _asset.Mode);
			Assert.IsFalse(Directory.Exists(RecordDirectory) && Directory.GetFiles(RecordDirectory).Length > 0);
		}

		[Test]
		public void Begin_AfterABuildThatNeverEnded_RecordsTheOriginalValue()
		{
			_settings.Choose(All, Shader, Keep);
			Begin(StripAll);

			// The next build's own switch: a failed build had no callback.
			BatchRendererGroupVariantBuild.Begin(Target, _settings, _sources,
				new BatchRendererGroupStrippingSwitch(AssetPath, RecordDirectory + "/Record.json", () => null));
			Assert.AreEqual(KeepAll, _asset.Mode);
			BatchRendererGroupVariantBuild.End();
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[UnityTest]
		public IEnumerator ABuildThatNeverEnds_IsEndedByTheEditorsNextUpdate()
		{
			_settings.Choose(All, Shader, Keep);
			Begin(StripAll);
			Assert.AreEqual(KeepAll, _asset.Mode);

			var timeout = EditorApplication.timeSinceStartup + 10.0;
			while (BatchRendererGroupVariantBuild.Current != null && EditorApplication.timeSinceStartup < timeout)
				yield return null;

			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
			Assert.AreEqual(StripAll, _asset.Mode);
		}

		[Test]
		public void CurrentKey_FollowsEverythingThatDecides()
		{
			var keys = new HashSet<string>();
			void Changes(string what, int mode = Default)
			{
				Begin(mode);
				Assert.IsTrue(keys.Add(BatchRendererGroupVariantBuild.CurrentKey), what);
				Begin(mode);
				Assert.IsFalse(keys.Add(BatchRendererGroupVariantBuild.CurrentKey), what + ": the same twice.");
			}

			Changes("turned on");
			_settings.Choose(All, Shader, Keep);
			Changes("a tick");
			_settings.Choose(All, Shader, Strip);
			Changes("unticked");
			_settings.Choose("AnotherTarget", Shader, Keep);
			Changes("another target's choice");
			Request("A");
			Changes("a request");
			Request("A", "B");
			Changes("one more");
			Changes("Unity's setting", KeepAll);
			_settings.WriteReport = false;
			Changes("the report");
		}

		[Test]
		public void CurrentKey_IsPartOfTheStrippingKey_OnlyWhileTurnedOn()
		{
			var sources = Array.Empty<IShaderStrippingSource>();
			_settings.Choose(All, Shader, Keep);
			Begin(Default);
			var on = StrippingKey.Of(sources, BatchRendererGroupVariantBuild.CurrentKey);
			_settings.ChoosePerShader = false;
			Begin(Default);

			Assert.AreNotEqual(on, StrippingKey.Of(sources, BatchRendererGroupVariantBuild.CurrentKey));
			Assert.AreEqual(StrippingKey.Of(sources), StrippingKey.Of(sources, BatchRendererGroupVariantBuild.CurrentKey));
		}

		[Test]
		public void FormatSummary_NamesWhatWasChosenOrRequested()
		{
			var report = new BatchRendererGroupVariantReport();
			void Add(string shader, bool keep, string reason, int variants) => report.shaders.Add(new BatchRendererGroupVariantReport.ShaderEntry
				{ shader = shader, keep = keep, reason = reason, variants = variants, kept = keep ? variants : 0 });
			Add("Cloth", true, "requested by Unity XPBD", 12);
			Add("Crowd", true, "ticked", 36);
			Add("Lit", false, "Unity's setting", 100);
			Add("Unlit", false, "unticked", 20);

			Assert.AreEqual("[Shader Stripping] BatchRendererGroup: kept 48 variants of 2 shaders (Cloth: requested by Unity XPBD; " +
			                "Crowd: ticked), stripped 120 of 2 others (Unlit: unticked).", BatchRendererGroupVariantBuild.FormatSummary(report));
		}

		[Test]
		public void FormatSummary_CountsWhatHappened_NotWhatWasDecided()
		{
			var report = new BatchRendererGroupVariantReport();
			void Add(string shader, bool keep, string reason, int variants, int kept) => report.shaders.Add(
				new BatchRendererGroupVariantReport.ShaderEntry { shader = shader, keep = keep, reason = reason, variants = variants, kept = kept });
			Add("Always", false, "Unity's setting, but always on in a pass", 4, 4);
			Add("NoneLeft", true, "ticked", 0, 0);
			Add("NoneThere", false, "Unity's setting", 0, 0);
			Add("Lit", false, "Unity's setting", 8, 0);

			Assert.AreEqual("[Shader Stripping] BatchRendererGroup: kept 4 variants of 2 shaders (Always: Unity's setting, but always on in " +
			                "a pass; NoneLeft: ticked), stripped 8 of 1 other.", BatchRendererGroupVariantBuild.FormatSummary(report));
		}

		[Test]
		public void FormatSummary_OneShaderAndNothingElse()
		{
			var report = new BatchRendererGroupVariantReport();
			report.shaders.Add(new BatchRendererGroupVariantReport.ShaderEntry { shader = "Lit", keep = true, reason = "Unity's setting", variants = 4, kept = 4 });

			Assert.AreEqual("[Shader Stripping] BatchRendererGroup: kept 4 variants of 1 shader, stripped 0 of 0 others.",
				BatchRendererGroupVariantBuild.FormatSummary(report));
		}
	}
}
