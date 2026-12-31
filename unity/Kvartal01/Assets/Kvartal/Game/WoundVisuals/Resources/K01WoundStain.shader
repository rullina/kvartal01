Shader "Kvartal/Game/WoundStain"
{
    Properties { _Stain ("Saturation and intensity", Vector) = (1,1,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+45" "RenderType"="TransparentCutout" }
        Pass
        {
            // After opaque receivers, before transparents. The same dye on every
            // patch makes overlapping blends independent of submission order.
            Cull Back ZWrite Off ZTest LEqual Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Stain;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float3 delta : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float3 delta : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.delta = delta;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float radius = (.043 + .089 * _Stain.x) * lerp(.66, 1, _Stain.y);
                float3 p = input.delta / radius;
                float2 q = p.xy;
                q.y = q.y * .92 + .085;
                float r = length(q);
                float angle = atan2(q.y, q.x + .00001);
                float fringe = .82 + .08 * sin(5 * angle) + .055 * cos(9 * angle)
                    + .035 * sin(21 * angle) + .035 * sin(58 * q.x) * cos(41 * q.y);
                float wick = 1 - smoothstep(.52 * fringe, fringe, r);
                float beads = max(1 - smoothstep(.047,.09,length(q - float2(.67,-.55))),
                                  1 - smoothstep(.025,.058,length(q + float2(.59,.66))));
                float depth = 1 - smoothstep(.22,.48,abs(p.z));
                float opacity = max(wick, beads) * depth * (.49 + .48 * _Stain.x) * _Stain.y;
                clip(opacity - .002);
                return half4(.075, .002, .004, opacity);
            }
            ENDHLSL
        }
    }
}
