using UnityEditor;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// ShaderWorks' own settings for the project, in <c>ProjectSettings/ShaderWorks.asset</c> (versioned with the project,
	/// never part of a build). The file exists once something was changed. Packages keep their stripping settings themselves.
	/// </summary>
	[FilePath("ProjectSettings/ShaderWorks.asset", FilePathAttribute.Location.ProjectFolder)]
	internal sealed class ShaderWorksProjectSettings : ScriptableSingleton<ShaderWorksProjectSettings>
	{
		[SerializeField] private BatchRendererGroupVariantSettings batchRendererGroupVariants = new();

		public BatchRendererGroupVariantSettings BatchRendererGroupVariants
			=> batchRendererGroupVariants ??= new BatchRendererGroupVariantSettings();

		private void OnEnable()
		{
			// Editable, so Undo can record it.
			hideFlags &= ~HideFlags.NotEditable;
		}

		/// <summary>
		/// Writes the settings to their file.
		/// </summary>
		public void SaveSettings() => Save(true);
	}
}
