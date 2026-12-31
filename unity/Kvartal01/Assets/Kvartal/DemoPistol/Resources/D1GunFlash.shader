Shader "Kvartal/Courtyard Gun Flash"
{
    Properties { _Intensity ("Intensity", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 offset : TEXCOORD0;
            };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.offset = position.xy;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.offset;
                float r = length(p);
                float a = atan2(p.y, p.x + 1e-6);
                float jets = pow(saturate(.5 + .5*cos(5*a + .55*sin(3*a))), 3);
                float edge = .41 + jets * (.39 + .13*sin(7*a)) + .055*sin(11*a);
                half flame = 1 - smoothstep(.13, edge, r);
                half core = 1 - smoothstep(.04, .36, r);
                half halo = 1 - smoothstep(.12, .98, r);
                half3 color = half3(1.5,.48,.055) * (flame + .19*halo) + half3(1.8,1.45,.82)*core;
                return half4(color * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
