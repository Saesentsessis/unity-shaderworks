using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Makes a player build strip again after the stripping settings changed: Unity's incremental builds don't notice (see
	/// <see cref="PlayerDataCache"/>).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Build-time state: set before a build, cleared after it.
	[NoAutoStaticsCleanup]
#endif
	internal sealed class IncrementalBuildGuard : IPreprocessBuildWithReport, IPostprocessBuildWithReport
	{
		private const string LogPrefix = "[Shader Stripping] ";

		/// <summary>
		/// The running build's key, from before it: other post-build callbacks may already have put settings back. Null if unknown.
		/// </summary>
		private static string _key;

		/// <summary>
		/// Last: other build callbacks may still change settings.
		/// </summary>
		public int callbackOrder => int.MaxValue;

		public void OnPreprocessBuild(BuildReport report)
		{
			// Left from a failed build.
			_key = null;
			if (PacksData(report) == false)
				return;

			try
			{
				var key = StrippingKey.Of(StrippingSession.CreateSources(), BatchRendererGroupVariantBuild.CurrentKey);
				if (PlayerDataCache.Project.DiscardOthers(key) > 0)
					Debug.Log(LogPrefix + "The stripping settings changed since the last build: Unity packs the player's data again.");

				_key = key;
			}
			catch (Exception exception)
			{
				Debug.LogWarning($"{LogPrefix}Couldn't check whether the stripping settings changed since the last build. If they " +
				                 $"did, make a clean build. {exception.GetType().Name}: {exception.Message}");
			}
		}

		public void OnPostprocessBuild(BuildReport report)
		{
			var key = _key;
			_key = null;
			if (key == null)
				return;

			try
			{
				PlayerDataCache.Project.RecordNew(key);
			}
			catch (Exception)
			{
				// Only costs time: the next build packs the data once more.
			}
		}

		/// <summary>
		/// A scripts-only build reuses the last build's data on purpose.
		/// </summary>
		private static bool PacksData(BuildReport report) => (report.summary.options & BuildOptions.BuildScriptsOnly) == 0;
	}
}
