// ShaderWorks' per-stage preview tests: one pass whose groups are each declared for one stage, the type group (3 values)
// for the fragment stage, the soft group (2) for the vertex stage: 6 combinations per pass, 2 vertex and 3 fragment
// programs. No includes, so it compiles for every graphics API without a render pipeline.
Shader "Hidden/ShaderWorksTests/StageStripping"
{
    SubShader
    {
        Pass
        {
            Name "Staged"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local_fragment _ _TEST_A _TEST_B
            #pragma multi_compile_local_vertex _ _TEST_SOFT

            float4 Vertex(float4 position : POSITION) : SV_POSITION
            {
            #if defined(_TEST_SOFT)
                position.xy *= 0.5;
            #endif
                return position;
            }

            float4 Fragment() : SV_Target
            {
                float4 color = 1;
            #if defined(_TEST_A)
                color.r = 0.25;
            #elif defined(_TEST_B)
                color.r = 0.75;
            #endif
                return color;
            }
            ENDHLSL
        }
    }
}
