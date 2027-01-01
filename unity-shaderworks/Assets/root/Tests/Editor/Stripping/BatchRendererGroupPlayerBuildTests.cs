using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Real player builds with three shaders that have BatchRendererGroup variants: what Unity hands the stripper, what is
	/// left of it, and that Unity's own setting is as before after every build.
	/// </summary>
	public class BatchRendererGroupPlayerBuildTests
	{
		private const string AssetDirectory = "Assets/ShaderWorksBatchRendererGroupTest";
		private const string ScenePath = AssetDirectory + "/Test.unity";
		private const string OutputDirectory = "Temp/ShaderWorksBatchRendererGroupTest";
		private const string ReportPath = StrippingSession.ReportDirectory + "/" + BatchRendererGroupVariantReport.FileName + ".json";
		private const string All = BatchRendererGroupVariantSettings.AllTargets;
		private const BatchRendererGroupVariantChoice Keep = BatchRendererGroupVariantChoice.Keep;
		private const BatchRendererGroupVariantChoice Strip = BatchRendererGroupVariantChoice.Strip;

		private static BatchRendererGroupVariantSettings Settings => ShaderWorksProjectSettings.instance.BatchRendererGroupVariants;

		private string _settingsBefore;
		private byte[] _graphicsBefore;
		private BatchRendererGroupVariantMode _modeBefore;

		[OneTimeSetUp]
		public void OneTimeSetUp()
		{
			var target = EditorUserBuildSettings.activeBuildTarget;
			if (BuildPipeline.GetBuildTargetGroup(target) != BuildTargetGroup.Standalone
			    || BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target) == false)
				Assert.Ignore("Needs a desktop build target.");

			if (BatchRendererGroupVariantBuild.IsEntitiesGraphicsInstalled())
				Assert.Ignore("Written for projects without Entities Graphics.");

			_settingsBefore = EditorJsonUtility.ToJson(ShaderWorksProjectSettings.instance);
			Directory.CreateDirectory(AssetDirectory + "/Resources");
			BatchRendererGroupTestShaders.Create(AssetDirectory);
			foreach (var name in new[] { BatchRendererGroupTestShaders.Kept, BatchRendererGroupTestShaders.Other, BatchRendererGroupTestShaders.Always })
				AssetDatabase.CreateAsset(new Material(Shader.Find(name)), $"{AssetDirectory}/Resources/{name.Substring(name.LastIndexOf('/') + 1)}.mat");

			EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ScenePath);
			AssetDatabase.SaveAssets();
			Assert.IsTrue(BatchRendererGroupStrippingSwitch.Create().TryRead(out _modeBefore, out var problem), problem);
		}

		[OneTimeTearDown]
		public void OneTimeTearDown()
		{
			if (_settingsBefore == null)
				return;

			EditorJsonUtility.FromJsonOverwrite(_settingsBefore, ShaderWorksProjectSettings.instance);
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			AssetDatabase.DeleteAsset(AssetDirectory);
			if (Directory.Exists(OutputDirectory))
				Directory.Delete(OutputDirectory, true);
		}

		[SetUp]
		public void SetUp()
		{
			EditorJsonUtility.FromJsonOverwrite("{\"MonoBehaviour\":{\"batchRendererGroupVariants\":" +
			                                    JsonUtility.ToJson(new BatchRendererGroupVariantSettings { ChoosePerShader = true }) + "}}",
				ShaderWorksProjectSettings.instance);
			Assert.IsTrue(Settings.ChoosePerShader);
			Assert.IsEmpty(Settings.Selections);
			_graphicsBefore = File.ReadAllBytes(BatchRendererGroupStrippingSwitch.ProjectSettingsPath);
		}

		[TearDown]
		public void TearDown()
		{
			BatchRendererGroupBuildTestSource.ShaderNames = null;
			BatchRendererGroupFailingBuild.Active = false;
			BatchRendererGroupVariantBuild.End();
			SetUnitySetting(_modeBefore);
		}

		[Test, Timeout(900000)]
		public void Ticks_DecideWhatThePlayerGets_AlsoInIncrementalBuilds()
		{
			SetUnitySetting(BatchRendererGroupVariantMode.KeepIfEntitiesGraphics);
			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Keep);
			var report = Build();
			Assert.IsNotNull(report, "The first build strips.");
			Assert.IsTrue(report.switched);
			Assert.AreEqual("KeepIfEntitiesGraphics", report.unitySetting);
			AssertShader(report, BatchRendererGroupTestShaders.Kept, true, "ticked");
			AssertShader(report, BatchRendererGroupTestShaders.Other, false, "Unity's setting");

			// Removing these would leave a shader without any variant.
			var always = Entry(report, BatchRendererGroupTestShaders.Always);
			Assert.IsFalse(always.keep);
			Assert.AreEqual("Unity's setting, but always on in a pass", always.reason);
			Assert.AreEqual(always.variants, always.kept);

			Assert.IsNull(Build(), "Nothing changed: Unity reuses the data.");

			Settings.Choose(All, BatchRendererGroupTestShaders.Other, Keep);
			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Strip);
			Settings.Choose(All, "Not/In The Build", Keep);
			report = Build();
			Assert.IsNotNull(report, "Changed ticks: the build strips again.");
			AssertShader(report, BatchRendererGroupTestShaders.Kept, false, "unticked");
			AssertShader(report, BatchRendererGroupTestShaders.Other, true, "ticked");
			CollectionAssert.AreEqual(new[] { "Not/In The Build" }, report.notInBuild);

			// Turned off after switched builds: the data must not keep their variants.
			Settings.ChoosePerShader = false;
			var variants = BuildAndCount(out var batchRendererGroupVariants);
			Assert.Greater(variants, 0, "Turned off: Unity packs the data again.");
			Assert.AreEqual(0, batchRendererGroupVariants, "Unity stripped them.");
		}

		[Test, Timeout(900000)]
		public void Requests_AreKeptWithoutAClick_UnlessUnitysSettingIsStripAll()
		{
			SetUnitySetting(BatchRendererGroupVariantMode.KeepIfEntitiesGraphics);
			BatchRendererGroupBuildTestSource.ShaderNames = new[] { BatchRendererGroupTestShaders.Kept };
			var report = Build();
			Assert.IsNotNull(report);
			AssertShader(report, BatchRendererGroupTestShaders.Kept, true, "requested by " + BatchRendererGroupBuildTestSource.Name);
			AssertShader(report, BatchRendererGroupTestShaders.Other, false, "Unity's setting");

			SetUnitySetting(BatchRendererGroupVariantMode.StripAll);
			LogAssert.Expect(LogType.Warning, new Regex("Strip All, so variants that packages need are stripped"));
			Assert.Greater(BuildAndCount(out var batchRendererGroupVariants), 0);
			Assert.AreEqual(0, batchRendererGroupVariants);

			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Keep);
			report = Build();
			Assert.IsNotNull(report);
			Assert.AreEqual("StripAll", report.unitySetting);
			AssertShader(report, BatchRendererGroupTestShaders.Kept, true, "ticked");
			AssertShader(report, BatchRendererGroupTestShaders.Other, false, "Unity's setting");
		}

		[Test, Timeout(900000)]
		public void KeepAll_StripsOnlyWhatIsUnticked()
		{
			SetUnitySetting(BatchRendererGroupVariantMode.KeepAll);
			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Strip);
			var report = Build();
			Assert.IsNotNull(report);
			Assert.IsFalse(report.switched);
			AssertShader(report, BatchRendererGroupTestShaders.Kept, false, "unticked");
			AssertShader(report, BatchRendererGroupTestShaders.Other, true, "Unity's setting");
		}

		[Test, Timeout(900000)]
		public void AFailedBuild_PutsUnitysSettingBack()
		{
			SetUnitySetting(BatchRendererGroupVariantMode.StripAll);
			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Keep);
			BatchRendererGroupFailingBuild.Active = true;
			Assert.AreEqual(BuildResult.Failed, Run(false).summary.result);
			Assert.AreEqual(BatchRendererGroupVariantMode.KeepAll, BatchRendererGroupFailingBuild.ModeSeen);

			// The Editor's next update does this (BatchRendererGroupVariantBuildTests).
			BatchRendererGroupVariantBuild.End();
			AssertUnitySettingIsBack(BatchRendererGroupVariantMode.StripAll);

			BatchRendererGroupFailingBuild.Active = false;
			Assert.IsNotNull(Build(), "The next build works.");
		}

		[Test, Timeout(900000)]
		public void AScriptsOnlyBuild_TouchesNothing()
		{
			SetUnitySetting(BatchRendererGroupVariantMode.KeepIfEntitiesGraphics);
			Settings.Choose(All, BatchRendererGroupTestShaders.Kept, Keep);
			Build();
			BatchRendererGroupFailingBuild.ModeSeen = null;

			Assert.AreEqual(0, BuildAndCount(out _, BuildOptions.BuildScriptsOnly));
			Assert.AreEqual(BatchRendererGroupVariantMode.KeepIfEntitiesGraphics, BatchRendererGroupFailingBuild.ModeSeen);
		}

		private static BatchRendererGroupVariantReport.ShaderEntry Entry(BatchRendererGroupVariantReport report, string shader)
			=> report.shaders.Single(entry => entry.shader == shader);

		private static void AssertShader(BatchRendererGroupVariantReport report, string shader, bool keep, string reason)
		{
			var entry = Entry(report, shader);
			Assert.Greater(entry.variants, 0, shader + ": Unity handed them over.");
			Assert.AreEqual(keep, entry.keep, shader);
			Assert.AreEqual(keep ? entry.variants : 0, entry.kept, shader);
			Assert.AreEqual(reason, entry.reason, shader);
		}

		private static void SetUnitySetting(BatchRendererGroupVariantMode mode)
		{
			var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(BatchRendererGroupStrippingSwitch.ProjectSettingsPath)[0]);
			settings.FindProperty(BatchRendererGroupStrippingSwitch.PropertyName).intValue = (int)mode;
			settings.ApplyModifiedPropertiesWithoutUndo();
			AssetDatabase.SaveAssets();
		}

		private static void AssertUnitySettingIsBack(BatchRendererGroupVariantMode mode)
		{
			Assert.IsTrue(BatchRendererGroupStrippingSwitch.Create().TryRead(out var now, out var problem), problem);
			Assert.AreEqual(mode, now);
			Assert.IsFalse(BatchRendererGroupStrippingSwitch.HasRecord);
			Assert.IsNull(BatchRendererGroupVariantBuild.Current);
		}

		/// <summary>
		/// The build's report, null if Unity reused the last build's data.
		/// </summary>
		private BatchRendererGroupVariantReport Build()
		{
			if (File.Exists(ReportPath))
				File.Delete(ReportPath);

			Run();
			return File.Exists(ReportPath) ? JsonUtility.FromJson<BatchRendererGroupVariantReport>(File.ReadAllText(ReportPath)) : null;
		}

		/// <summary>
		/// How many variants of the test shaders reached the end of the stripping.
		/// </summary>
		private int BuildAndCount(out int batchRendererGroupVariants, BuildOptions options = BuildOptions.None)
		{
			BatchRendererGroupVariantCounter.Reset();
			Run(true, options);
			batchRendererGroupVariants = BatchRendererGroupVariantCounter.BatchRendererGroup;
			return BatchRendererGroupVariantCounter.Variants;
		}

		private BuildReport Run(bool succeeds = true, BuildOptions options = BuildOptions.None)
		{
			var target = EditorUserBuildSettings.activeBuildTarget;
			Assert.IsTrue(BatchRendererGroupStrippingSwitch.Create().TryRead(out var mode, out _));
			_graphicsBefore = File.ReadAllBytes(BatchRendererGroupStrippingSwitch.ProjectSettingsPath);

			// Until the test is over (setting it in SetUp doesn't last): a build that fails on purpose logs errors.
			LogAssert.ignoreFailingMessages = true;
			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = new[] { ScenePath },
				locationPathName = OutputDirectory + "/Test" + (target == BuildTarget.StandaloneWindows64 ? ".exe" : string.Empty),
				target = target,
				targetGroup = BuildTargetGroup.Standalone,
				options = BuildOptions.Development | options
			});

			CollectionAssert.AreEqual(_graphicsBefore, File.ReadAllBytes(BatchRendererGroupStrippingSwitch.ProjectSettingsPath),
				"The settings file is as before.");
			if (succeeds == false)
				return report;

			Assert.AreEqual(BuildResult.Succeeded, report.summary.result);
			AssertUnitySettingIsBack(mode);
			return report;
		}
	}
}
