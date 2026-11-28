using System;
using System.IO;
using DeviceMatching;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Dev-only tools for the device filter matcher measurement (ShaderWorks' docs/dev/PerPlatformStripping.md): the
/// benchmark in the Editor, and release Android players with or without each matcher, to compare their size. Copy into
/// a dev project's Assets/Editor (see docs/dev/DeviceMatching/README.md).
/// </summary>
public static class DeviceMatchingTools
{
	private const string DefaultApplicationId = "com.saesentsessis.devicematching";

	/// <summary>
	/// <c>-executeMethod DeviceMatchingTools.RunBenchmarkFromCommandLine -matcherOut &lt;file&gt;</c>.
	/// </summary>
	public static void RunBenchmarkFromCommandLine()
	{
		var succeeded = false;
		try
		{
			var lines = DeviceMatchingBenchmark.Run();
			foreach (var line in lines)
				Debug.Log(DeviceMatchingBenchmark.LogTag + line);

			var output = Argument("-matcherOut");
			if (output != null)
				File.WriteAllLines(output, lines);

			succeeded = true;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}

		EditorApplication.Exit(succeeded ? 0 : 1);
	}

	/// <summary>
	/// <c>-executeMethod DeviceMatchingTools.BuildSizeVariantFromCommandLine -matcherVariant none|wildcard|regex|both
	/// -matcherStripping Minimal|Low|Medium|High -matcherScene &lt;scene path&gt; [-matcherAppId &lt;id&gt;] -matcherOut
	/// &lt;apk&gt;</c>: a release IL2CPP ARM64 player of the scene. The project's stripping level is restored afterwards.
	/// </summary>
	public static void BuildSizeVariantFromCommandLine()
	{
		var succeeded = false;
		var android = NamedBuildTarget.Android;
		var strippingLevel = PlayerSettings.GetManagedStrippingLevel(android);
		try
		{
			var variant = Argument("-matcherVariant") ?? "none";
			var defines = variant switch
			{
				"none" => Array.Empty<string>(),
				"wildcard" => new[] { "FULUMA_MATCHER_WILDCARD" },
				"regex" => new[] { "FULUMA_MATCHER_REGEX" },
				"both" => new[] { "FULUMA_MATCHER_WILDCARD", "FULUMA_MATCHER_REGEX" },
				_ => throw new ArgumentException($"Unknown variant '{variant}'.")
			};

			var level = (ManagedStrippingLevel)Enum.Parse(typeof(ManagedStrippingLevel), Argument("-matcherStripping") ?? "Minimal");
			var output = Argument("-matcherOut") ?? throw new ArgumentException("-matcherOut is required.");
			var scene = Argument("-matcherScene") ?? throw new ArgumentException("-matcherScene is required.");

			PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
			PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
			PlayerSettings.SetApplicationIdentifier(android, Argument("-matcherAppId") ?? DefaultApplicationId);
			PlayerSettings.SetManagedStrippingLevel(android, level);

			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = new[] { scene },
				locationPathName = output,
				target = BuildTarget.Android,
				targetGroup = BuildTargetGroup.Android,
				extraScriptingDefines = defines,
				options = BuildOptions.None
			});

			succeeded = report.summary.result == BuildResult.Succeeded;
			Debug.Log($"[DeviceMatch] size build {variant}, stripping {level}: {report.summary.result}, " +
			          $"{report.summary.totalSize} B, {report.summary.totalTime.TotalSeconds:F0} s, {output}");
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		finally
		{
			PlayerSettings.SetManagedStrippingLevel(android, strippingLevel);
		}

		EditorApplication.Exit(succeeded ? 0 : 1);
	}

	private static string Argument(string name)
	{
		var args = Environment.GetCommandLineArgs();
		var index = Array.IndexOf(args, name);
		return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
	}
}
