using System.Collections.Generic;
using UnityEditor;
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
		private readonly Dictionary<PassLayoutKey, Layout> _layouts = new();
		private readonly SortedDictionary<SnippetKey, VariantCounts> _snippets = new();
		private readonly Dictionary<ShaderCompilerPlatform, StrippingRules> _rules = new();
		private readonly Dictionary<ShaderCompilerPlatform, StrippingContext> _contexts = new();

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
		/// Strips <paramref name="data"/> in place: kept entries move forward in order, then the tail is cut once.
		/// </summary>
		public void Process(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data, StrippingSession session)
		{
			var count = data.Count;
			if (count == 0)
				return;

			var write = 0;
			var stripsEverything = true;

			// Snippets normally hold one platform; rules, layout and counts change with it.
			var runStart = 0;
			while (runStart < count)
			{
				var platform = data[runStart].shaderCompilerPlatform;
				var runEnd = runStart + 1;
				while (runEnd < count && data[runEnd].shaderCompilerPlatform == platform)
					runEnd++;

				var rules = GetRules(shader, platform, session);
				stripsEverything &= rules.StripsEverything;
				var runWriteStart = write;
				var unrecognized = 0;

				if (rules.KeepsEverything)
				{
					for (var i = runStart; i < runEnd; i++)
						data[write++] = data[i];
				}
				else
				{
					var layout = GetLayout(shader, snippet, platform, rules);
					for (var i = runStart; i < runEnd; i++)
					{
						var variant = data[i];
						bool keep;
						if (layout.Pass.TryDecode(new KeywordSetQuery(variant.shaderKeywordSet, layout.Slots), out var bits))
						{
							keep = VariantMatching.IsKept(bits, rules.Keep, layout.Pass.Exclusions);
						}
						else
						{
							keep = true;
							unrecognized++;
						}

						if (keep)
							data[write++] = variant;
					}
				}

				Record(snippet, platform, runEnd - runStart, write - runWriteStart, unrecognized);
				runStart = runEnd;
			}

			if (data is List<ShaderCompilerData> list)
			{
				list.RemoveRange(write, count - write);
			}
			else
			{
				for (var i = count - 1; i >= write; i--)
					data.RemoveAt(i);
			}

			// Stripping everything on purpose (nothing draws with the shader on these platforms) isn't a mistake.
			if (write == 0 && stripsEverything == false)
				session.Warn($"{Source.DisplayName}: every variant of {Schema.ShaderName}, pass '{snippet.passName}' ({snippet.shaderType}), was stripped. Check the Custom selection and the excluded combinations.");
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
			platforms.Sort((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()));
			var reasons = new List<string>();
			foreach (var platform in platforms)
			{
				var rules = _rules[platform];
				foreach (var name in rules.SourceNames)
				{
					if (entry.keptFor.Contains(name) == false)
						entry.keptFor.Add(name);
				}

				if (rules.KeepsEverything)
					reasons.Add($"{platform}: {rules.KeepEverythingReason}");

				entry.platforms.Add(new ShaderStrippingReport.PlatformEntry
				{
					platform = platform.ToString(),
					graphicsApis = string.Join(", ", _contexts[platform].GraphicsApis),
					keptFor = new List<string>(rules.SourceNames),
					keptEverythingBecause = rules.KeepEverythingReason ?? string.Empty,
					strippedEverything = rules.StripsEverything
				});
			}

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
		/// The rules of <paramref name="platform"/>, created on its first variant.
		/// </summary>
		private StrippingRules GetRules(Shader shader, ShaderCompilerPlatform platform, StrippingSession session)
		{
			if (_rules.TryGetValue(platform, out var rules))
				return rules;

			var context = _context.ForPlatform(platform);
			rules = StrippingRules.Create(Source, Settings, Settings.Mode, Schema, context, shader);
			_rules.Add(platform, rules);
			_contexts.Add(platform, context);

			if (rules.KeepsEverything)
				session.Warn($"{Source.DisplayName}: kept every variant of {Schema.ShaderName} for {platform}: {rules.KeepEverythingReason}.");

			return rules;
		}

		private Layout GetLayout(Shader shader, in ShaderSnippetData snippet, ShaderCompilerPlatform platform, StrippingRules rules)
		{
			var pass = snippet.pass;
			var key = new PassLayoutKey(pass.SubshaderIndex, pass.PassIndex, snippet.shaderType, platform);
			if (_layouts.TryGetValue(key, out var layout))
				return layout;

			// Per platform: pragmas inside #if SHADER_API_MOBILE / SHADER_API_DESKTOP can declare different keywords.
			var keywords = ShaderUtil.GetPassKeywords(shader, pass, snippet.shaderType, platform);
			var names = new HashSet<string>(System.StringComparer.Ordinal);
			foreach (var keyword in keywords)
				names.Add(keyword.name);

			var passLayout = PassLayout.Create(Schema, names);
			passLayout.ApplyExclusions(rules.Exclusions);

			var slots = new LocalKeyword[passLayout.SlotKeywords.Count];
			for (var s = 0; s < slots.Length; s++)
			{
				foreach (var keyword in keywords)
				{
					if (keyword.name == passLayout.SlotKeywords[s])
					{
						slots[s] = keyword;
						break;
					}
				}
			}

			layout = new Layout(passLayout, slots);
			_layouts.Add(key, layout);
			return layout;
		}

		private void Record(in ShaderSnippetData snippet, ShaderCompilerPlatform platform, int variants, int kept, int unrecognized)
		{
			var counts = new VariantCounts(variants, kept, unrecognized);
			Counts += counts;

			var key = new SnippetKey(snippet.passName, snippet.shaderType.ToString(), platform.ToString());
			_snippets.TryGetValue(key, out var snippetCounts);
			_snippets[key] = snippetCounts + counts;
		}

		private sealed class Layout
		{
			public readonly PassLayout Pass;
			public readonly LocalKeyword[] Slots;

			public Layout(PassLayout pass, LocalKeyword[] slots)
			{
				Pass = pass;
				Slots = slots;
			}
		}
	}
}
