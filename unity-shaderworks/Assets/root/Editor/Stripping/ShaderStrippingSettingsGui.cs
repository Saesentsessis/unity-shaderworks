using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Draws one package's <see cref="ShaderStrippingSettings"/> (IMGUI), for its Project Settings page: the mode, the
	/// Automatic options, Custom's values per keyword group (a default selection and overrides per build target and
	/// graphics API, as tabs), the excluded combinations, and a preview of what a build for the active target would keep,
	/// per graphics API. Keep one instance per page (it holds foldouts, tabs and the cached preview).
	/// </summary>
	/// <remarks>
	/// Anything that changes which controls are drawn (tabs, the preview, the inherited-selection note) is recomputed on
	/// Layout only, so Layout and the events after it draw the same controls.
	/// </remarks>
#if UNITY_6000_5_OR_NEWER
	// Immutable: labels and tooltips.
	[NoAutoStaticsCleanup]
#endif
	public sealed class ShaderStrippingSettingsGui
	{
		private const string AnyValue = "Any";
		private const float ButtonWidth = 24f;
		private const string NoEffectNote = "Strips nothing until a value is picked for at least one group.";
		private const string DefaultTab = "Default";
		private const string AllApisTab = "All Graphics APIs";

		private static readonly GUIContent HeaderLabel = new("Shader Variant Stripping",
			"Which variants of this package's shaders player builds compile. Only affects builds: the Editor always has every variant.");
		private static readonly GUIContent ModeLabel = new("Mode",
			"Automatic: keep what the build's render pipeline assets use, plus the variants of the listed shader variant collections. Custom: keep every combination of the values ticked below.");
		private static readonly GUIContent CountInactiveLabel = new("Count Inactive Features",
			"Also keep the variants of render features turned off on their renderer, for projects that turn them on from scripts.");
		private static readonly GUIContent CollectionsLabel = new("Shader Variant Collections",
			"Variants listed in these collections are always kept in Automatic mode: setups the build's render pipeline assets don't show, such as pipeline assets assigned from scripts.");
		private static readonly GUIContent ExclusionsLabel = new("Excluded Combinations",
			"Stripped in every mode: each entry picks a value for some keyword groups (Any for the others), and every variant with all of them is stripped. An entry only applies to passes that have every group it picks.");
		private static readonly GUIContent ImportLabel = new("Import from Automatic",
			"Tick exactly the values Automatic would keep for the shown selection: the active build target for Default, else the shown target (and graphics API).");
		private static readonly GUIContent SelectionTabsLabel = new("Applies To",
			"Default applies to every build target and graphics API without an override. A target's override replaces it for that target; a graphics API's override replaces the target's for that API. A compiler platform shared by two overridden APIs (Direct3D 11 and 12 before Unity 6000.7) keeps both selections' values.");
		private static readonly GUIContent LogSummaryLabel = new("Log Summary", "Log one line per shader at the end of each build.");
		private static readonly GUIContent WriteReportLabel = new("Write Report", "Write a JSON report of each build's stripping to Logs/ShaderStripping/.");
		private static readonly GUIContent RefreshLabel = new("Refresh", "Recompute the preview (render pipeline assets and features may have changed).");
		private static readonly GUIContent AddLabel = new("+", "Add");
		private static readonly GUIContent RemoveLabel = new("-", "Remove");

		private static void Record(Object owner, string name)
		{
			if (owner != null)
				Undo.RecordObject(owner, name);
		}

		private static bool DrawToggle(Object owner, GUIContent label, bool value, Action<bool> apply)
		{
			EditorGUI.BeginChangeCheck();
			var newValue = EditorGUILayout.Toggle(label, value);
			if (EditorGUI.EndChangeCheck() == false)
				return false;

			Record(owner, "Change " + label.text);
			apply(newValue);
			return true;
		}

		/// <summary>
		/// A list's add button, right-aligned under its remove buttons.
		/// </summary>
		private static bool AddButton()
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.FlexibleSpace();
				return GUILayout.Button(AddLabel, GUILayout.Width(ButtonWidth));
			}
		}

		/// <summary>
		/// Installed build targets by target name (<see cref="GraphicsApiPlatforms.TargetNameOf"/>), in enum order.
		/// </summary>
		private static Dictionary<string, List<BuildTarget>> InstalledTargets()
		{
			var targets = new Dictionary<string, List<BuildTarget>>(StringComparer.Ordinal);
			foreach (var field in typeof(BuildTarget).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
			{
				if (field.IsDefined(typeof(ObsoleteAttribute), false))
					continue;

				var target = (BuildTarget)field.GetValue(null);
				var group = BuildPipeline.GetBuildTargetGroup(target);
				if (group == BuildTargetGroup.Unknown || BuildPipeline.IsBuildTargetSupported(group, target) == false)
					continue;

				string name;
				try
				{
					name = GraphicsApiPlatforms.TargetNameOf(target);
				}
				catch (ArgumentException)
				{
					continue;
				}

				if (targets.TryGetValue(name, out var list) == false)
					targets.Add(name, list = new List<BuildTarget>());

				if (list.Contains(target) == false)
					list.Add(target);
			}

			return targets;
		}

		private static bool DrawSelectionValues(Object owner, CustomSelection selection, ShaderKeywordSchema schema)
		{
			var changed = false;
			for (var g = 0; g < schema.Groups.Count; g++)
			{
				var group = schema.Groups[g];
				EditorGUILayout.LabelField(group.DisplayName);
				using (new EditorGUI.IndentLevelScope())
				{
					for (var v = 0; v < group.Count; v++)
					{
						EditorGUI.BeginChangeCheck();
						var keep = EditorGUILayout.ToggleLeft(group.Values[v].DisplayName, selection.IsDenied(schema, g, v) == false);
						if (EditorGUI.EndChangeCheck() == false)
							continue;

						Record(owner, "Change Kept Keyword Values");
						if (keep)
							selection.Keep(schema, g, v);
						else
							selection.Deny(schema, g, v);

						changed = true;
					}
				}
			}

			return changed;
		}

		private static int Toolbar(int selected, string[] labels)
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.Space(EditorGUI.indentLevel * 15f);
				return GUILayout.Toolbar(selected, labels, EditorStyles.miniButton);
			}
		}

		private static bool SameLabels(string[] labels, List<string> names)
		{
			if (labels.Length != names.Count)
				return false;

			for (var i = 0; i < labels.Length; i++)
			{
				if (string.Equals(labels[i], names[i], StringComparison.Ordinal) == false)
					return false;
			}

			return true;
		}

		private static ShaderKeywordSchema FindSchema(IShaderStrippingSource source, string schemaId)
		{
			if (schemaId == null)
				return null;

			foreach (var schema in source.Schemas)
			{
				if (schema.Matches(schemaId))
					return schema;
			}

			return null;
		}

		private readonly Dictionary<string, bool> _foldouts = new();
		private readonly List<StrippingPreview> _previews = new();
		private readonly List<string> _targetNames = new();
		private readonly List<string> _apiNames = new();
		private Dictionary<string, List<BuildTarget>> _installedTargets;

		/// <summary>
		/// The shown Custom selection: a target name ("" = Default) and a graphics API name ("" = the whole target).
		/// </summary>
		private string _targetTab = string.Empty;

		private string _apiTab = string.Empty;

		/// <summary>
		/// A tab clicked in this event, applied on the next Layout (null: none).
		/// </summary>
		private string _pendingTargetTab;

		private string _pendingApiTab;

		/// <summary>
		/// Computed on Layout: the tab rows' labels, the shown selection and whether it is this tab's own.
		/// </summary>
		private string[] _targetTabLabels = Array.Empty<string>();

		private string[] _apiTabLabels = Array.Empty<string>();
		private CustomSelection _shownSelection;
		private bool _shownEditable = true;

		/// <summary>
		/// Computed on Layout: what the preview counts, and why Import from Automatic can't run on the shown tab (or null).
		/// </summary>
		private BuildTarget _previewTarget;

		private string _previewApi = string.Empty;
		private string _previewLabel = string.Empty;
		private string _importBlockedReason;

		/// <summary>
		/// Scratch list for <see cref="ExcludedCombination.TryGetPattern"/>, reused every draw.
		/// </summary>
		private readonly List<int> _exclusionGroups = new();
		private bool _previewStale = true;

		/// <summary>
		/// A change made outside <see cref="Draw"/> (a context menu), reported by the next call.
		/// </summary>
		private bool _pendingChange;

		/// <summary>
		/// Draws the settings; changes are recorded for Undo on <paramref name="owner"/>.
		/// </summary>
		/// <returns>Whether anything changed (the caller saves).</returns>
		public bool Draw(Object owner, ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			var changed = _pendingChange;
			_pendingChange = false;

			if (Event.current.type == EventType.Layout)
				RefreshTabs(settings);

			EditorGUILayout.LabelField(HeaderLabel, EditorStyles.boldLabel);
			using (new EditorGUI.IndentLevelScope())
			{
				EditorGUI.BeginChangeCheck();
				var mode = (StrippingMode)EditorGUILayout.EnumPopup(ModeLabel, settings.Mode);
				if (EditorGUI.EndChangeCheck())
				{
					Record(owner, "Change Stripping Mode");
					settings.Mode = mode;
					changed = true;
				}

				changed |= settings.Mode == StrippingMode.Automatic
					? DrawAutomatic(owner, settings)
					: DrawCustom(owner, settings, source);

				EditorGUILayout.Space();
				changed |= DrawExclusions(owner, settings, source);

				EditorGUILayout.Space();
				changed |= DrawToggle(owner, LogSummaryLabel, settings.LogSummary, value => settings.LogSummary = value);
				changed |= DrawToggle(owner, WriteReportLabel, settings.WriteReport, value => settings.WriteReport = value);

				if (changed)
					_previewStale = true;

				EditorGUILayout.Space();
				DrawPreview(settings, source);
			}

			return changed;
		}

		/// <summary>
		/// Recomputes the preview on the next draw (after Undo, or when something outside the settings changed).
		/// </summary>
		public void MarkPreviewStale() => _previewStale = true;

		private bool DrawAutomatic(Object owner, ShaderStrippingSettings settings)
		{
			var changed = DrawToggle(owner, CountInactiveLabel, settings.CountInactiveSources, value => settings.CountInactiveSources = value);

			EditorGUILayout.LabelField(CollectionsLabel);
			using (new EditorGUI.IndentLevelScope())
			{
				var collections = settings.Collections;
				var removed = -1;
				for (var i = 0; i < collections.Count; i++)
				{
					using (new EditorGUILayout.HorizontalScope())
					{
						EditorGUI.BeginChangeCheck();
						var collection = (ShaderVariantCollection)EditorGUILayout.ObjectField(collections[i], typeof(ShaderVariantCollection), false);
						if (EditorGUI.EndChangeCheck())
						{
							Record(owner, "Change Shader Variant Collection");
							collections[i] = collection;
							changed = true;
						}

						if (GUILayout.Button(RemoveLabel, GUILayout.Width(ButtonWidth)))
							removed = i;
					}
				}

				if (removed >= 0)
				{
					Record(owner, "Remove Shader Variant Collection");
					collections.RemoveAt(removed);
					changed = true;
				}

				if (AddButton())
				{
					Record(owner, "Add Shader Variant Collection");
					collections.Add(null);
					changed = true;
				}
			}

			return changed;
		}

		private bool DrawCustom(Object owner, ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			var changed = DrawSelectionTabs(owner, settings);
			var selection = _shownSelection ?? settings.DefaultSelection;

			if (_shownEditable == false)
			{
				var inherited = selection.IsDefault ? DefaultTab : selection.Target;
				EditorGUILayout.HelpBox($"Uses the {inherited} selection (shown below). Turn the override on to change it here.",
					MessageType.None);
			}

			using (new EditorGUI.DisabledScope(_shownEditable == false))
			{
				foreach (var schema in source.Schemas)
				{
					if (Foldout(schema.Id, schema.DisplayName) == false)
						continue;

					using (new EditorGUI.IndentLevelScope())
					{
						changed |= DrawSelectionValues(owner, selection, schema);
						changed |= DrawImportButton(owner, settings, source, schema, selection);
					}
				}
			}

			return changed;
		}

		private bool DrawImportButton(Object owner, ShaderStrippingSettings settings, IShaderStrippingSource source,
			ShaderKeywordSchema schema, CustomSelection selection)
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.Space(EditorGUI.indentLevel * 15f);
				using (new EditorGUI.DisabledScope(_importBlockedReason != null))
				{
					var label = _importBlockedReason == null ? ImportLabel : new GUIContent(ImportLabel.text, _importBlockedReason);
					if (GUILayout.Button(label, GUILayout.ExpandWidth(false)) == false || TryImportContext(settings, out var context) == false)
						return false;

					Record(owner, "Import Stripping from Automatic");
					selection.SetPattern(schema, StrippingPreview.KeptValuesOf(source, settings, StrippingMode.Automatic, schema, context));
					return true;
				}
			}
		}

		/// <summary>
		/// The tab rows (Default and every installed or overridden target; then the shown target's graphics APIs) and the
		/// override toggles. A click is applied on the next Layout.
		/// </summary>
		private bool DrawSelectionTabs(Object owner, ShaderStrippingSettings settings)
		{
			EditorGUILayout.LabelField(SelectionTabsLabel);
			var targetIndex = Math.Max(0, Array.IndexOf(_targetTabLabels, _targetTab.Length == 0 ? DefaultTab : _targetTab));
			var newTargetIndex = Toolbar(targetIndex, _targetTabLabels);
			if (newTargetIndex != targetIndex)
			{
				_pendingTargetTab = newTargetIndex == 0 ? string.Empty : _targetTabLabels[newTargetIndex];
				_pendingApiTab = string.Empty;
			}

			if (_targetTab.Length == 0)
				return false;

			var changed = DrawOverrideToggle(owner, settings, _targetTab, string.Empty, $"Override for {_targetTab}");

			var apiIndex = Math.Max(0, Array.IndexOf(_apiTabLabels, _apiTab.Length == 0 ? AllApisTab : _apiTab));
			var newApiIndex = Toolbar(apiIndex, _apiTabLabels);
			if (newApiIndex != apiIndex)
			{
				_pendingTargetTab = _targetTab;
				_pendingApiTab = newApiIndex == 0 ? string.Empty : _apiTabLabels[newApiIndex];
			}

			if (_apiTab.Length > 0)
				changed |= DrawOverrideToggle(owner, settings, _targetTab, _apiTab, $"Override for {_targetTab} > {_apiTab}");

			return changed;
		}

		private bool DrawOverrideToggle(Object owner, ShaderStrippingSettings settings, string target, string api, string label)
		{
			var overridden = settings.FindOverride(target, api) != null;
			EditorGUI.BeginChangeCheck();
			var newOverridden = EditorGUILayout.ToggleLeft(label, overridden);
			if (EditorGUI.EndChangeCheck() == false || newOverridden == overridden)
				return false;

			Record(owner, newOverridden ? "Add Stripping Override" : "Remove Stripping Override");
			if (newOverridden)
				settings.AddOverride(target, api);
			else
				settings.RemoveOverride(target, api);

			return true;
		}

		/// <summary>
		/// On Layout: applies a clicked tab, rebuilds the tab rows, and works out the shown selection, the preview's target
		/// and whether Import can run.
		/// </summary>
		private void RefreshTabs(ShaderStrippingSettings settings)
		{
			_installedTargets ??= InstalledTargets();

			if (_pendingTargetTab != null)
			{
				_targetTab = _pendingTargetTab;
				_apiTab = _pendingApiTab ?? string.Empty;
				_pendingTargetTab = null;
				_pendingApiTab = null;
				_previewStale = true;
			}

			RefreshTargetTabs(settings);
			RefreshApiTabs(settings);

			_shownSelection = settings.SelectionFor(_targetTab, _apiTab);
			_shownEditable = _targetTab.Length == 0 || _shownSelection.Is(_targetTab, _apiTab);
			RefreshPreviewScope(settings);
		}

		private void RefreshTargetTabs(ShaderStrippingSettings settings)
		{
			_targetNames.Clear();
			_targetNames.Add(DefaultTab);
			_targetNames.AddRange(_installedTargets.Keys);
			foreach (var selection in settings.CustomOverrides)
			{
				if (selection != null && _targetNames.Contains(selection.Target) == false)
					_targetNames.Add(selection.Target);
			}

			// A tab that went away (an override removed by Undo) falls back to Default.
			if (_targetTab.Length > 0 && _targetNames.Contains(_targetTab) == false)
			{
				_targetTab = string.Empty;
				_apiTab = string.Empty;
			}

			if (SameLabels(_targetTabLabels, _targetNames) == false)
				_targetTabLabels = _targetNames.ToArray();
		}

		private void RefreshApiTabs(ShaderStrippingSettings settings)
		{
			_apiNames.Clear();
			_apiNames.Add(AllApisTab);
			if (_targetTab.Length > 0 && _installedTargets.TryGetValue(_targetTab, out var buildTargets))
			{
				foreach (var buildTarget in buildTargets)
				{
					foreach (var api in PlayerSettings.GetGraphicsAPIs(buildTarget))
					{
						var name = api.ToString();
						if (_apiNames.Contains(name) == false)
							_apiNames.Add(name);
					}
				}
			}

			foreach (var selection in settings.CustomOverrides)
			{
				if (selection != null && selection.Target == _targetTab && selection.GraphicsApi.Length > 0
				    && _apiNames.Contains(selection.GraphicsApi) == false)
					_apiNames.Add(selection.GraphicsApi);
			}

			if (_apiTab.Length > 0 && _apiNames.Contains(_apiTab) == false)
				_apiTab = string.Empty;

			if (SameLabels(_apiTabLabels, _apiNames) == false)
				_apiTabLabels = _apiNames.ToArray();
		}

		/// <summary>
		/// What the preview counts: in Custom mode the shown tab's target (and API), else the active build target; and
		/// whether Import from Automatic can run on the shown tab.
		/// </summary>
		private void RefreshPreviewScope(ShaderStrippingSettings settings)
		{
			var active = EditorUserBuildSettings.activeBuildTarget;
			var target = active;
			var api = string.Empty;
			_importBlockedReason = null;

			if (_targetTab.Length > 0)
			{
				var installed = _installedTargets.TryGetValue(_targetTab, out var buildTargets);
				var apiMapped = _apiTab.Length == 0 || GraphicsApiPlatforms.IsMapped(_apiTab);

				if (installed == false)
					_importBlockedReason = $"The {_targetTab} build target isn't installed in this Editor.";
				else if (apiMapped == false)
					_importBlockedReason = $"{_apiTab} isn't a graphics API this Editor maps to a shader compiler platform.";

				if (installed && settings.Mode == StrippingMode.Custom)
				{
					target = buildTargets.Contains(active) ? active : buildTargets[0];
					api = apiMapped ? _apiTab : string.Empty;
				}
			}

			if (target != _previewTarget || api != _previewApi)
				_previewStale = true;

			_previewTarget = target;
			_previewApi = api;
			_previewLabel = api.Length > 0 ? $"Preview ({target} > {api})" : $"Preview ({target})";
		}

		/// <summary>
		/// What "Import from Automatic" asks for: the active build target for Default; else the shown target (its first
		/// installed build target) and, for an API tab, that API's compiler platform. False when the shown tab's target
		/// isn't installed or its API isn't mapped (the button is disabled then).
		/// </summary>
		private bool TryImportContext(ShaderStrippingSettings settings, out StrippingContext context)
		{
			context = null;
			if (_importBlockedReason != null)
				return false;

			context = StrippingPreview.CreateContext(settings, _previewTarget);
			if (_apiTab.Length == 0)
				return true;

			if (Enum.TryParse(_apiTab, out GraphicsDeviceType api) == false
			    || GraphicsApiPlatforms.TryGetCompilerPlatform(api, out var platform) == false)
				return false;

			context = context.ForPlatform(platform, new[] { api });
			return true;
		}

		private bool DrawExclusions(Object owner, ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			var changed = false;
			EditorGUILayout.LabelField(ExclusionsLabel);

			using (new EditorGUI.IndentLevelScope())
			{
				var exclusions = settings.Exclusions;
				var removed = -1;
				for (var i = 0; i < exclusions.Count; i++)
				{
					var exclusion = exclusions[i];
					var schema = FindSchema(source, exclusion?.SchemaId);

					using (new EditorGUILayout.HorizontalScope())
					{
						var title = schema != null ? schema.DisplayName : $"Unknown shader ({exclusion?.SchemaId}), kept as is";
						EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
						if (GUILayout.Button(RemoveLabel, GUILayout.Width(ButtonWidth)))
							removed = i;
					}

					if (schema == null)
						continue;

					using (new EditorGUI.IndentLevelScope())
					{
						for (var g = 0; g < schema.Groups.Count; g++)
						{
							var group = schema.Groups[g];
							var options = new string[group.Count + 1];
							options[0] = AnyValue;
							for (var v = 0; v < group.Count; v++)
								options[v + 1] = group.Values[v].DisplayName;

							EditorGUI.BeginChangeCheck();
							var selected = EditorGUILayout.Popup(group.DisplayName, exclusion.GetValue(schema, g) + 1, options) - 1;
							if (EditorGUI.EndChangeCheck())
							{
								Record(owner, "Change Excluded Combination");
								exclusion.SetValue(schema, g, selected);
								changed = true;
							}
						}

						// Any everywhere, or a picked value the shader no longer has.
						if (exclusion.TryGetPattern(schema, out _, _exclusionGroups) == false)
							EditorGUILayout.HelpBox(NoEffectNote, MessageType.None);
					}
				}

				if (removed >= 0)
				{
					Record(owner, "Remove Excluded Combination");
					exclusions.RemoveAt(removed);
					changed = true;
				}

				if (AddButton())
					changed |= AddExclusion(owner, settings, source);
			}

			return changed;
		}

		/// <returns>Whether the exclusion was added now (with several schemas, a menu adds it later).</returns>
		private bool AddExclusion(Object owner, ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			if (source.Schemas.Count == 1)
			{
				Record(owner, "Add Excluded Combination");
				settings.AddExclusion(source.Schemas[0]);
				return true;
			}

			var menu = new GenericMenu();
			foreach (var schema in source.Schemas)
			{
				menu.AddItem(new GUIContent(schema.DisplayName), false, () =>
				{
					Record(owner, "Add Excluded Combination");
					settings.AddExclusion(schema);
					_pendingChange = true;
				});
			}

			menu.ShowAsContext();
			return false;
		}

		private void DrawPreview(ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.LabelField(_previewLabel, EditorStyles.miniBoldLabel);
				if (GUILayout.Button(RefreshLabel, GUILayout.ExpandWidth(false)))
					_previewStale = true;
			}

			// Recomputed on Layout only, so Layout and Repaint draw the same controls.
			if (_previewStale && Event.current.type == EventType.Layout)
			{
				BuildPreviews(settings, source);
				_previewStale = false;
			}

			using (new EditorGUI.IndentLevelScope())
			{
				foreach (var preview in _previews)
					DrawPreviewBox(preview);
			}
		}

		/// <summary>
		/// One preview per schema and compiler platform of the preview's target (only the shown API's on an API tab), as
		/// builds do; one for the whole target when none of its APIs is mapped.
		/// </summary>
		private void BuildPreviews(ShaderStrippingSettings settings, IShaderStrippingSource source)
		{
			_previews.Clear();
			var context = StrippingPreview.CreateContext(settings, _previewTarget);
			var platforms = new List<ShaderCompilerPlatform>();
			var apiContexts = new List<StrippingContext>();

			if (_previewApi.Length > 0 && Enum.TryParse(_previewApi, out GraphicsDeviceType shownApi)
			                           && GraphicsApiPlatforms.TryGetCompilerPlatform(shownApi, out var shownPlatform))
			{
				apiContexts.Add(context.ForPlatform(shownPlatform, new[] { shownApi }));
			}
			else
			{
				foreach (var api in PlayerSettings.GetGraphicsAPIs(_previewTarget))
				{
					if (GraphicsApiPlatforms.TryGetCompilerPlatform(api, out var platform) && platforms.Contains(platform) == false)
					{
						platforms.Add(platform);
						apiContexts.Add(context.ForPlatform(platform));
					}
				}
			}

			foreach (var schema in source.Schemas)
			{
				if (apiContexts.Count == 0)
					_previews.Add(StrippingPreview.Create(source, settings, settings.Mode, schema, context));

				foreach (var apiContext in apiContexts)
					_previews.Add(StrippingPreview.Create(source, settings, settings.Mode, schema, apiContext));
			}
		}

		private static void DrawPreviewBox(StrippingPreview preview)
		{
			var type = MessageType.Info;
			var apis = preview.Context.GraphicsApis;
			var title = apis.Count > 0
				? $"{preview.Schema.DisplayName} ({string.Join(", ", apis)})"
				: preview.Schema.DisplayName;
			string text;
			if (preview.Error != null)
			{
				text = $"{title}: {preview.Error}.";
				type = MessageType.Warning;
			}
			else if (preview.KeepEverythingReason != null)
			{
				text = $"{title}: keeps all {preview.Counts.Variants} variants ({preview.KeepEverythingReason})." + StageLine(preview, false);
				type = MessageType.Warning;
			}
			else if (preview.StripsEverything)
			{
				text = $"{title}: strips all {preview.Counts.Variants} variants: nothing draws with it here.";
				if (preview.SourceNames.Count > 0)
					text += "\nUsed by: " + string.Join(", ", preview.SourceNames);
			}
			else
			{
				text = $"{title}: keeps {preview.Counts.Kept} of {preview.Counts.Variants} variants." + StageLine(preview, true);
				if (preview.SourceNames.Count > 0)
					text += "\nFor: " + string.Join(", ", preview.SourceNames);

				if (preview.Counts.Kept == 0)
					type = MessageType.Warning;
			}

			EditorGUILayout.HelpBox(text, type);
		}

		/// <summary>
		/// The preview's line per stage ("Per stage: vertex keeps 2 of 2, fragment keeps 3 of 6."), or empty.
		/// </summary>
		private static string StageLine(StrippingPreview preview, bool kept)
		{
			if (preview.StageCounts.Count == 0)
				return string.Empty;

			var line = new System.Text.StringBuilder("\nPer stage: ");
			for (var i = 0; i < preview.StageCounts.Count; i++)
			{
				var stage = preview.StageCounts[i];
				if (i > 0)
					line.Append(", ");

				line.Append(stage.Stage.ToString().ToLowerInvariant());
				if (kept)
					line.Append(" keeps ").Append(stage.Counts.Kept).Append(" of");

				line.Append(' ').Append(stage.Counts.Variants);
			}

			return line.Append('.').ToString();
		}

		private bool Foldout(string key, string label)
		{
			_foldouts.TryGetValue(key, out var open);
			var newOpen = EditorGUILayout.Foldout(open, label, true);
			_foldouts[key] = newOpen;
			return newOpen;
		}
	}
}
