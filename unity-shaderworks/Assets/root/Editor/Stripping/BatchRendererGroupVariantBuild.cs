using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One player build's BatchRendererGroup variants (<c>DOTS_INSTANCING_ON</c>): switches Unity's setting to Keep All if it
	/// would strip variants that have to be kept, removes those of every other shader, and puts the setting back.
	/// </summary>
	/// <remarks>
	/// Asset bundle builds have no callback before Unity strips, so they get what Unity's setting says.
	/// </remarks>
#if UNITY_6000_5_OR_NEWER
	// Build-time state: begun before a build, ended after it.
	[NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupVariantBuild
	{
		public const string Keyword = "DOTS_INSTANCING_ON";

		public const string PagePath = "Project Settings > ShaderWorks > BatchRendererGroup";

		private const string LogName = StrippingSession.LogPrefix + "BatchRendererGroup: ";

		/// <summary>
		/// The running build, or null: outside of player builds, in one that reuses the last build's data on purpose, and in
		/// one that only does what Unity's setting says.
		/// </summary>
		public static BatchRendererGroupVariantBuild Current { get; private set; }

		/// <summary>
		/// What decides about the variants of the running build, for <see cref="StrippingKey"/>.
		/// </summary>
		public static string CurrentKey { get; private set; } = string.Empty;

		public static bool IsEntitiesGraphicsInstalled()
		{
			foreach (var package in PackageInfo.GetAllRegisteredPackages())
			{
				// The names Unity looks for; the second is the old one.
				if (package.name == "com.unity.entities.graphics" || package.name == "com.unity.rendering.hybrid")
					return true;
			}

			return false;
		}

		/// <summary>
		/// Before a player build for <paramref name="target"/>. Never throws: on a problem the build does what Unity's setting
		/// says, with a warning.
		/// </summary>
		public static void Begin(BuildTarget target, BatchRendererGroupVariantSettings settings,
			IReadOnlyList<IBatchRendererGroupVariantSource> sources, BatchRendererGroupStrippingSwitch unitySetting)
		{
			End();
			CurrentKey = string.Empty;
			try
			{
				if (settings.ChoosePerShader)
					BeginPerShader(target, settings, sources, unitySetting);
				else
					WarnAboutUnkeptRequests(target, sources, unitySetting);
			}
			catch (Exception exception)
			{
				Debug.LogWarning($"{LogName}The build does what Unity's setting says, because something went wrong before it. " +
				                 $"{exception.GetType().Name}: {exception.Message}");
				Cancel(unitySetting);
			}
		}

		/// <summary>
		/// Ends the running build, if any: puts Unity's setting back, logs the summary and writes the report.
		/// </summary>
		public static void End()
		{
			var build = Current;
			Current = null;
			EditorApplication.delayCall -= End;
			EditorApplication.quitting -= End;
			if (build == null)
				return;

			build._unitySetting.Restore();
			build.Flush();
		}

		private static void Cancel(BatchRendererGroupStrippingSwitch unitySetting)
		{
			Current = null;
			EditorApplication.delayCall -= End;
			EditorApplication.quitting -= End;
			unitySetting.Restore();
		}

		private static void BeginPerShader(BuildTarget target, BatchRendererGroupVariantSettings settings,
			IReadOnlyList<IBatchRendererGroupVariantSource> sources, BatchRendererGroupStrippingSwitch unitySetting)
		{
			var targetName = GraphicsApiPlatforms.TargetNameOf(target);
			var requests = BatchRendererGroupVariantRequests.Collect(sources, target);
			var entitiesGraphics = IsEntitiesGraphicsInstalled();

			if (unitySetting.TryRead(out var mode, out var problem) == false)
			{
				WarnAboutProblem(problem, settings, targetName, requests);
				return;
			}

			var rules = new BatchRendererGroupVariantRules(settings, targetName, mode, entitiesGraphics, requests);
			WarnAboutRefusedRequests(rules);

			var applied = rules.DiffersFromUnity;
			if (applied)
			{
				// Failed and cancelled builds have no callback after them; a build blocks the Editor's updates.
				EditorApplication.delayCall += End;
				EditorApplication.quitting += End;
				Current = new BatchRendererGroupVariantBuild(target, settings, mode, rules, unitySetting);

				if (rules.NeedsSwitch && unitySetting.TryKeepAll(out problem) == false)
				{
					Cancel(unitySetting);
					WarnAboutProblem(problem, settings, targetName, requests);
					applied = false;
				}
			}

			CurrentKey = BatchRendererGroupVariantKey.Of(settings, mode, entitiesGraphics, applied, CollectForEveryTarget(sources));
		}

		private static Dictionary<string, SortedDictionary<string, string>> CollectForEveryTarget(
			IReadOnlyList<IBatchRendererGroupVariantSource> sources)
		{
			var requests = new Dictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
			if (sources.Count == 0)
				return requests;

			foreach (var targets in InstalledBuildTargets.Find())
			{
				foreach (var target in targets.Value)
					requests.Add(target.ToString(), BatchRendererGroupVariantRequests.Collect(sources, target, false));
			}

			return requests;
		}

		/// <summary>
		/// The setting is off, but a package needs variants that Unity will strip.
		/// </summary>
		private static void WarnAboutUnkeptRequests(BuildTarget target, IReadOnlyList<IBatchRendererGroupVariantSource> sources,
			BatchRendererGroupStrippingSwitch unitySetting)
		{
			if (sources.Count == 0)
				return;

			var requests = BatchRendererGroupVariantRequests.Collect(sources, target);
			if (requests.Count == 0 || unitySetting.TryRead(out var mode, out _) == false)
				return;

			var rules = new BatchRendererGroupVariantRules(new BatchRendererGroupVariantSettings(), string.Empty, mode,
				IsEntitiesGraphicsInstalled(), requests);
			if (rules.UnityKeeps)
				return;

			Debug.LogWarning($"{LogName}Unity strips variants that packages need: {DescribeRequests(requests)}. What is drawn with " +
			                 $"them will be missing in the player. Turn on \"Choose per Shader in Player Builds\" ({PagePath}), or set " +
			                 "\"BatchRendererGroup Variants\" to Keep All in the Graphics settings.");
		}

		private static void WarnAboutRefusedRequests(BatchRendererGroupVariantRules rules)
		{
			var refused = new SortedDictionary<string, string>(StringComparer.Ordinal);
			foreach (var name in rules.NamedShaders)
			{
				var decision = rules.Of(name);
				if (decision.Reason == BatchRendererGroupVariantReason.RequestRefused)
					refused.Add(name, decision.RequestedBy);
			}

			if (refused.Count > 0)
				Debug.LogWarning($"{LogName}\"BatchRendererGroup Variants\" in the Graphics settings is Strip All, so variants that " +
				                 $"packages need are stripped: {DescribeRequests(refused)}. What is drawn with them will be missing in " +
				                 $"the player. Tick the shaders ({PagePath}) to keep them.");
		}

		private static void WarnAboutProblem(string problem, BatchRendererGroupVariantSettings settings, string targetName,
			IReadOnlyDictionary<string, string> requests)
		{
			// What would be kept if Unity kept nothing.
			var rules = new BatchRendererGroupVariantRules(settings, targetName, BatchRendererGroupVariantMode.KeepIfEntitiesGraphics, false, requests);
			var names = new List<string>();
			foreach (var name in rules.NamedShaders)
			{
				if (rules.Of(name).Keep)
					names.Add(name);
			}

			var consequence = names.Count == 0 ? string.Empty : $" These shaders may lack their variants in the player: {string.Join(", ", names)}.";
			Debug.LogWarning($"{LogName}Couldn't switch Unity's setting for the build ({problem}), so the build does what it says.{consequence} " +
			                 "Set \"BatchRendererGroup Variants\" to Keep All in the Graphics settings to keep them.");
		}

		private static string DescribeRequests(IReadOnlyDictionary<string, string> requests)
		{
			var parts = new List<string>();
			foreach (var request in requests)
				parts.Add($"{request.Key} ({request.Value})");

			return string.Join("; ", parts);
		}

		/// <summary>
		/// The build's one line: totals, and every shader that was chosen or asked for with the reason.
		/// </summary>
		internal static string FormatSummary(BatchRendererGroupVariantReport report)
		{
			long keptVariants = 0, strippedVariants = 0;
			int keptShaders = 0, strippedShaders = 0;
			var keptNames = new List<string>();
			var strippedNames = new List<string>();
			var unitySetting = new BatchRendererGroupVariantDecision(false, BatchRendererGroupVariantReason.UnitySetting, null).Describe();

			foreach (var shader in report.shaders)
			{
				keptVariants += shader.kept;
				strippedVariants += shader.variants - shader.kept;

				// Chosen shaders count even if the build had none of their variants.
				var isKept = shader.kept > 0 || (shader.keep && shader.variants == 0);
				if (isKept)
					keptShaders++;
				else if (shader.variants > 0)
					strippedShaders++;

				if (shader.reason != unitySetting)
					(isKept ? keptNames : strippedNames).Add($"{shader.shader}: {shader.reason}");
			}

			var text = new StringBuilder(LogName).Append("kept ").Append(keptVariants).Append(" variants of ").Append(keptShaders)
				.Append(keptShaders == 1 ? " shader" : " shaders");
			AppendNames(text, keptNames);
			text.Append(", stripped ").Append(strippedVariants).Append(" of ").Append(strippedShaders)
				.Append(strippedShaders == 1 ? " other" : " others");
			AppendNames(text, strippedNames);
			return text.Append('.').ToString();
		}

		private static void AppendNames(StringBuilder text, List<string> names)
		{
			if (names.Count > 0)
				text.Append(" (").Append(string.Join("; ", names)).Append(')');
		}

		private readonly BuildTarget _target;
		private readonly BatchRendererGroupVariantSettings _settings;
		private readonly BatchRendererGroupVariantMode _mode;
		private readonly BatchRendererGroupVariantRules _rules;
		private readonly BatchRendererGroupStrippingSwitch _unitySetting;

		/// <summary>
		/// Null for shaders without the keyword.
		/// </summary>
		private readonly Dictionary<Shader, ShaderRecord> _shaders = new();

		private BatchRendererGroupVariantBuild(BuildTarget target, BatchRendererGroupVariantSettings settings,
			BatchRendererGroupVariantMode mode, BatchRendererGroupVariantRules rules, BatchRendererGroupStrippingSwitch unitySetting)
		{
			_target = target;
			_settings = settings;
			_mode = mode;
			_rules = rules;
			_unitySetting = unitySetting;
		}

		/// <summary>
		/// Removes the BatchRendererGroup variants from <paramref name="data"/> if the shader doesn't keep them.
		/// </summary>
		public void Process(Shader shader, IList<ShaderCompilerData> data)
		{
			try
			{
				if (_shaders.TryGetValue(shader, out var record) == false)
				{
					// Looked up once per shader and build.
					record = ShaderRecord.Create(shader, _rules);
					_shaders.Add(shader, record);
				}

				record?.Process(data);
			}
			catch (Exception exception)
			{
				Debug.LogWarning($"{LogName}Couldn't check {shader.name} ({exception.GetType().Name}: {exception.Message}); its variants are kept.");
				_shaders[shader] = null;
			}
		}

		private void Flush()
		{
			// Unity reused the last build's data, or the build failed before its shaders.
			if (_shaders.Count == 0)
				return;

			var report = CreateReport();
			if (_settings.LogSummary)
				Debug.Log(FormatSummary(report));

			if (_settings.WriteReport == false)
				return;

			try
			{
				Directory.CreateDirectory(StrippingSession.ReportDirectory);
				File.WriteAllText(Path.Combine(StrippingSession.ReportDirectory, BatchRendererGroupVariantReport.FileName + ".json"),
					JsonUtility.ToJson(report, true));
			}
			catch (Exception exception)
			{
				Debug.LogWarning($"{LogName}Couldn't write the report: {exception.Message}");
			}
		}

		private BatchRendererGroupVariantReport CreateReport()
		{
			var report = new BatchRendererGroupVariantReport
			{
				buildTarget = _target.ToString(),
				time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
				unitySetting = _mode.ToString(),
				switched = _rules.NeedsSwitch
			};

			var seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (var record in _shaders.Values)
			{
				if (record == null)
					continue;

				report.shaders.Add(record.CreateReportEntry());
				seen.Add(record.Name);
			}

			report.shaders.Sort((a, b) => string.CompareOrdinal(a.shader, b.shader));
			foreach (var name in _rules.NamedShaders)
			{
				if (seen.Contains(name) == false)
					report.notInBuild.Add(name);
			}

			return report;
		}

		/// <summary>
		/// One shader of the build that has the keyword.
		/// </summary>
		private sealed class ShaderRecord
		{
			/// <returns>Null if the shader has no BatchRendererGroup variants.</returns>
			public static ShaderRecord Create(Shader shader, BatchRendererGroupVariantRules rules)
			{
				var keyword = shader.keywordSpace.FindKeyword(Keyword);
				return keyword.isValid ? new ShaderRecord(shader.name, keyword, rules.Of(shader.name)) : null;
			}

			public readonly string Name;

			private readonly BatchRendererGroupVariantDecision _decision;
			private readonly Predicate<ShaderCompilerData> _isBatchRendererGroup;
			private long _variants;
			private long _kept;
			private bool _isAlwaysOn;

			private ShaderRecord(string name, LocalKeyword keyword, BatchRendererGroupVariantDecision decision)
			{
				Name = name;
				_decision = decision;
				_isBatchRendererGroup = variant => variant.shaderKeywordSet.IsEnabled(keyword);
			}

			public void Process(IList<ShaderCompilerData> data)
			{
				var count = BatchRendererGroupVariantFilter.Count(data, _isBatchRendererGroup);
				_variants += count;

				// A pass that declares the keyword without "_" has nothing else: removing that would break the shader.
				if (_decision.Keep || count == data.Count)
				{
					_kept += count;
					if (_decision.Keep == false && count > 0 && _isAlwaysOn == false)
					{
						_isAlwaysOn = true;
						Debug.LogWarning($"{LogName}{Name} has a pass with {Keyword} always on; its variants are kept.");
					}

					return;
				}

				if (count > 0)
					BatchRendererGroupVariantFilter.Remove(data, _isBatchRendererGroup);
			}

			public BatchRendererGroupVariantReport.ShaderEntry CreateReportEntry() => new()
			{
				shader = Name,
				keep = _decision.Keep,
				reason = _isAlwaysOn ? _decision.Describe() + ", but always on in a pass" : _decision.Describe(),
				variants = _variants,
				kept = _kept
			};
		}
	}
}
