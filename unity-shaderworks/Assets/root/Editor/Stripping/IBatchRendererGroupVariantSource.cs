using System.Collections.Generic;
using UnityEditor;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// How a package asks player builds to keep its shaders' BatchRendererGroup variants (<c>DOTS_INSTANCING_ON</c>). Without
	/// them a <c>BatchRendererGroup</c> draws nothing, and the player doesn't say so.
	/// </summary>
	/// <remarks>
	/// Implement it in a package's editor assembly with a public parameterless constructor; builds find every implementation
	/// (<c>TypeCache</c>). It is a request: what the user chose on Project Settings > ShaderWorks > BatchRendererGroup comes
	/// first, and so does "Strip All" in Unity's Graphics settings.
	/// </remarks>
	public interface IBatchRendererGroupVariantSource
	{
		/// <summary>
		/// Name shown in logs and on the settings page.
		/// </summary>
		string DisplayName { get; }

		/// <summary>
		/// Adds the names of the shaders this package draws with a <c>BatchRendererGroup</c> in a player for
		/// <paramref name="target"/>. Leave out what can't be used there: every kept variant makes the build larger.
		/// </summary>
		/// <remarks>
		/// Called for every installed build target, not only for the one being built.
		/// </remarks>
		void CollectShaders(BuildTarget target, List<string> shaderNames);
	}
}
