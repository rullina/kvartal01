Shader "Kvartal/DemoReactions/Impact"
{
    Properties
    {
        _Tint ("Pigment", Color) = (1,1,1,1)
        _Mode ("Style", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Mode;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float3 uv : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float3 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv.xy;
                if (_Mode > 1.5)
                    return half4(_Tint.rgb, _Tint.a * (1 - smoothstep(.1, .5, length(p - .5))));
                float angle = atan2(p.y, p.x + 1e-6);
                float r = length(p);
                float depth = 1 - smoothstep(.28, .58, abs(input.uv.z));
                // Irregular edge from the original #133 floor effect.
                float edge = .69 + .11*cos(5*angle) + .09*sin(9*angle)
                    + .12*pow(max(0.0,cos(13*angle)),6.0);
                if (_Mode > .5)
                {
                    float nick = length(float2(p.x, p.y * 1.9 + p.x * .8));
                    return half4(_Tint.rgb * lerp(.065, 1, smoothstep(.26,.39,nick)),
                        depth * (1 - smoothstep(.66*edge, edge, nick)));
                }
                float dot1 = 1 - smoothstep(.055,.105,length(p - float2(.76,.53)));
                float dot2 = 1 - smoothstep(.04,.065,length(p + float2(.77,.37)));
                float alpha = max(max(dot1,dot2), 1 - smoothstep(.64*edge, edge, r));
                return half4(_Tint.rgb * lerp(.31, 1, smoothstep(.05,.46,r)), alpha * depth * .95 * _Tint.a);
            }
            ENDHLSL
        }
    }
}
