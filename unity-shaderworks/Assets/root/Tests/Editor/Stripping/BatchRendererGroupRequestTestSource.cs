using System;
using System.Collections.Generic;
using UnityEditor;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// A package's request with whatever a test needs. Without a public constructor, so builds don't create it.
	/// </summary>
	internal sealed class BatchRendererGroupRequestTestSource : IBatchRendererGroupVariantSource
	{
		private readonly Action<BuildTarget, List<string>> _collect;

		internal BatchRendererGroupRequestTestSource(string displayName, params string[] shaderNames)
			: this(displayName, (_, names) => names.AddRange(shaderNames))
		{
		}

		internal BatchRendererGroupRequestTestSource(string displayName, Action<BuildTarget, List<string>> collect)
		{
			DisplayName = displayName;
			_collect = collect;
		}

		public string DisplayName { get; }

		public void CollectShaders(BuildTarget target, List<string> shaderNames) => _collect(target, shaderNames);
	}
}
