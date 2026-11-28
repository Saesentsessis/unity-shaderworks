using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What a build for a target would keep of one schema's shader, without building: every variant of every pass
	/// (Burst job), checked against the rules.
	/// </summary>
	public sealed class StrippingPreview
	{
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
		{
			var shader = Shader.Find(schema.ShaderName);
			var rules = StrippingRules.Create(source, settings, mode, schema, context, shader);

			if (shader == null)
				return new StrippingPreview(schema, context, rules, default, $"shader '{schema.ShaderName}' wasn't found");

			var counts = default(VariantCounts);
			var groups = new List<int2>();
			var keep = new NativeArray<VariantBits>(rules.Keep, Allocator.TempJob);
			var result = new NativeReference<VariantCounts>(Allocator.TempJob);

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

						new CountVariantsJob
						{
							Groups = declared,
							KeepPatterns = keep,
							ExcludePatterns = exclusions,
							Counts = result
						}.Run();

						counts += result.Value;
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
				result.Dispose();
			}

			return new StrippingPreview(schema, context, rules, counts, null);
		}

		/// <summary>
		/// A pass's keywords over its stages; for one platform, the vertex and fragment stages' keywords on it.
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

			foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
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
