using System.Collections.Generic;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One schema's shader during a build: its rules per shader compiler platform (created with the platform's first
	/// variant), the layout of each pass, stage and platform, and what was kept.
	/// </summary>
	internal sealed class ShaderState
	{
		private readonly StrippingContext _context;
		private readonly Dictionary<PassLayoutKey, PassLayout> _layouts = new();
		private readonly Dictionary<PassLayout, LocalKeyword[]> _slots = new();
		private readonly SortedDictionary<SnippetKey, VariantCounts> _snippets = new();
		private readonly Dictionary<ShaderCompilerPlatform, StrippingRules> _rules = new();
		private readonly Dictionary<ShaderCompilerPlatform, StrippingContext> _contexts = new();
		private readonly Dictionary<ShaderType, string> _stageNames = new();

		/// <summary>
		/// Scratch for one snippet: every variant's decision, then its runs. Reused, so snippets allocate nothing here.
		/// </summary>
		private readonly List<bool> _keep = new();

		private readonly List<PlatformRun> _runs = new();

		public ShaderState(IShaderStrippingSource source, ShaderStrippingSettings settings, ShaderKeywordSchema schema,
			StrippingContext context)
		{
			Source = source;
			Settings = settings;
			Schema = schema;
			_context = context;
		}

		public IShaderStrippingSource Source { get; }

		public ShaderStrippingSettings Settings { get; }

		public ShaderKeywordSchema Schema { get; }

		/// <summary>
		/// Totals over every snippet so far.
		/// </summary>
		public VariantCounts Counts { get; private set; }

		/// <summary>
		/// Strips a build's variants of <paramref name="snippet"/> in place.
		/// </summary>
		public void Process(Shader shader, in ShaderSnippetData snippet, IList<ShaderCompilerData> data, IStrippingLog log)
		{
			var variants = new CompilerDataVariants(shader, data, _slots);
			Process(ref variants, SnippetInfo.From(snippet), shader, log);
		}

		/// <summary>
		/// Strips <paramref name="variants"/> in place: decides every variant first, so anything that throws (a keyword
		/// lookup, a source) leaves the list untouched; then moves the kept ones forward in order and cuts the tail once.
		/// </summary>
		/// <param name="shader">The schema's shader, for the rules' keyword check and shader variant collections; null
		/// skips both (tests).</param>
		internal void Process<TVariants>(ref TVariants variants, in SnippetInfo snippet, Shader shader, IStrippingLog log)
			where TVariants : struct, IVariantList
		{
			var count = variants.Count;
			if (count == 0)
				return;

			Decide(ref variants, snippet, shader, log);
			Compact(ref variants, count);
			Report(snippet, log);
		}

		public ShaderStrippingReport.ShaderEntry CreateReportEntry()
		{
			var entry = new ShaderStrippingReport.ShaderEntry
			{
				shader = Schema.ShaderName,
				mode = Settings.Mode.ToString(),
				variants = Counts.Variants,
				kept = Counts.Kept,
				unrecognized = Counts.Unrecognized
			};

			var platforms = new List<ShaderCompilerPlatform>(_rules.Keys);
			platforms.Sort((a, b) => string.CompareOrdinal(GraphicsApiPlatforms.NameOf(a), GraphicsApiPlatforms.NameOf(b)));
			var reasons = new List<string>();
			foreach (var platform in platforms)
				AddPlatformEntry(entry, platform, reasons);

			entry.keptEverythingBecause = string.Join("; ", reasons);

			foreach (var pair in _snippets)
			{
				entry.snippets.Add(new ShaderStrippingReport.SnippetEntry
				{
					pass = pair.Key.Pass,
					stage = pair.Key.Stage,
					platform = pair.Key.Platform,
					variants = pair.Value.Variants,
					kept = pair.Value.Kept,
					unrecognized = pair.Value.Unrecognized
				});
			}

			return entry;
		}

		/// <summary>
		/// Fills <see cref="_keep"/> and <see cref="_runs"/>: one run per stretch of variants that share a platform
		/// (snippets normally hold one platform), each decided with that platform's rules and layout.
		/// </summary>
		private void Decide<TVariants>(ref TVariants variants, in SnippetInfo snippet, Shader shader, IStrippingLog log)
			where TVariants : struct, IVariantList
		{
			_keep.Clear();
			_runs.Clear();

			var count = variants.Count;
			var start = 0;
			while (start < count)
			{
				var platform = variants.PlatformOf(start);
				var end = start + 1;
				while (end < count && variants.PlatformOf(end) == platform)
					end++;

				var rules = GetRules(shader, platform, log);
				_runs.Add(DecideRun(ref variants, snippet, rules, platform, start, end));
				start = end;
			}
		}

		private PlatformRun DecideRun<TVariants>(ref TVariants variants, in SnippetInfo snippet, StrippingRules rules,
			ShaderCompilerPlatform platform, int start, int end) where TVariants : struct, IVariantList
		{
			if (rules.KeepsEverything)
			{
				for (var i = start; i < end; i++)
					_keep.Add(true);

				return new PlatformRun(platform, end - start, end - start, 0);
			}

			var layout = GetLayout(ref variants, snippet, platform, rules);
			var kept = 0;
			var unrecognized = 0;
			for (var i = start; i < end; i++)
			{
				bool keep;
				if (variants.TryDecode(i, layout, out var bits))
				{
					keep = VariantMatching.IsKept(bits, rules.Keep, layout.Exclusions);
				}
				else
				{
					// Fail open: a variant the schema can't describe is kept.
					keep = true;
					unrecognized++;
				}

				_keep.Add(keep);
				if (keep)
					kept++;
			}

			return new PlatformRun(platform, end - start, kept, unrecognized);
		}

		private void Compact<TVariants>(ref TVariants variants, int count) where TVariants : struct, IVariantList
		{
			var write = 0;
			for (var i = 0; i < count; i++)
			{
				if (_keep[i] == false)
					continue;

				if (write != i)
					variants.Move(i, write);

				write++;
			}

			if (write < count)
				variants.Truncate(write);
		}

		/// <summary>
		/// Records each run's counts and warns about a run whose variants were all stripped by mistake (not because nothing
		/// draws with the shader on that platform).
		/// </summary>
		private void Report(in SnippetInfo snippet, IStrippingLog log)
		{
			foreach (var run in _runs)
			{
				Record(snippet, run);

				if (run.Kept == 0 && _rules[run.Platform].StripsEverything == false)
				{
					log.Warn($"{Source.DisplayName}: every variant of {Schema.ShaderName}, pass '{snippet.PassName}' ({snippet.Stage}) " +
					         $"on {GraphicsApiPlatforms.NameOf(run.Platform)}, was stripped. Check the Custom selection and the excluded combinations.");
				}
			}
		}

		/// <summary>
		/// The rules of <paramref name="platform"/>, created on its first variant.
		/// </summary>
		private StrippingRules GetRules(Shader shader, ShaderCompilerPlatform platform, IStrippingLog log)
		{
			if (_rules.TryGetValue(platform, out var rules))
				return rules;

			var context = _context.ForPlatform(platform);
			rules = StrippingRules.Create(Source, Settings, Settings.Mode, Schema, context, shader);
			_rules.Add(platform, rules);
			_contexts.Add(platform, context);

			if (rules.KeepsEverything)
			{
				log.Warn($"{Source.DisplayName}: kept every variant of {Schema.ShaderName} for {GraphicsApiPlatforms.NameOf(platform)}: " +
				         $"{rules.KeepEverythingReason}.");
			}

			return rules;
		}

		private PassLayout GetLayout<TVariants>(ref TVariants variants, in SnippetInfo snippet, ShaderCompilerPlatform platform,
			StrippingRules rules) where TVariants : struct, IVariantList
		{
			var key = new PassLayoutKey(snippet.Subshader, snippet.Pass, snippet.Stage, platform);
			if (_layouts.TryGetValue(key, out var layout))
				return layout;

			layout = PassLayout.Create(Schema, variants.PassKeywords(snippet, platform));
			layout.ApplyExclusions(rules.Exclusions);
			_layouts.Add(key, layout);
			return layout;
		}

		private void AddPlatformEntry(ShaderStrippingReport.ShaderEntry entry, ShaderCompilerPlatform platform, List<string> reasons)
		{
			var rules = _rules[platform];
			var name = GraphicsApiPlatforms.NameOf(platform);
			foreach (var source in rules.SourceNames)
			{
				if (entry.keptFor.Contains(source) == false)
					entry.keptFor.Add(source);
			}

			if (rules.KeepsEverything)
				reasons.Add($"{name}: {rules.KeepEverythingReason}");

			entry.platforms.Add(new ShaderStrippingReport.PlatformEntry
			{
				platform = name,
				graphicsApis = string.Join(", ", _contexts[platform].GraphicsApis),
				keptFor = new List<string>(rules.SourceNames),
				keptEverythingBecause = rules.KeepEverythingReason ?? string.Empty,
				strippedEverything = rules.StripsEverything
			});
		}

		private void Record(in SnippetInfo snippet, in PlatformRun run)
		{
			var counts = new VariantCounts(run.Variants, run.Kept, run.Unrecognized);
			Counts += counts;

			if (_stageNames.TryGetValue(snippet.Stage, out var stage) == false)
				_stageNames.Add(snippet.Stage, stage = snippet.Stage.ToString());

			var key = new SnippetKey(snippet.PassName, stage, GraphicsApiPlatforms.NameOf(run.Platform));
			_snippets.TryGetValue(key, out var snippetCounts);
			_snippets[key] = snippetCounts + counts;
		}
	}
}
