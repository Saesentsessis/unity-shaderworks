using System;
using System.Collections.Generic;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One package's shader stripping settings, stored by the package (typically in a <c>ScriptableSingleton</c> under
	/// <c>ProjectSettings/</c>) and drawn with <see cref="ShaderStrippingSettingsGui"/>.
	/// </summary>
	/// <remarks>
	/// Values, groups and schemas are stored by id, never by position. Entries naming ids the package no longer has are
	/// kept as they are (a package removed for a while doesn't lose its settings) and ignored while unknown.
	/// </remarks>
	[Serializable]
	public sealed class ShaderStrippingSettings
	{
		/// <summary>
		/// Layout version of the serialized data, for future migrations.
		/// </summary>
		public const int CurrentVersion = 1;

		[SerializeField] private int version = CurrentVersion;

		[Tooltip("Automatic: keep what the build's render pipeline assets use, plus the variants of the listed shader variant collections. Custom: keep every combination of the values ticked per keyword group.")]
		[SerializeField] private StrippingMode mode = StrippingMode.Automatic;

		[Tooltip("Automatic: also count render features that are turned off on their renderer (for projects that turn them on from scripts).")]
		[SerializeField] private bool countInactiveSources;

		[Tooltip("Automatic: variants listed in these collections are always kept (for setups the build's render pipeline assets don't show, such as pipeline assets assigned from scripts).")]
		[SerializeField] private List<ShaderVariantCollection> collections = new();

		[Tooltip("Log one summary per shader at the end of each build.")]
		[SerializeField] private bool logSummary = true;

		[Tooltip("Write a JSON report of every build's stripping to Logs/ShaderStripping/.")]
		[SerializeField] private bool writeReport = true;

		[SerializeField] private List<DeniedValues> denied = new();
		[SerializeField] private List<CustomSelection> customOverrides = new();
		[SerializeField] private List<ExcludedCombination> exclusions = new();

		[NonSerialized] private CustomSelection _defaultSelection;

		public int Version => version;

		public StrippingMode Mode
		{
			get => mode;
			set => mode = value;
		}

		public bool CountInactiveSources
		{
			get => countInactiveSources;
			set => countInactiveSources = value;
		}

		public bool LogSummary
		{
			get => logSummary;
			set => logSummary = value;
		}

		public bool WriteReport
		{
			get => writeReport;
			set => writeReport = value;
		}

		/// <summary>
		/// Collections whose variants Automatic always keeps (null entries are skipped).
		/// </summary>
		public List<ShaderVariantCollection> Collections => collections ??= new List<ShaderVariantCollection>();

		/// <summary>
		/// Combinations stripped in every mode.
		/// </summary>
		public List<ExcludedCombination> Exclusions => exclusions ??= new List<ExcludedCombination>();

		/// <summary>
		/// Custom: the selection of every target and graphics API without an override.
		/// </summary>
		public CustomSelection DefaultSelection
		{
			get
			{
				// Wraps the serialized list itself; deserialization replaces the list, so the wrapper follows it.
				if (_defaultSelection == null || ReferenceEquals(_defaultSelection.Denied, Denied) == false)
					_defaultSelection = new CustomSelection(string.Empty, string.Empty, Denied);

				return _defaultSelection;
			}
		}

		/// <summary>
		/// Custom: the overrides per build target and per graphics API inside a target, in the order they were added.
		/// </summary>
		public IReadOnlyList<CustomSelection> CustomOverrides => CustomOverrideList;

		private List<DeniedValues> Denied => denied ??= new List<DeniedValues>();

		private List<CustomSelection> CustomOverrideList => customOverrides ??= new List<CustomSelection>();

		/// <summary>
		/// Custom: whether the default selection doesn't keep the value.
		/// </summary>
		public bool IsDenied(ShaderKeywordSchema schema, int groupIndex, int valueIndex)
			=> DefaultSelection.IsDenied(schema, groupIndex, valueIndex);

		/// <summary>
		/// Custom: keeps or drops a value in the default selection.
		/// </summary>
		public void SetDenied(ShaderKeywordSchema schema, int groupIndex, int valueIndex, bool isDenied)
		{
			if (isDenied)
				DefaultSelection.Deny(schema, groupIndex, valueIndex);
			else
				DefaultSelection.Keep(schema, groupIndex, valueIndex);
		}

		/// <summary>
		/// Custom: the default selection's pattern (every value of a group without saved choices).
		/// </summary>
		public VariantBits GetCustomPattern(ShaderKeywordSchema schema) => DefaultSelection.GetPattern(schema);

		/// <summary>
		/// Custom: what a build keeps in <paramref name="context"/>. Each of the context's graphics APIs uses its own
		/// override, else its target's, else the default selection; a platform shared by several APIs keeps the union of
		/// theirs. Without graphics APIs: the target's override, else the default selection; on a compiler platform, plus
		/// the target's overrides of APIs the table doesn't map (they may be that platform's), so none of their values is
		/// stripped unseen.
		/// </summary>
		public VariantBits GetCustomPattern(ShaderKeywordSchema schema, StrippingContext context)
		{
			if (context == null)
				return GetCustomPattern(schema);

			var apis = context.GraphicsApis;
			if (apis.Count == 0)
				return WithoutApis(schema, context);

			var union = default(VariantBits);
			foreach (var api in apis)
				union |= SelectionFor(context.TargetName, api.ToString()).GetPattern(schema);

			return union;
		}

		/// <summary>
		/// Custom: ticks exactly the values of <paramref name="pattern"/> in the default selection, per group.
		/// </summary>
		public void SetCustomPattern(ShaderKeywordSchema schema, in VariantBits pattern) => DefaultSelection.SetPattern(schema, pattern);

		/// <summary>
		/// Custom: the selection that applies to <paramref name="targetName"/> (and <paramref name="graphicsApi"/>, a
		/// <c>GraphicsDeviceType</c> name): the API's override, else the target's, else the default.
		/// </summary>
		public CustomSelection SelectionFor(string targetName, string graphicsApi = null)
		{
			if (string.IsNullOrEmpty(targetName))
				return DefaultSelection;

			if (string.IsNullOrEmpty(graphicsApi) == false && FindOverride(targetName, graphicsApi) is { } apiOverride)
				return apiOverride;

			return FindOverride(targetName) ?? DefaultSelection;
		}

		/// <summary>
		/// Custom: the override of exactly this target (and API), or null.
		/// </summary>
		public CustomSelection FindOverride(string targetName, string graphicsApi = null)
		{
			foreach (var selection in CustomOverrideList)
			{
				if (selection != null && selection.Is(targetName, graphicsApi))
					return selection;
			}

			return null;
		}

		/// <summary>
		/// Custom: the override of this target (and API), created as a copy of the selection it replaces if missing.
		/// </summary>
		public CustomSelection AddOverride(string targetName, string graphicsApi = null)
		{
			if (string.IsNullOrEmpty(targetName))
				throw new ArgumentException("An override needs a build target name.", nameof(targetName));

			if (FindOverride(targetName, graphicsApi) is { } existing)
				return existing;

			var replaced = SelectionFor(targetName, string.IsNullOrEmpty(graphicsApi) ? null : graphicsApi);
			var selection = new CustomSelection(targetName, graphicsApi);
			selection.CopyFrom(replaced);
			CustomOverrideList.Add(selection);
			return selection;
		}

		/// <summary>
		/// Custom: removes the override of exactly this target (and API); its target's (or the default) selection applies
		/// again. A target's API overrides stay.
		/// </summary>
		public bool RemoveOverride(string targetName, string graphicsApi = null)
		{
			var selection = FindOverride(targetName, graphicsApi);
			return selection != null && CustomOverrideList.Remove(selection);
		}

		/// <summary>
		/// Adds an empty exclusion (any value in every group) for the schema; it strips nothing until a value is chosen.
		/// </summary>
		public ExcludedCombination AddExclusion(ShaderKeywordSchema schema)
		{
			var exclusion = new ExcludedCombination(schema.Id);
			Exclusions.Add(exclusion);
			return exclusion;
		}

		/// <summary>
		/// Custom: <see cref="GetCustomPattern(ShaderKeywordSchema, StrippingContext)"/> for a context without graphics APIs.
		/// </summary>
		private VariantBits WithoutApis(ShaderKeywordSchema schema, StrippingContext context)
		{
			var pattern = SelectionFor(context.TargetName).GetPattern(schema);
			if (context.CompilerPlatform == UnityEditor.Rendering.ShaderCompilerPlatform.None)
				return pattern;

			foreach (var selection in CustomOverrideList)
			{
				if (selection != null && selection.Target == context.TargetName && selection.GraphicsApi.Length > 0
				    && GraphicsApiPlatforms.IsMapped(selection.GraphicsApi) == false)
					pattern |= selection.GetPattern(schema);
			}

			return pattern;
		}
	}
}
