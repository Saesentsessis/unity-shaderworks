using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// The Project Settings > ShaderWorks > BatchRendererGroup page.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: search keywords.
	[NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupVariantSettingsProvider : SettingsProvider
	{
		public const string PagePath = "Project/ShaderWorks/BatchRendererGroup";

		private static readonly HashSet<string> SearchKeywords = new()
		{
			"ShaderWorks", "BatchRendererGroup", "BRG", "DOTS_INSTANCING_ON", "Shader", "Variant", "Stripping", "Build"
		};

		[SettingsProvider]
		private static SettingsProvider Create() => new BatchRendererGroupVariantSettingsProvider();

		private readonly BatchRendererGroupVariantSettingsGui _gui = new();

		private BatchRendererGroupVariantSettingsProvider() : base(PagePath, SettingsScope.Project, SearchKeywords)
		{
		}

		public override void OnGUI(string searchContext)
		{
			var settings = ShaderWorksProjectSettings.instance;
			EditorGUIUtility.labelWidth = 240f;
			if (_gui.Draw(settings, settings.BatchRendererGroupVariants))
				settings.SaveSettings();
		}

		public override void OnActivate(string searchContext, VisualElement rootElement)
		{
			Undo.undoRedoPerformed += OnUndoRedo;
			_gui.MarkStale();
		}

		public override void OnDeactivate() => Undo.undoRedoPerformed -= OnUndoRedo;

		private void OnUndoRedo()
		{
			ShaderWorksProjectSettings.instance.SaveSettings();
			_gui.MarkStale();
			Repaint();
		}
	}
}
