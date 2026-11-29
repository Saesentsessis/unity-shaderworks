using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// One variant of a <see cref="TestVariantSet"/>: an id (to check order), its platform and its enabled keywords.
	/// </summary>
	internal readonly struct TestVariant
	{
		public readonly int Id;
		public readonly ShaderCompilerPlatform Platform;
		public readonly string[] Keywords;

		public TestVariant(int id, ShaderCompilerPlatform platform, params string[] keywords)
		{
			Id = id;
			Platform = platform;
			Keywords = keywords;
		}
	}
}
