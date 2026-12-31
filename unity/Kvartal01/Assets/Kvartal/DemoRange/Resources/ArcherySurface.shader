Shader "Kvartal/ArcherySurface"
{
    Properties
    {
        [NoScaleOffset] _Birch ("Worn birch", 2D) = "gray" {}
        [NoScaleOffset] _Roughness ("Birch roughness", 2D) = "gray" {}
        [HideInInspector] _BowFinish ("Recurve", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Birch);
            SAMPLER(sampler_Birch);
            TEXTURE2D(_Roughness);
            SAMPLER(sampler_Roughness);
            CBUFFER_START(UnityPerMaterial)
                float _BowFinish;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 local : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 eye : TEXCOORD2;
                half4 paint : COLOR;
                float4 finish : TEXCOORD3;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 paint : COLOR, float4 finish : TEXCOORD0)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(p);
                o.local = p;
                o.normal = TransformObjectToWorldNormal(n);
                o.eye = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p));
                o.paint = paint;
                o.finish = finish;
                o.finish.zw *= _BowFinish;
                if (o.finish.w > 0)
                    o.paint.rgb = half3(.94, .97, 1.06) * o.finish.w;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.paint.rgb = SRGBToLinear(o.paint.rgb);
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 v = normalize(i.eye);
                Light key = GetMainLight();
                half3 ambient = max(SampleSH(n), half3(.24,.25,.28));
                half3 diffuse = ambient + key.color * saturate(dot(n,key.direction)) * .72;
                half3 h = SafeNormalize(key.direction + v);
                // Each loft has one finish. Resolve derivatives before branching at seams.
                float2 uv = i.finish.xy;
                float2 dx = ddx(uv), dy = ddy(uv);
                half4 paint = i.paint;
                if (i.finish.z > 0)
                {
                    half3 birch = SAMPLE_TEXTURE2D_GRAD(_Birch, sampler_Birch, uv, dx, dy).rgb;
                    half rough = SAMPLE_TEXTURE2D_GRAD(_Roughness, sampler_Roughness, uv, dx, dy).r;
                    paint.rgb = lerp(paint.rgb, birch, i.finish.z);
                    paint.a = lerp(paint.a, 1 - rough, i.finish.z);
                }
                if (i.finish.w > 0)
                {
                    float2 pitch = float2(3.1, 2.35);
                    float2 weave = uv * pitch;
                    float2 footprint = (abs(dx) + abs(dy)) * pitch;
                    float2 ribs = cos(weave) * (1 - smoothstep(.8, 3, footprint));
                    paint.rgb *= 1 + .17 * ribs.x + .08 * ribs.y + .12 * ribs.x * ribs.y;
                }
                half gloss = pow(saturate(dot(n,h)), lerp(8,80,paint.a)) * paint.a;
                half edge = pow(1 - saturate(dot(n,v)), 3) * (.025 + .13 * paint.a);
                // Fade fine lines before they alias.
                float3 p = i.local;
                float grain = p.x * 2 + .6 * sin(.15*p.y + .075*p.z) + .4*sin(.31*p.x);
                float phase = paint.a < .12 ? (p.x + p.y - p.z) * 3 : grain;
                half detail = (1 - saturate(fwidth(phase) * .32)) * sin(phase);
                half3 albedo = paint.rgb * (1 + detail * (paint.a < .45 ? .14 : .025));
                return half4(albedo * diffuse + gloss * key.color * .42 + edge, 1);
            }
            ENDHLSL
        }
    }
}
