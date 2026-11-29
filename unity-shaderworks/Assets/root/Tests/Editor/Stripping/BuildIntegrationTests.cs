using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The real build path: an asset bundle build of <c>Shaders/StrippingTest.shader</c> hands real variants to the
	/// stripper (Unity's <c>ShaderCompilerData</c> can't be built in a test), and the report shows what it kept per
	/// pass, stage and compiler platform.
	/// </summary>
	public class BuildIntegrationTests
	{
		private const string OutputDirectory = "Temp/ShaderWorksBundleTest";

		private static string ReportPath => Path.Combine("Logs/ShaderStripping", IntegrationTestSource.SourceId + ".json");

		[Test, Timeout(900000)]
		public void AnAssetBundleBuild_StripsTheTestShader_PerPassStageAndPlatform()
		{
			var shader = Shader.Find(StrippingTestShader.Name);
			Assert.IsNotNull(shader);

			var settings = new ShaderStrippingSettings { Mode = StrippingMode.Custom };
			settings.DefaultSelection.Deny(StrippingTestShader.Schema, 0, StrippingTestShader.TypeB);
			IntegrationTestSource.TestSettings = settings;
			IntegrationTestSource.Active = true;
			StrippingSession.End();
			if (File.Exists(ReportPath))
				File.Delete(ReportPath);

			Directory.CreateDirectory(OutputDirectory);
			try
			{
				var bundle = new AssetBundleBuild
				{
					assetBundleName = "shaderworks-stripping-test",
					assetNames = new[] { AssetDatabase.GetAssetPath(shader) }
				};
				// Some Editor versions log their own errors during asset bundle builds (6000.3.16: a TypeDB message about
				// the project's test assemblies); this test judges the stripping by its report, not by Unity's log.
				LogAssert.ignoreFailingMessages = true;
				var manifest = BuildPipeline.BuildAssetBundles(OutputDirectory, new[] { bundle },
					BuildAssetBundleOptions.ForceRebuildAssetBundle, EditorUserBuildSettings.activeBuildTarget);
				Assert.IsNotNull(manifest, "The bundle built.");

				// Asset bundle builds have no post-build callback: end the session now to write the report.
				StrippingSession.End();
			}
			finally
			{
				LogAssert.ignoreFailingMessages = false;
				IntegrationTestSource.Active = false;
				IntegrationTestSource.TestSettings = new ShaderStrippingSettings();
				Directory.Delete(OutputDirectory, true);
			}

			Assert.IsTrue(File.Exists(ReportPath), "The build wrote the source's report.");
			var report = JsonUtility.FromJson<ShaderStrippingReport>(File.ReadAllText(ReportPath));
			var entry = report.shaders.Single(shaderEntry => shaderEntry.shader == StrippingTestShader.Name);

			Assert.AreEqual("Custom", entry.mode);
			Assert.Greater(entry.variants, 0);
			Assert.IsNotEmpty(entry.platforms, "At least one compiler platform.");
			Assert.IsTrue(entry.platforms.All(platform => string.IsNullOrEmpty(platform.graphicsApis) == false),
				"Each platform names the build's graphics APIs for it.");

			var both = entry.snippets.Where(row => row.pass == "Both").ToArray();
			var soft = entry.snippets.Where(row => row.pass == "Soft").ToArray();
			Assert.IsNotEmpty(both);
			Assert.IsNotEmpty(soft);
			foreach (var row in both)
				Assert.AreEqual(row.variants * 2, row.kept * 3, $"Both ({row.stage}, {row.platform}): B is denied, None and A kept.");

			foreach (var row in soft)
				Assert.AreEqual(row.variants, row.kept, $"Soft ({row.stage}, {row.platform}): no type group, everything kept.");

			Assert.AreEqual(0, entry.unrecognized);
		}
	}
}
