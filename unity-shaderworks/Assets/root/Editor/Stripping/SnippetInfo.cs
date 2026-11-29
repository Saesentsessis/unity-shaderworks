using UnityEditor.Rendering;

namespace Saesentsessis.Shaders.Stripping
{
	/// <summary>
	/// What <see cref="ShaderState"/> needs of a <c>ShaderSnippetData</c> (whose members tests can't set): the pass's
	/// name, stage and place in the shader.
	/// </summary>
	internal readonly struct SnippetInfo
	{
		public static SnippetInfo From(in ShaderSnippetData snippet)
			=> new(snippet.passName, snippet.shaderType, snippet.pass.SubshaderIndex, snippet.pass.PassIndex);

		public readonly string PassName;
		public readonly ShaderType Stage;
		public readonly uint Subshader;
		public readonly uint Pass;

		public SnippetInfo(string passName, ShaderType stage, uint subshader, uint pass)
		{
			PassName = passName ?? string.Empty;
			Stage = stage;
			Subshader = subshader;
			Pass = pass;
		}
	}
}
