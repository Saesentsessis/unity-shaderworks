using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Editor start: puts Unity's setting back if the Editor crashed during a build that had switched it.
	/// </summary>
	internal static class BatchRendererGroupStrippingRecovery
	{
		[InitializeOnLoadMethod]
		private static void Initialize()
		{
			// Later: assets can't be loaded yet.
			if (BatchRendererGroupStrippingSwitch.HasRecord)
				EditorApplication.delayCall += Recover;
		}

		/// <summary>
		/// Also called by every build before it starts: one from the command line can come before the Editor's first update.
		/// </summary>
		public static void Recover()
		{
			if (BatchRendererGroupStrippingSwitch.HasRecord == false || BatchRendererGroupVariantBuild.Current != null)
				return;

			if (BatchRendererGroupStrippingSwitch.Create().Recover())
				Debug.Log(StrippingSession.LogPrefix + "The Editor closed during a build that had switched \"BatchRendererGroup " +
				          "Variants\" in the Graphics settings to Keep All. It has its value from before the build again.");
		}
	}
}
