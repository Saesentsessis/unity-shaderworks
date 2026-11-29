using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// The variants of one snippet as plain data, with the keywords each stage and platform declares and a log of the
	/// keyword lookups (<see cref="TestVariants"/> forwards to it).
	/// </summary>
	internal sealed class TestVariantSet
	{
		public readonly List<TestVariant> Items = new();

		/// <summary>
		/// The keywords a stage declares on a platform; every keyword of the schema when null.
		/// </summary>
		public Func<SnippetInfo, ShaderCompilerPlatform, string[]> Declared;

		/// <summary>
		/// A platform whose keyword lookup throws (an Editor failure), or null.
		/// </summary>
		public ShaderCompilerPlatform? ThrowOn;

		public readonly List<string> Lookups = new();

		public TestVariantSet Add(int id, ShaderCompilerPlatform platform, params string[] keywords)
		{
			Items.Add(new TestVariant(id, platform, keywords));
			return this;
		}

		public int[] Ids => Items.Select(item => item.Id).ToArray();
	}
}
