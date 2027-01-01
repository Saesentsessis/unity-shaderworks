using System.IO;
using UnityEditor;

namespace Saesentsessis.Shaders.Stripping.Tests
{
	/// <summary>
	/// Shaders with BatchRendererGroup variants, each with one pass that has <c>_TEST_A</c> on and off. Made for the tests and
	/// deleted after them: shaders in the package would show up on the settings page of every project.
	/// </summary>
	internal static class BatchRendererGroupTestShaders
	{
		/// <summary>
		/// With and without <c>DOTS_INSTANCING_ON</c>.
		/// </summary>
		public const string Kept = "Hidden/ShaderWorksTests/BatchRendererGroupKept";

		/// <summary>
		/// The same as <see cref="Kept"/>.
		/// </summary>
		public const string Other = "Hidden/ShaderWorksTests/BatchRendererGroupOther";

		/// <summary>
		/// <c>DOTS_INSTANCING_ON</c> can't be off.
		/// </summary>
		public const string Always = "Hidden/ShaderWorksTests/BatchRendererGroupAlways";

		private const string Code = @"Shader ""NAME""
{
    SubShader
    {
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile KEYWORDS
            #pragma multi_compile_local _ _TEST_A

            float4 Vertex(float4 position : POSITION) : SV_POSITION
            {
                return position;
            }

            float4 Fragment() : SV_Target
            {
                float4 color = 1;
            #if defined(DOTS_INSTANCING_ON)
                color.r = 0.25;
            #endif
            #if defined(_TEST_A)
                color.g = 0.5;
            #endif
                return color;
            }
            ENDHLSL
        }
    }
}
";

		/// <summary>
		/// Creates all three in a new folder; delete it after the tests.
		/// </summary>
		public static void Create(string directory)
		{
			Directory.CreateDirectory(directory);
			Write(directory, Kept, "_ DOTS_INSTANCING_ON");
			Write(directory, Other, "_ DOTS_INSTANCING_ON");
			Write(directory, Always, "DOTS_INSTANCING_ON");
			AssetDatabase.Refresh();
		}

		private static void Write(string directory, string name, string keywords)
			=> File.WriteAllText($"{directory}/{name.Substring(name.LastIndexOf('/') + 1)}.shader",
				Code.Replace("NAME", name).Replace("KEYWORDS", keywords));
	}
}
