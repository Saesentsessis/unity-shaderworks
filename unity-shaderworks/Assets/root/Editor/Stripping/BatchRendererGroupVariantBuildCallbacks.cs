using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Begins and ends <see cref="BatchRendererGroupVariantBuild"/> around every player build.
	/// </summary>
	internal sealed class BatchRendererGroupVariantBuildCallbacks : IPreprocessBuildWithReport, IPostprocessBuildWithReport
	{
		/// <summary>
		/// First: other callbacks may read Unity's setting, and after the build it's put back before they run.
		/// </summary>
		public int callbackOrder => int.MinValue;

		public void OnPreprocessBuild(BuildReport report)
		{
			// Left from a failed build, or from an Editor that crashed.
			BatchRendererGroupVariantBuild.End();
			BatchRendererGroupStrippingRecovery.Recover();

			// A scripts-only build reuses the last build's data on purpose.
			if ((report.summary.options & BuildOptions.BuildScriptsOnly) != 0)
				return;

			BatchRendererGroupVariantBuild.Begin(report.summary.platform,
				ShaderWorksProjectSettings.instance.BatchRendererGroupVariants, BatchRendererGroupVariantRequests.CreateSources(),
				BatchRendererGroupStrippingSwitch.Create());
		}

		public void OnPostprocessBuild(BuildReport report) => BatchRendererGroupVariantBuild.End();
	}
}
