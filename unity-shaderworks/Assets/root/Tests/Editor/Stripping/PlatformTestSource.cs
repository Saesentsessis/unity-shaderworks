using System;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// A stripping source for the tests: keeps value 1 of its only group for contexts with Vulkan, value 0 for any other
	/// context; names a user without a pattern for contexts with OpenGL ES 3 ("draws nothing there").
	/// </summary>
	internal sealed class PlatformTestSource : IShaderStrippingSource
	{
		public static readonly KeywordGroup Group = new("type", "Type", new[] { KeywordValue.Of("_A", "A"), KeywordValue.Of("_B", "B") });
		public static readonly ShaderKeywordSchema Schema = new("platformTest", "Hidden/PlatformTest", "Platform Test", new[] { Group });

		public string Id => "test.platform";

		public string DisplayName => "Platform Test";

		public IReadOnlyList<ShaderKeywordSchema> Schemas => new[] { Schema };

		public ShaderStrippingSettings Settings { get; } = new();

		public void CollectAutomaticPatterns(StrippingContext context, ShaderKeywordSchema schema, List<VariantBits> patterns,
			List<string> sourceNames)
		{
			sourceNames.Add("feature");
			if (Contains(context.GraphicsApis, GraphicsDeviceType.OpenGLES3))
				return;

			var value = Contains(context.GraphicsApis, GraphicsDeviceType.Vulkan) ? 1 : 0;
			patterns.Add(schema.WithValues(schema.AllValues, Group, 1UL << value));
		}

		private static bool Contains(IReadOnlyList<GraphicsDeviceType> apis, GraphicsDeviceType api)
		{
			foreach (var candidate in apis)
			{
				if (candidate == api)
					return true;
			}

			return false;
		}
	}
}
