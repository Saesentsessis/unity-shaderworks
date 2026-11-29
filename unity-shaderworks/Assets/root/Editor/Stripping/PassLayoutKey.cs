using System;
using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// Which pass layout a variant decodes with: its subshader, pass, stage and shader compiler platform.
	/// </summary>
	internal readonly struct PassLayoutKey : IEquatable<PassLayoutKey>
	{
		public readonly uint Subshader;
		public readonly uint Pass;
		public readonly ShaderType Stage;
		public readonly ShaderCompilerPlatform Platform;

		public PassLayoutKey(uint subshader, uint pass, ShaderType stage, ShaderCompilerPlatform platform)
		{
			Subshader = subshader;
			Pass = pass;
			Stage = stage;
			Platform = platform;
		}

		public bool Equals(PassLayoutKey other)
			=> Subshader == other.Subshader && Pass == other.Pass && Stage == other.Stage && Platform == other.Platform;

		public override bool Equals(object obj) => obj is PassLayoutKey other && Equals(other);

		public override int GetHashCode() => HashCode.Combine(Subshader, Pass, (int)Stage, (int)Platform);
	}
}
