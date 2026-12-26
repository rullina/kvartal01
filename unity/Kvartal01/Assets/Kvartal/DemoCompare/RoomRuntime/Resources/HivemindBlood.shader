Shader "Hidden/Kvartal/DemoCompare/HivemindBlood"
{
    Properties
    {
        _MainTex ("Hivemind mask or mist", 2D) = "white" {}
        _Frame ("Mist frame, negative for liquid", Float) = -1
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
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half alpha : COLOR; };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                o.alpha = v.color.a;
                return o;
            }
            half Mist(float2 uv, float frame)
            {
                float2 tile = float2(fmod(frame, 8.0), 7.0 - floor(frame / 8.0));
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (tile + clamp(uv, .004, .996)) / 8.0).a;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Frame >= 0)
                {
                    float frame = floor(_Frame);
                    half density = lerp(Mist(i.uv, frame), Mist(i.uv, min(frame + 1, 63)), frac(_Frame));
                    return half4(.19, .004, .003, density * _Opacity);
                }
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r;
                half3 liquid = lerp(half3(.065,.001,.001), half3(.28,.006,.003), mask);
                liquid += half3(.16,.05,.03) * smoothstep(.88, 1.0, mask);
                return half4(liquid, smoothstep(.038, .32, mask) * i.alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
