// ShaderWorks' stripping tests: two passes, the first with two keyword groups (3 x 2 = 6 variants per stage), the second
// with one (2 variants). No includes, so it compiles for every graphics API without a render pipeline.
Shader "Hidden/ShaderWorksTests/Stripping"
{
    SubShader
    {
        Pass
        {
            Name "Both"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local _ _TEST_A _TEST_B
            #pragma multi_compile_local _ _TEST_SOFT

            float4 Vertex(float4 position : POSITION) : SV_POSITION
            {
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
            #if defined(_TEST_SOFT)
                color *= 0.5;
            #endif
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Soft"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local _ _TEST_SOFT

            float4 Vertex(float4 position : POSITION) : SV_POSITION
            {
                return position;
            }

            float4 Fragment() : SV_Target
            {
            #if defined(_TEST_SOFT)
                return 0.5;
            #else
                return 1;
            #endif
            }
            ENDHLSL
        }
    }
}
