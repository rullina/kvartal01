Shader "Hidden/Kvartal/DemoCompare/HivemindBlood"
{
    Properties
    {
        _MainTex ("Hivemind mask or mist", 2D) = "white" {}
        _Frame ("Mist frame", Float) = 0
        _Opacity ("Opacity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma multi_compile_local _ HIVE_MIST
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Frame;
                float _Opacity;
            CBUFFER_END
            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : COLOR;
                #if defined(HIVE_MIST)
                    float2 nextUV : TEXCOORD1;
                #endif
            };

            float2 Tile(float frame)
            {
                return float2(fmod(frame, 8.0), 7.0 - floor(frame / 8.0));
            }

            Varyings Vert(Input v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position);
                #if defined(HIVE_MIST)
                    float frame = floor(_Frame);
                    float2 uv = lerp(.002, .998, v.uv);
                    o.uv = (Tile(frame) + uv) / 8.0;
                    o.nextUV = (Tile(min(frame + 1, 63)) + uv) / 8.0;
                    o.alpha = frac(_Frame);
                #else
                    o.uv = v.uv;
                    o.alpha = v.color.a;
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(HIVE_MIST)
                    half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                    half b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.nextUV).a;
                    return half4(.19, .004, .003, lerp(a, b, i.alpha) * _Opacity);
                #else
                    half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r;
                    half3 liquid = lerp(half3(.065,.001,.001), half3(.28,.006,.003), mask);
                    liquid += half3(.16,.05,.03) * smoothstep(.88, 1.0, mask);
                    return half4(liquid, smoothstep(.038, .32, mask) * i.alpha * _Opacity);
                #endif
            }
            ENDHLSL
        }
    }
}
