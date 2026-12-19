Shader "Kvartal/DemoYard/Contact"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Blend Zero OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 metres : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.metres = positionOS.xz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Soft occlusion under the body, tight footprints at the four Niva hubs.
                float2 p = abs(i.metres);
                float body = 1 - smoothstep(0, .97, length(max(p - float2(.48, 1.33), 0)));
                float2 tyre = (p - float2(.71, 1.10)) / float2(.29, .45);
                float contact = 1 - smoothstep(.08, 1, length(tyre));
                return half4(0, 0, 0, 1 - (1 - .63 * body) * (1 - .81 * contact));
            }
            ENDHLSL
        }
    }
}
