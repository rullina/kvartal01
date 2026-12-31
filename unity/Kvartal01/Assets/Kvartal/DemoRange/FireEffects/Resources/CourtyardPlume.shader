Shader "Kvartal/Courtyard Plume"
{
    Properties { _Flame ("Flame", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Flame;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.tint = tint;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                if (_Flame > .5)
                {
                    // Narrow the hot tongue toward its tip, with a softer amber fringe.
                    p.x = (p.x + .075*sin(6*p.y)) * (2.05 + .85*p.y);
                    float r = dot(p,p);
                    half core = 1 - smoothstep(.02,.36,r);
                    return half4(input.tint.rgb * 1.45 + core * half3(.63,.28,.035),
                        input.tint.a * (1 - smoothstep(.06,.94,r)));
                }
                float2 warp = .085*sin(8*p.yx + 2.7*p) + .04*sin(17*p);
                float density = 1 - smoothstep(.025,.73,dot(p+warp,p+warp));
                return half4(input.tint.rgb, input.tint.a * density);
            }
            ENDHLSL
        }
    }
}
