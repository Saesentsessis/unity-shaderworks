using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Notes Unity's setting during a build and makes the build fail if a test asks for it.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Set and reset by the tests around their builds.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupFailingBuild : IPreprocessBuildWithReport
	{
		public static bool Active { get; set; }

		internal static BatchRendererGroupVariantMode? ModeSeen { get; set; }

		public int callbackOrder => 10000;

		public void OnPreprocessBuild(BuildReport report)
		{
			ModeSeen = BatchRendererGroupStrippingSwitch.Create().TryRead(out var mode, out _) ? mode : null;
			if (Active)
				throw new BuildFailedException("On purpose: a ShaderWorks test.");
		}
	}
}
