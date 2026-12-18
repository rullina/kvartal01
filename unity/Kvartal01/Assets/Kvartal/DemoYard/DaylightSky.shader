// Та же кубическая карта, что и у отражений двора. Сжимаем яркость облаков для вывода без тонмаппера.
Shader "Kvartal/DemoYard/DaylightSky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Daylight", Cube) = "grey" {}
        _Exposure ("Exposure", Range(0, 4)) = 0.9
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tex_HDR;
                half _Exposure;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.direction = positionOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sampleHDR = SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, input.direction);
                half3 sky = DecodeHDREnvironment(sampleHDR, _Tex_HDR) * _Exposure;
                return half4(sky / (1.0h + sky), 1.0h);
            }
            ENDHLSL
        }
    }
}
