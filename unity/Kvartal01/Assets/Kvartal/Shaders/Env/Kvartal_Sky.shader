// Небо квартала: ночь → рассвет → пасмурное утро, перенос assets/env/sky.gdshader (U-22a). Skybox-материал для
// RenderSettings.skybox; параметры меняет цикл суток (U-21: SkyCycleModel). Направления sun_dir, moon_dir задаются
// в осях GODOT (z зеркален относительно Unity): шейдер переводит направление взгляда в оси Godot сам.
// Два HDRI Poly Haven (CC0): рассвет (kloppenheim_01_puresky) и пасмурное утро (kloofendal_overcast_puresky);
// импортировать как HDR-текстуры (без mip-карт и сжатия не требуется). НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/Env/Sky"
{
    Properties
    {
        _dawn_s ("dawn_s (x день, y луна, z рассвет, w солнце сквозь тучи)", Vector) = (0, 1, 0, 0)
        _sun_dir ("sun_dir", Vector) = (0.8, -0.1, -0.5, 0)
        _moon_dir ("moon_dir", Vector) = (-0.4, 0.36, -0.85, 0)
        _fog_tint ("fog_tint", Color) = (0.22, 0.31, 0.37, 1)
        _brightness ("brightness", Float) = 1
        [NoScaleOffset] _hdri_dawn ("hdri_dawn", 2D) = "black" {}
        [NoScaleOffset] _hdri_day ("hdri_day", 2D) = "black" {}
        _hdri_mix ("hdri_mix", Float) = 0
        _hdri_day_w ("hdri_day_w", Float) = 0
        _hdri_energy ("hdri_energy", Float) = 1
        _hdri_yaw ("hdri_yaw", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "KvartalEnvCommon.hlsl"

            TEXTURE2D(_hdri_dawn); SAMPLER(sampler_hdri_dawn);
            TEXTURE2D(_hdri_day);  SAMPLER(sampler_hdri_day);
            CBUFFER_START(UnityPerMaterial)
                float4 _dawn_s;
                float4 _sun_dir, _moon_dir;
                float4 _fog_tint;
                float _brightness, _hdri_mix, _hdri_day_w, _hdri_energy, _hdri_yaw;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            float h1(float2 p) { return frac(sin(dot(p, float2(43.11, 77.41))) * 458.341); }
            float n2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h1(i), h1(i + float2(1, 0)), f.x), lerp(h1(i + float2(0, 1)), h1(i + 1.0), f.x), f.y);
            }
            float3 lin(float3 c) { return pow(max(c, 0.0), float3(2.2, 2.2, 2.2)); }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(KToGodot(IN.dir));   // EYEDIR в осях Godot
                float t = _Time.y;
                float day = _dawn_s.x;
                float h = max(n.y, 0.0);
                float horizon = 1.0 - k_smooth(0.0, 0.5, h);
                float3 air = lerp(lerp(float3(0.036, 0.076, 0.146), float3(0.47, 0.53, 0.60), day), lerp(float3(0.24, 0.345, 0.45), float3(0.76, 0.77, 0.77), day), horizon);
                float2 uv = n.xz / (h + 0.09) * 1.25 + float2(t * 0.006, t * 0.002);
                float a = 0.0, w = 0.54; float2 q = uv;
                for (int i = 0; i < 6; i++)
                {
                    a += n2(q) * w;
                    q = float2(1.65 * q.x - 1.25 * q.y, 1.25 * q.x + 1.65 * q.y);   // mat2(vec2(1.65, 1.25), vec2(-1.25, 1.65)) * q
                    w *= 0.51;
                }
                float cover = lerp(0.55, 1.0, k_smooth(0.38, 0.72, a)) * k_smooth(-0.02, 0.1, n.y);
                float shade = k_smooth(0.35, 0.85, a);
                float rim = k_smooth(0.55, 0.75, a) - k_smooth(0.75, 0.95, a);
                float3 cloud = lerp(lerp(float3(0.037, 0.063, 0.107), float3(0.44, 0.47, 0.51), day), lerp(float3(0.21, 0.31, 0.425), float3(0.80, 0.81, 0.82), day), shade);
                float3 col = lerp(air, cloud, cover);
                // луна
                float md = max(0.0, dot(n, normalize(_moon_dir.xyz)));
                col += float3(0.86, 0.94, 1.0) * _dawn_s.y * (k_smooth(0.9993, 0.9996, md) * (1.0 - 0.85 * cover) * 3.0 + pow(md, 60.0) * 0.25 * (1.0 - 0.5 * cover));
                // солнце за тучами
                float sd = max(0.0, dot(n, normalize(_sun_dir.xyz)));
                float3 warm = float3(1.0, 0.56, 0.32);
                float halo = pow(sd, 5.0) * 0.45 + pow(sd, 40.0) * 0.8;
                col += warm * _dawn_s.z * (halo * (1.0 - 0.55 * cover) + pow(sd, 3.0) * cover * (0.22 + 0.9 * rim + 0.25 * (1.0 - shade)));
                col += warm * _dawn_s.z * 0.22 * horizon * pow(sd * 0.5 + 0.5, 3.0);
                col += float3(1.0, 0.93, 0.84) * _dawn_s.w * (pow(sd, 12.0) * 0.32 * (1.0 - 0.6 * cover) + pow(sd, 4.0) * 0.06);
                float3 mist = _fog_tint.rgb + float3(0.18, 0.077, 0.023) * (1.0 + 2.6 * _dawn_s.z) * pow(sd * 0.5 + 0.5, 4.0) * 0.4;
                col = lerp(col, mist, 1.0 - k_smooth(-0.05, 0.12, n.y));
                float3 outc = lin(col) * _brightness;
                if (_hdri_mix > 0.001)
                {
                    float az = atan2(n.x, -n.z) + _hdri_yaw;
                    float2 huv = float2(frac(az / 6.2831853 + 0.5), acos(clamp(n.y, -1.0, 1.0)) / 3.14159265);
                    float2 tuv = float2(huv.x, 1.0 - huv.y);   // строки изображения Godot идут сверху вниз, у Unity снизу вверх
                    float3 hd = min(lerp(SAMPLE_TEXTURE2D_LOD(_hdri_dawn, sampler_hdri_dawn, tuv, 0).rgb, SAMPLE_TEXTURE2D_LOD(_hdri_day, sampler_hdri_day, tuv, 0).rgb, _hdri_day_w) * _hdri_energy, float3(6.0, 6.0, 6.0));
                    hd = lerp(hd, lin(mist), 1.0 - k_smooth(-0.02, 0.1, n.y));
                    outc = lerp(outc, hd, _hdri_mix);
                }
                return half4(outc, 1);
            }
            ENDHLSL
        }
    }
}
