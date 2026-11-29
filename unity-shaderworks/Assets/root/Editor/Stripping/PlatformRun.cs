using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// One run of a snippet's variants that share a shader compiler platform, and what was decided for it.
	/// </summary>
	internal readonly struct PlatformRun
	{
		public readonly ShaderCompilerPlatform Platform;
		public readonly int Variants;
		public readonly int Kept;
		public readonly int Unrecognized;

		public PlatformRun(ShaderCompilerPlatform platform, int variants, int kept, int unrecognized)
		{
			Platform = platform;
			Variants = variants;
			Kept = kept;
			Unrecognized = unrecognized;
		}
	}
}
