using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What a build uses, handed to <see cref="IShaderStrippingSource.CollectAutomaticPatterns"/>: once per shader and
	/// shader compiler platform during builds (<see cref="CompilerPlatform"/> and <see cref="GraphicsApis"/> set), or for
	/// the whole build target when <see cref="CompilerPlatform"/> is <c>None</c>.
	/// </summary>
	public sealed class StrippingContext
	{
		/// <summary>
		/// The render pipeline assets a build for <paramref name="target"/> uses: those of the Quality levels active for
		/// the target, and the Graphics settings' default one when a level has none (or no level is active).
		/// </summary>
		public static List<RenderPipelineAsset> GetPipelineAssets(BuildTarget target)
		{
			var assets = new List<RenderPipelineAsset>();
			var platform = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)).TargetName;

#if UNITY_6000_0_OR_NEWER
			QualitySettings.GetRenderPipelineAssetsForPlatform<RenderPipelineAsset>(platform, out var qualityAssets,
				out var allLevelsOverridden);

			foreach (var asset in qualityAssets)
			{
				if (asset != null && assets.Contains(asset) == false)
					assets.Add(asset);
			}

			var noLevels = QualitySettings.GetActiveQualityLevelsForPlatformCount(platform) == 0;
#else
			// 2022.3 has no overload that reports whether every level has an asset: walk the levels.
			var levels = QualitySettings.GetActiveQualityLevelsForPlatform(platform);
			var allLevelsOverridden = true;
			foreach (var level in levels)
			{
				var asset = QualitySettings.GetRenderPipelineAssetAt(level);
				if (asset == null)
					allLevelsOverridden = false;
				else if (assets.Contains(asset) == false)
					assets.Add(asset);
			}

			var noLevels = levels.Length == 0;
#endif
			var fallback = GraphicsSettings.defaultRenderPipeline;
			if ((noLevels || allLevelsOverridden == false) && fallback != null && assets.Contains(fallback) == false)
				assets.Add(fallback);

			// Deterministic order, so logs and reports don't change between identical builds.
			assets.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
			return assets;
		}

		/// <summary>
		/// A context for the whole build target (<see cref="CompilerPlatform"/> <c>None</c>, no graphics APIs).
		/// </summary>
		public StrippingContext(BuildTarget target, IReadOnlyList<RenderPipelineAsset> pipelineAssets, bool countInactiveSources)
			: this(target, pipelineAssets, countInactiveSources, ShaderCompilerPlatform.None, Array.Empty<GraphicsDeviceType>())
		{
		}

		private StrippingContext(BuildTarget target, IReadOnlyList<RenderPipelineAsset> pipelineAssets, bool countInactiveSources,
			ShaderCompilerPlatform compilerPlatform, IReadOnlyList<GraphicsDeviceType> graphicsApis)
		{
			Target = target;
			PipelineAssets = pipelineAssets;
			CountInactiveSources = countInactiveSources;
			CompilerPlatform = compilerPlatform;
			GraphicsApis = graphicsApis;
			TargetName = GraphicsApiPlatforms.TargetNameOf(target);
		}

		public BuildTarget Target { get; }

		/// <summary>
		/// The render pipeline assets the build uses (see <see cref="GetPipelineAssets"/>).
		/// </summary>
		public IReadOnlyList<RenderPipelineAsset> PipelineAssets { get; }

		/// <summary>
		/// Whether features turned off on their renderer still count as used.
		/// </summary>
		public bool CountInactiveSources { get; }

		/// <summary>
		/// The shader compiler platform the variants are for, or <c>None</c> for the whole build target.
		/// </summary>
		public ShaderCompilerPlatform CompilerPlatform { get; }

		/// <summary>
		/// The build's graphics APIs that compile for <see cref="CompilerPlatform"/> (Direct3D 11 and 12 share one platform
		/// before Unity 6000.7). Empty for the whole build target, and for a platform the build's APIs don't map to: treat
		/// empty as "any API".
		/// </summary>
		public IReadOnlyList<GraphicsDeviceType> GraphicsApis { get; }

		/// <summary>
		/// <see cref="Target"/>'s name for per-target settings (<see cref="GraphicsApiPlatforms.TargetNameOf"/>).
		/// </summary>
		public string TargetName { get; }

		/// <summary>
		/// This build's context for <paramref name="platform"/>, with the build's graphics APIs that compile for it.
		/// </summary>
		public StrippingContext ForPlatform(ShaderCompilerPlatform platform)
			=> ForPlatform(platform, GraphicsApiPlatforms.GraphicsApisOf(Target, platform));

		/// <summary>
		/// This build's context for <paramref name="platform"/> with the given graphics APIs (tests, previews).
		/// </summary>
		public StrippingContext ForPlatform(ShaderCompilerPlatform platform, IReadOnlyList<GraphicsDeviceType> graphicsApis)
			=> new(Target, PipelineAssets, CountInactiveSources, platform, graphicsApis ?? Array.Empty<GraphicsDeviceType>());
	}
}
