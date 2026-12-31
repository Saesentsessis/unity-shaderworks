using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What a build for a target would keep of one schema's shader, without building: every pass's variants counted
	/// against the rules (Burst jobs: enumerated for small passes, counted from the patterns for large ones; see
	/// <see cref="PassVariantCounter"/>), over the pass's keywords (<see cref="Counts"/>) and over each stage's own
	/// (<see cref="StageCounts"/>: a keyword declared for one stage only doesn't multiply the other).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: the stages a per-platform preview reads keywords from.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class StrippingPreview
	{
		/// <summary>
		/// The stages a preview reads keywords from (a stage the pass lacks declares none), in <see cref="StageCounts"/>'
		/// order.
		/// </summary>
		private static readonly ShaderType[] Stages =
			{ ShaderType.Vertex, ShaderType.Fragment, ShaderType.Geometry, ShaderType.Hull, ShaderType.Domain };

		/// <param name="mode">The mode to preview (Automatic while Custom is selected answers "Import from Automatic").</param>
		public static StrippingPreview Create(IShaderStrippingSource source, ShaderStrippingSettings settings, StrippingMode mode,
			ShaderKeywordSchema schema, BuildTarget target)
			=> Create(source, settings, mode, schema, CreateContext(settings, target));

		/// <summary>
		/// The context <see cref="Create(IShaderStrippingSource, ShaderStrippingSettings, StrippingMode, ShaderKeywordSchema, BuildTarget)"/>
		/// uses for the whole <paramref name="target"/>; <see cref="StrippingContext.ForPlatform(ShaderCompilerPlatform)"/>
		/// narrows it to one platform.
		/// </summary>
		internal static StrippingContext CreateContext(ShaderStrippingSettings settings, BuildTarget target)
			=> new(target, StrippingContext.GetPipelineAssets(target), settings.CountInactiveSources);

		/// <summary>
		/// The preview of one context: a whole build target, or one of its shader compiler platforms (that platform's
		/// pass keywords and the source's patterns for its graphics APIs).
		/// </summary>
		internal static StrippingPreview Create(IShaderStrippingSource source, ShaderStrippingSettings settings, StrippingMode mode,
			ShaderKeywordSchema schema, StrippingContext context)
			=> Create(source, settings, mode, schema, context, CountLimits.Default);

		/// <summary>
		/// <see cref="Create(IShaderStrippingSource, ShaderStrippingSettings, StrippingMode, ShaderKeywordSchema, StrippingContext)"/>
		/// with the counter's limits (tests).
		/// </summary>
		internal static StrippingPreview Create(IShaderStrippingSource source, ShaderStrippingSettings settings, StrippingMode mode,
			ShaderKeywordSchema schema, StrippingContext context, in CountLimits limits)
		{
			var shader = Shader.Find(schema.ShaderName);
			var rules = StrippingRules.Create(source, settings, mode, schema, context, shader);

			if (shader == null)
			{
				return new StrippingPreview(schema, context, rules, default, System.Array.Empty<StageVariantCounts>(),
					$"shader '{schema.ShaderName}' wasn't found");
			}

			var counts = CountPasses(shader, schema, rules, context, limits, out var stageCounts, out var uncounted);
			return new StrippingPreview(schema, context, rules, counts, stageCounts, uncounted);
		}

		/// <summary>
		/// What Automatic (or Custom) keeps per group in <paramref name="context"/>, without counting variants ("Import from
		/// Automatic").
		/// </summary>
		internal static VariantBits KeptValuesOf(IShaderStrippingSource source, ShaderStrippingSettings settings, StrippingMode mode,
			ShaderKeywordSchema schema, StrippingContext context)
			=> StrippingRules.Create(source, settings, mode, schema, context, Shader.Find(schema.ShaderName)).KeptValues;

		/// <summary>
		/// Every pass's variants and kept ones, over the pass's keywords and per stage it has (<paramref name="stageCounts"/>,
		/// stages no pass has left out); <paramref name="uncounted"/> names the first pass (or stage) too large to count what
		/// is kept (its variants are still summed), or is null.
		/// </summary>
		private static VariantCounts CountPasses(Shader shader, ShaderKeywordSchema schema, StrippingRules rules,
			StrippingContext context, in CountLimits limits, out StageVariantCounts[] stageCounts, out string uncounted)
		{
			var counts = default(VariantCounts);
			var perStage = new VariantCounts[Stages.Length];
			var stagePresent = new bool[Stages.Length];
			uncounted = null;
			var groups = new List<int2>();
			var keep = new NativeArray<VariantBits>(rules.Keep, Allocator.TempJob);
			var shaderData = ShaderUtil.GetShaderData(shader);

			try
			{
				for (var subshader = 0; subshader < shader.subshaderCount; subshader++)
				for (var pass = 0; pass < shader.GetPassCountInSubshader(subshader); pass++)
				{
					var passId = new PassIdentifier((uint)subshader, (uint)pass);
					var where = $"subshader {subshader}, pass {pass}";
					counts += CountLayout(schema, rules, PassKeywordNames(shader, passId, context.CompilerPlatform), keep, groups,
						limits, where, ref uncounted);

					var passData = shaderData.GetSerializedSubshader(subshader).GetPass(pass);
					for (var s = 0; s < Stages.Length; s++)
					{
						if (passData.HasShaderStage(Stages[s]) == false)
							continue;

						stagePresent[s] = true;
						perStage[s] += CountLayout(schema, rules, StageKeywordNames(shader, passId, Stages[s], context.CompilerPlatform),
							keep, groups, limits, $"{where}, {Stages[s]} stage", ref uncounted);
					}
				}
			}
			finally
			{
				keep.Dispose();
			}

			var present = new List<StageVariantCounts>(Stages.Length);
			for (var s = 0; s < Stages.Length; s++)
			{
				if (stagePresent[s])
					present.Add(new StageVariantCounts(Stages[s], perStage[s]));
			}

			stageCounts = present.ToArray();
			return counts;
		}

		/// <summary>
		/// One pass's (or stage's) variants and kept ones for the keywords it declares; sets <paramref name="uncounted"/>
		/// (when still null) if it is too large to count what is kept.
		/// </summary>
		private static VariantCounts CountLayout(ShaderKeywordSchema schema, StrippingRules rules, ICollection<string> keywords,
			NativeArray<VariantBits> keep, List<int2> groups, in CountLimits limits, string where, ref string uncounted)
		{
			var layout = PassLayout.Create(schema, keywords);
			layout.ApplyExclusions(rules.Exclusions);
			layout.GetDeclaredGroups(groups);

			var declared = new NativeArray<int2>(groups.Count, Allocator.TempJob);
			var exclusions = new NativeArray<VariantBits>(layout.Exclusions, Allocator.TempJob);
			try
			{
				for (var g = 0; g < groups.Count; g++)
					declared[g] = groups[g];

				if (PassVariantCounter.Count(declared, keep, exclusions, limits, out var counts) == CountMethod.Uncounted)
					uncounted ??= $"{where} has too many variants to count what is kept ({counts.Variants})";

				return counts;
			}
			finally
			{
				declared.Dispose();
				exclusions.Dispose();
			}
		}

		/// <summary>
		/// A pass's keywords over its stages; for one platform, every stage's keywords on it.
		/// </summary>
		private static HashSet<string> PassKeywordNames(Shader shader, PassIdentifier pass, ShaderCompilerPlatform platform)
		{
			var names = new HashSet<string>(System.StringComparer.Ordinal);
			if (platform == ShaderCompilerPlatform.None)
			{
				foreach (var keyword in ShaderUtil.GetPassKeywords(shader, pass))
					names.Add(keyword.name);

				return names;
			}

			foreach (var stage in Stages)
			{
				foreach (var keyword in ShaderUtil.GetPassKeywords(shader, pass, stage, platform))
					names.Add(keyword.name);
			}

			return names;
		}

		/// <summary>
		/// The keywords one stage of a pass declares (on one platform, or on any).
		/// </summary>
		private static HashSet<string> StageKeywordNames(Shader shader, PassIdentifier pass, ShaderType stage,
			ShaderCompilerPlatform platform)
		{
			var names = new HashSet<string>(System.StringComparer.Ordinal);
			var keywords = platform == ShaderCompilerPlatform.None
				? ShaderUtil.GetPassKeywords(shader, pass, stage)
				: ShaderUtil.GetPassKeywords(shader, pass, stage, platform);
			foreach (var keyword in keywords)
				names.Add(keyword.name);

			return names;
		}

		private readonly StrippingRules _rules;

		private StrippingPreview(ShaderKeywordSchema schema, StrippingContext context, StrippingRules rules, VariantCounts counts,
			StageVariantCounts[] stageCounts, string error)
		{
			Schema = schema;
			Context = context;
			_rules = rules;
			Counts = counts;
			StageCounts = stageCounts;
			Error = error;
		}

		public ShaderKeywordSchema Schema { get; }

		/// <summary>
		/// What the preview is for: a whole build target, or one of its shader compiler platforms.
		/// </summary>
		public StrippingContext Context { get; }

		/// <summary>
		/// Variants over every pass: one per combination of the pass's keywords, whichever stage declares them (each stage
		/// compiles at most this many; graphics APIs multiply both numbers alike).
		/// </summary>
		public VariantCounts Counts { get; }

		/// <summary>
		/// Variants per stage (vertex, fragment, then geometry, hull and domain where some pass has them), over every pass
		/// that has the stage: each counts only the keywords its stage declares, so a <c>multi_compile_fragment</c> group
		/// multiplies the fragment stage's count and not the vertex stage's. What a build compiles per stage.
		/// </summary>
		public IReadOnlyList<StageVariantCounts> StageCounts { get; }

		/// <summary>
		/// Why the preview couldn't be computed, or null.
		/// </summary>
		public string Error { get; }

		/// <summary>
		/// Why a build would keep every variant, or null.
		/// </summary>
		public string KeepEverythingReason => _rules.KeepEverythingReason;

		/// <summary>
		/// Whether every variant is stripped on purpose: what uses the shader draws nothing here.
		/// </summary>
		public bool StripsEverything => _rules.StripsEverything;

		/// <summary>
		/// What produced the keep patterns.
		/// </summary>
		public IReadOnlyList<string> SourceNames => _rules.SourceNames;

		/// <summary>
		/// Per group, every value some keep pattern keeps.
		/// </summary>
		public VariantBits KeptValues => _rules.KeptValues;
	}
}
