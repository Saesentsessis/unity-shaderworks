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
	/// <see cref="PassVariantCounter"/>).
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Immutable: the stages a per-platform preview reads keywords from.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class StrippingPreview
	{
		/// <summary>
		/// The stages whose keywords a per-platform preview reads (a stage the pass lacks declares none).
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
				return new StrippingPreview(schema, context, rules, default, $"shader '{schema.ShaderName}' wasn't found");

			var counts = CountPasses(shader, schema, rules, context, limits, out var uncounted);
			return new StrippingPreview(schema, context, rules, counts, uncounted);
		}

		/// <summary>
		/// What Automatic (or Custom) keeps per group in <paramref name="context"/>, without counting variants ("Import from
		/// Automatic").
		/// </summary>
		internal static VariantBits KeptValuesOf(IShaderStrippingSource source, ShaderStrippingSettings settings, StrippingMode mode,
			ShaderKeywordSchema schema, StrippingContext context)
			=> StrippingRules.Create(source, settings, mode, schema, context, Shader.Find(schema.ShaderName)).KeptValues;

		/// <summary>
		/// Every pass's variants and kept ones; <paramref name="uncounted"/> names the first pass too large to count what
		/// is kept (its variants are still summed), or is null.
		/// </summary>
		private static VariantCounts CountPasses(Shader shader, ShaderKeywordSchema schema, StrippingRules rules,
			StrippingContext context, in CountLimits limits, out string uncounted)
		{
			var counts = default(VariantCounts);
			uncounted = null;
			var groups = new List<int2>();
			var keep = new NativeArray<VariantBits>(rules.Keep, Allocator.TempJob);

			try
			{
				for (var subshader = 0; subshader < shader.subshaderCount; subshader++)
				for (var pass = 0; pass < shader.GetPassCountInSubshader(subshader); pass++)
				{
					var passId = new PassIdentifier((uint)subshader, (uint)pass);
					var names = PassKeywordNames(shader, passId, context.CompilerPlatform);

					var layout = PassLayout.Create(schema, names);
					layout.ApplyExclusions(rules.Exclusions);
					layout.GetDeclaredGroups(groups);

					var declared = new NativeArray<int2>(groups.Count, Allocator.TempJob);
					var exclusions = new NativeArray<VariantBits>(layout.Exclusions, Allocator.TempJob);
					try
					{
						for (var g = 0; g < groups.Count; g++)
							declared[g] = groups[g];

						if (PassVariantCounter.Count(declared, keep, exclusions, limits, out var passCounts) == CountMethod.Uncounted)
							uncounted ??= $"subshader {subshader}, pass {pass} has too many variants to count what is kept ({passCounts.Variants})";

						counts += passCounts;
					}
					finally
					{
						declared.Dispose();
						exclusions.Dispose();
					}
				}
			}
			finally
			{
				keep.Dispose();
			}

			return counts;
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

		private readonly StrippingRules _rules;

		private StrippingPreview(ShaderKeywordSchema schema, StrippingContext context, StrippingRules rules, VariantCounts counts,
			string error)
		{
			Schema = schema;
			Context = context;
			_rules = rules;
			Counts = counts;
			Error = error;
		}

		public ShaderKeywordSchema Schema { get; }

		/// <summary>
		/// What the preview is for: a whole build target, or one of its shader compiler platforms.
		/// </summary>
		public StrippingContext Context { get; }

		/// <summary>
		/// Variants over every pass (one per keyword combination; stages and graphics APIs multiply both numbers alike).
		/// </summary>
		public VariantCounts Counts { get; }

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
