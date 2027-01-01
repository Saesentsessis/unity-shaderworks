using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Draws the project's <see cref="BatchRendererGroupVariantSettings"/> (IMGUI). Keep one instance per page (it holds the
	/// shown tab and the shaders found in the project).
	/// </summary>
	/// <remarks>
	/// What is shown is worked out on Layout only, so Layout and the events after it draw the same controls.
	/// </remarks>
#if UNITY_6000_5_OR_NEWER
	// Immutable: labels and tooltips.
	[NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupVariantSettingsGui
	{
		private const string DefaultTab = "Default";
		private const string GraphicsSettingsPage = "Project/Graphics";
		private const string WebTarget = "WebGL";
		private const float RemoveWidth = 24f;

		/// <summary>
		/// Unity's setting and packages' requests can change outside the page.
		/// </summary>
		private const double RefreshSeconds = 1.0;

		private static readonly GUIContent ChoosePerShaderLabel = new("Choose per Shader in Player Builds",
			"BatchRendererGroup draws with shader variants of its own (DOTS_INSTANCING_ON); without them it draws nothing in a player. On: player builds keep the variants of the shaders ticked below and do with all others what Unity's setting says. If Unity would strip variants that are kept here, its setting is switched to Keep All for the time of the build. Off: Unity's setting alone decides.");
		private static readonly GUIContent OpenGraphicsLabel = new("Open Graphics Settings", "\"BatchRendererGroup Variants\" is under Shader Stripping.");
		private static readonly GUIContent TabsLabel = new("Applies To",
			"Default applies to every build target. What is chosen on a target's own tab comes first there, shader by shader.");
		private static readonly GUIContent RequestedLabel = new("Requested by Packages",
			"Packages draw with these shaders. They are kept unless you untick them: do that for parts of a package that you don't use.");
		private static readonly GUIContent ChosenLabel = new("Your Shaders", "Shaders that you ticked or unticked.");
		private static readonly GUIContent OthersLabel = new("Other Shaders with BatchRendererGroup Variants",
			"Everything else Find All found in the project and its packages. Tick or untick one to decide about it yourself.");
		private static readonly GUIContent AddLabel = new("Add Shader...", "Keep the BatchRendererGroup variants of a shader.");
		private static readonly GUIContent FindLabel = new("Find All", "List every shader of the project and its packages that has BatchRendererGroup variants. Loads all shaders, which can take a while.");
		private static readonly GUIContent RemoveLabel = new("-", "Take this choice back: packages' requests and Unity's setting decide again.");
		private static readonly GUIContent TurnOnLabel = new("Choose per Shader", "Turn the setting above on.");
		private static readonly GUIContent LogSummaryLabel = new("Log Summary", "Log one line at the end of each build.");
		private static readonly GUIContent WriteReportLabel = new("Write Report", "Write a JSON report of each build to Logs/ShaderStripping/.");

		private static string Describe(BatchRendererGroupVariantMode mode, bool entitiesGraphicsInstalled) => mode switch
		{
			BatchRendererGroupVariantMode.KeepIfEntitiesGraphics => "Keep if Entities Graphics" + (entitiesGraphicsInstalled ? " (installed)" : " (not installed)"),
			BatchRendererGroupVariantMode.StripAll => "Strip All",
			BatchRendererGroupVariantMode.KeepAll => "Keep All",
			_ => mode.ToString()
		};

		private readonly BatchRendererGroupVariantPage _page = new(name => Shader.Find(name) != null);
		private readonly GUIContent _name = new();
		private readonly GUIContent _reason = new();
		private readonly int _pickerId = "ShaderWorksBatchRendererGroupPicker".GetHashCode();

		private Dictionary<string, List<BuildTarget>> _installedTargets;
		private List<IBatchRendererGroupVariantSource> _sources;
		private SortedDictionary<string, string> _requests = new(StringComparer.Ordinal);
		private List<string> _found = new();
		private bool _searched;

		private string[] _tabs = { DefaultTab };
		private string _tab = BatchRendererGroupVariantSettings.AllTargets;
		private string _pendingTab;

		private string _unitySetting = string.Empty;
		private string _problem;
		private string _refusedShader;
		private bool _stale = true;
		private double _refreshedAt;

		/// <summary>
		/// Draws the settings; changes are recorded for Undo on <paramref name="owner"/>.
		/// </summary>
		/// <returns>Whether anything changed (the caller saves).</returns>
		public bool Draw(Object owner, BatchRendererGroupVariantSettings settings)
		{
			if (Event.current.type == EventType.Layout)
				Refresh(settings);

			var changed = HandlePickedShader(owner, settings);

			using (new EditorGUI.IndentLevelScope())
			{
				changed |= DrawToggle(owner, ChoosePerShaderLabel, settings.ChoosePerShader, value => settings.ChoosePerShader = value);
				DrawUnitySetting();

				if (settings.ChoosePerShader)
					changed |= DrawChoices(owner, settings);
				else
					changed |= DrawUnkeptRequests(owner, settings);
			}

			if (changed)
				_stale = true;

			return changed;
		}

		/// <summary>
		/// Works everything out again on the next Layout (after Undo, or when the page is opened).
		/// </summary>
		public void MarkStale() => _stale = true;

		private void Refresh(BatchRendererGroupVariantSettings settings)
		{
			if (_pendingTab != null)
			{
				_tab = _pendingTab;
				_pendingTab = null;
				_stale = true;
			}

			if (_stale == false && EditorApplication.timeSinceStartup - _refreshedAt < RefreshSeconds)
				return;

			_stale = false;
			_refreshedAt = EditorApplication.timeSinceStartup;
			_installedTargets ??= InstalledBuildTargets.Find();
			_sources ??= BatchRendererGroupVariantRequests.CreateSources();

			RefreshTabs(settings);
			RefreshRequests();

			var entitiesGraphics = BatchRendererGroupVariantBuild.IsEntitiesGraphicsInstalled();
			if (BatchRendererGroupStrippingSwitch.Create().TryRead(out var mode, out _problem))
				_unitySetting = Describe(mode, entitiesGraphics);
			else
				_unitySetting = "unknown";

			_page.Refresh(settings, _tab, mode, entitiesGraphics, _requests, _found);
		}

		private void RefreshTabs(BatchRendererGroupVariantSettings settings)
		{
			var tabs = new List<string> { DefaultTab };
			tabs.AddRange(_installedTargets.Keys);
			foreach (var selection in settings.Selections)
			{
				if (selection != null && selection.Target.Length > 0 && tabs.Contains(selection.Target) == false)
					tabs.Add(selection.Target);
			}

			// A tab that went away (its last choice was taken back) falls back to Default.
			if (_tab.Length > 0 && tabs.Contains(_tab) == false)
				_tab = BatchRendererGroupVariantSettings.AllTargets;

			_tabs = tabs.ToArray();
		}

		/// <summary>
		/// What packages ask for in builds for the shown target; on the Default tab, for any installed target.
		/// </summary>
		private void RefreshRequests()
		{
			_requests = new SortedDictionary<string, string>(StringComparer.Ordinal);
			if (_sources.Count == 0)
				return;

			foreach (var targets in _installedTargets)
			{
				if (_tab.Length > 0 && targets.Key != _tab)
					continue;

				foreach (var target in targets.Value)
				{
					foreach (var request in BatchRendererGroupVariantRequests.Collect(_sources, target, false))
						_requests[request.Key] = request.Value;
				}
			}
		}

		private void DrawUnitySetting()
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.LabelField("Unity's Setting", _unitySetting);
				if (GUILayout.Button(OpenGraphicsLabel, GUILayout.ExpandWidth(false)))
					SettingsService.OpenProjectSettings(GraphicsSettingsPage);
			}

			if (_problem != null)
				EditorGUILayout.HelpBox($"Can't switch Unity's setting in this Editor: {_problem}. Builds do what it says.", MessageType.Warning);
		}

		/// <summary>
		/// The setting is off: only what goes wrong then.
		/// </summary>
		private bool DrawUnkeptRequests(Object owner, BatchRendererGroupVariantSettings settings)
		{
			if (_requests.Count == 0 || _page.UnityKeeps)
				return false;

			var text = "Packages draw with BatchRendererGroup variants that Unity strips, so it will be missing in players:";
			foreach (var request in _requests)
				text += $"\n{request.Key} ({request.Value})";

			EditorGUILayout.HelpBox(text, MessageType.Warning);
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.FlexibleSpace();
				if (GUILayout.Button(TurnOnLabel) == false)
					return false;
			}

			Record(owner, "Choose BatchRendererGroup Variants per Shader");
			settings.ChoosePerShader = true;
			return true;
		}

		private bool DrawChoices(Object owner, BatchRendererGroupVariantSettings settings)
		{
			EditorGUILayout.Space();
			DrawTabs();
			EditorGUILayout.Space();

			var changed = false;
			if (_page.Requested.Count > 0)
				changed |= DrawRows(owner, settings, RequestedLabel, _page.Requested);

			if (_page.Chosen.Count > 0)
				changed |= DrawRows(owner, settings, ChosenLabel, _page.Chosen);

			if (_page.Others.Count > 0)
				changed |= DrawRows(owner, settings, OthersLabel, _page.Others);

			EditorGUILayout.LabelField(_page.UnityKeeps ? "All others: kept (Unity's setting)" : "All others: stripped (Unity's setting)");
			DrawButtons();

			if (_refusedShader != null)
				EditorGUILayout.HelpBox($"{_refusedShader} has no BatchRendererGroup variants: none of its passes declares " +
				                        $"{BatchRendererGroupVariantBuild.Keyword}. BatchRendererGroup can't draw with it.", MessageType.Info);
			else if (_searched && _found.Count == 0)
				EditorGUILayout.HelpBox("No shader of the project or its packages has BatchRendererGroup variants.", MessageType.Info);

			if (_tab == WebTarget)
				EditorGUILayout.HelpBox("In our tests BatchRendererGroup drew nothing in WebGL 2 players (Unity 6000.7).", MessageType.Info);

			EditorGUILayout.Space();
			changed |= DrawToggle(owner, LogSummaryLabel, settings.LogSummary, value => settings.LogSummary = value);
			changed |= DrawToggle(owner, WriteReportLabel, settings.WriteReport, value => settings.WriteReport = value);
			return changed;
		}

		/// <summary>
		/// A click is applied on the next Layout.
		/// </summary>
		private void DrawTabs()
		{
			EditorGUILayout.LabelField(TabsLabel);
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.Space(EditorGUI.indentLevel * 15f);
				var index = Math.Max(0, Array.IndexOf(_tabs, _tab.Length == 0 ? DefaultTab : _tab));
				var newIndex = GUILayout.Toolbar(index, _tabs, EditorStyles.miniButton);
				if (newIndex != index)
				{
					_pendingTab = newIndex == 0 ? BatchRendererGroupVariantSettings.AllTargets : _tabs[newIndex];
					_refusedShader = null;
				}
			}
		}

		private bool DrawRows(Object owner, BatchRendererGroupVariantSettings settings, GUIContent label, List<BatchRendererGroupVariantRow> rows)
		{
			var changed = false;
			EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
			using (new EditorGUI.IndentLevelScope())
			{
				foreach (var row in rows)
				{
					var choice = DrawRow(row);
					if (choice == null)
						continue;

					Record(owner, "Choose BatchRendererGroup Variants");
					settings.Choose(_tab, row.ShaderName, choice.Value);
					changed = true;
				}
			}

			EditorGUILayout.Space();
			return changed;
		}

		/// <returns>The new choice, or null if nothing was clicked.</returns>
		private BatchRendererGroupVariantChoice? DrawRow(in BatchRendererGroupVariantRow row)
		{
			BatchRendererGroupVariantChoice? choice = null;
			var rect = EditorGUILayout.GetControlRect();
			var removeRect = new Rect(rect.xMax - RemoveWidth, rect.y, RemoveWidth, rect.height);
			var reasonWidth = (rect.width - RemoveWidth) * 0.45f;
			var reasonRect = new Rect(removeRect.x - reasonWidth - 4f, rect.y, reasonWidth, rect.height);
			rect.xMax = reasonRect.x;

			using (new EditorGUI.DisabledScope(row.IsMissing))
			{
				// Long names are cut off.
				_name.text = row.ShaderName;
				_name.tooltip = row.ShaderName;
				EditorGUI.BeginChangeCheck();
				var keep = EditorGUI.ToggleLeft(rect, _name, row.Keep);
				if (EditorGUI.EndChangeCheck())
					choice = keep ? BatchRendererGroupVariantChoice.Keep : BatchRendererGroupVariantChoice.Strip;

				_reason.text = row.Reason;
				_reason.tooltip = row.Reason;
				GUI.Label(reasonRect, _reason, EditorStyles.miniLabel);
			}

			if (row.IsChosenHere && GUI.Button(removeRect, RemoveLabel, EditorStyles.miniButton))
				choice = BatchRendererGroupVariantChoice.None;

			return choice;
		}

		private void DrawButtons()
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.Space(EditorGUI.indentLevel * 15f);
				if (GUILayout.Button(AddLabel, GUILayout.ExpandWidth(false)))
				{
					_refusedShader = null;
					EditorGUIUtility.ShowObjectPicker<Shader>(null, false, string.Empty, _pickerId);
				}

				if (GUILayout.Button(FindLabel, GUILayout.ExpandWidth(false)))
				{
					FindShaders();
					GUIUtility.ExitGUI();
				}
			}
		}

		private void FindShaders()
		{
			_refusedShader = null;
			try
			{
				_found = BatchRendererGroupVariantPage.FindShaders(progress
					=> EditorUtility.DisplayCancelableProgressBar(FindLabel.text, "Looking through the project's shaders", progress));
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}

			_searched = true;
			_stale = true;
		}

		/// <summary>
		/// Ticks the shader the object picker closed with.
		/// </summary>
		private bool HandlePickedShader(Object owner, BatchRendererGroupVariantSettings settings)
		{
			var current = Event.current;
			if (current.type != EventType.ExecuteCommand || current.commandName != "ObjectSelectorClosed"
			    || EditorGUIUtility.GetObjectPickerControlID() != _pickerId)
				return false;

			var shader = EditorGUIUtility.GetObjectPickerObject() as Shader;
			current.Use();
			return Add(owner, settings, shader);
		}

		/// <summary>
		/// Ticks <paramref name="shader"/> on the shown tab, unless it has no BatchRendererGroup variants.
		/// </summary>
		internal bool Add(Object owner, BatchRendererGroupVariantSettings settings, Shader shader)
		{
			if (shader == null)
				return false;

			if (BatchRendererGroupVariantPage.HasVariants(shader) == false)
			{
				_refusedShader = shader.name;
				return false;
			}

			_refusedShader = null;
			Record(owner, "Add Shader to BatchRendererGroup Variants");
			settings.Choose(_tab, shader.name, BatchRendererGroupVariantChoice.Keep);
			_stale = true;
			return true;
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

		private static void Record(Object owner, string name)
		{
			if (owner != null)
				Undo.RecordObject(owner, name);
		}
	}
}
