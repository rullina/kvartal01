// Flat colour used by the unattended player check to find a fighter's drawn outline,
// so that dark clothes against a dark wall still count as drawn.
Shader "Kvartal/DemoCompare/ActorView/Mask"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half4 Frag() : SV_Target { return half4(1, 0, 1, 1); }
            ENDHLSL
        }
    }
}
