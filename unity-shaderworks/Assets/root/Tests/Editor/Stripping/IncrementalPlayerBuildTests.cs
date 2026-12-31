using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Real player builds in a row: only a build after changed stripping settings strips again. Fails if a Unity version
	/// keeps its cached player data elsewhere (<see cref="PlayerDataCache"/>).
	/// </summary>
	public class IncrementalPlayerBuildTests
	{
		private const string AssetDirectory = "Assets/ShaderWorksBuildTest";
		private const string ScenePath = AssetDirectory + "/Test.unity";
		private const string OutputDirectory = "Temp/ShaderWorksPlayerTest";

		private static string ReportPath => Path.Combine("Logs/ShaderStripping", IntegrationTestSource.SourceId + ".json");

		[Test, Timeout(900000)]
		public void ABuildAfterChangedSettings_StripsAgain_AndOneWithoutChangesDoesNot()
		{
			var target = EditorUserBuildSettings.activeBuildTarget;
			if (BuildPipeline.GetBuildTargetGroup(target) != BuildTargetGroup.Standalone
			    || BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target) == false)
				Assert.Ignore("Needs a desktop build target.");

			Directory.CreateDirectory(AssetDirectory + "/Resources");
			AssetDatabase.Refresh();
			try
			{
				AssetDatabase.CreateAsset(new Material(Shader.Find(StrippingTestShader.Name)), AssetDirectory + "/Resources/ShaderWorksBuildTest.mat");
				EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ScenePath);
				LogAssert.ignoreFailingMessages = true;
				IntegrationTestSource.TestSettings = new ShaderStrippingSettings { Mode = StrippingMode.Custom };
				IntegrationTestSource.Active = true;

				var everything = Build(target);
				Assert.IsNotNull(everything, "The first build strips.");
				Assert.AreEqual(everything.variants, everything.kept);

				Assert.IsNull(Build(target), "Nothing changed: Unity reuses the data.");

				IntegrationTestSource.TestSettings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
				var denied = Build(target);
				Assert.IsNotNull(denied, "Changed settings: the build strips again.");
				Assert.Less(denied.kept, denied.variants);

				Assert.IsNull(Build(target), "Nothing changed since: Unity reuses the data.");

				// A clean build, then the settings of the build before it.
				IntegrationTestSource.TestSettings.DefaultSelection.Keep(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
				Assert.IsNotNull(Build(target, BuildOptions.CleanBuildCache), "A clean build strips.");
				IntegrationTestSource.TestSettings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
				denied = Build(target);
				Assert.IsNotNull(denied, "Changed settings after a clean build: the build strips again.");
				Assert.Less(denied.kept, denied.variants);
			}
			finally
			{
				LogAssert.ignoreFailingMessages = false;
				IntegrationTestSource.Active = false;
				IntegrationTestSource.TestSettings = new ShaderStrippingSettings();
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				AssetDatabase.DeleteAsset(AssetDirectory);
				if (Directory.Exists(OutputDirectory))
					Directory.Delete(OutputDirectory, true);
			}
		}

		/// <summary>
		/// The test shader's entry in the build's report, null if the build didn't strip.
		/// </summary>
		private static ShaderStrippingReport.ShaderEntry Build(BuildTarget target, BuildOptions options = BuildOptions.None)
		{
			StrippingSession.End();
			if (File.Exists(ReportPath))
				File.Delete(ReportPath);

			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = new[] { ScenePath },
				locationPathName = OutputDirectory + "/Test" + (target == BuildTarget.StandaloneWindows64 ? ".exe" : string.Empty),
				target = target,
				targetGroup = BuildTargetGroup.Standalone,
				options = BuildOptions.Development | options
			});
			Assert.AreEqual(BuildResult.Succeeded, report.summary.result);
			StrippingSession.End();

			return File.Exists(ReportPath)
				? JsonUtility.FromJson<ShaderStrippingReport>(File.ReadAllText(ReportPath)).shaders.Single(entry => entry.shader == StrippingTestShader.Name)
				: null;
		}
	}
}
