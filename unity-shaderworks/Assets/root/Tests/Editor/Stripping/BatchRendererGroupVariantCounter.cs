using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Counts what is left of <see cref="BatchRendererGroupTestShaders.Kept"/> and <see cref="BatchRendererGroupTestShaders.Other"/>
	/// after all stripping.
	/// </summary>
#if UNITY_6000_5_OR_NEWER
	// Reset by the tests before their builds.
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal sealed class BatchRendererGroupVariantCounter : IPreprocessShaders
	{
		public static int Variants { get; private set; }

		public static int BatchRendererGroup { get; private set; }

		public static void Reset()
		{
			Variants = 0;
			BatchRendererGroup = 0;
		}

		public int callbackOrder => int.MaxValue;

		public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
		{
			if (shader.name != BatchRendererGroupTestShaders.Kept && shader.name != BatchRendererGroupTestShaders.Other)
				return;

			var keyword = shader.keywordSpace.FindKeyword(BatchRendererGroupVariantBuild.Keyword);
			Variants += data.Count;
			foreach (var variant in data)
			{
				if (variant.shaderKeywordSet.IsEnabled(keyword))
					BatchRendererGroup++;
			}
		}
	}
}
