Shader "Kvartal/DemoCompare/ActorView/Wound"
{
    Properties
    {
        _BaseMap ("Wound", 2D) = "black" {}
        _Born ("Born at", Float) = -100
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Cull Back ZWrite Off Offset -2, -2
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float _Born;
            float _Fade;
            struct Vertex { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD1; float2 uv : TEXCOORD0; };
            Varyings Vert(Vertex v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // The soaked stain spreads over the first few seconds; the hole is there at once.
                float spread = lerp(.14, .75, saturate((_Time.y - _Born) / 5.0));
                float r = length((i.uv - .5) * float2(2.0, 1.4));
                c.a *= (1.0 - smoothstep(spread - .06, spread, r)) * _Fade;
                half light = .55h + .45h * saturate(dot(normalize(i.normal), half3(-.48h, .8h, .36h)));
                c.rgb *= light;
                return c;
            }
            ENDHLSL
        }
    }
}
