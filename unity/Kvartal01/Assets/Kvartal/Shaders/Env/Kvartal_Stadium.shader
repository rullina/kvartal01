// Беговая дорожка стадиона 80×40 (UV плоскости) с разметкой дорожек, перенос assets/env/stadium.gdshader (U-22a).
// UV меша здесь Godot-овская (разметка считается по ней), поэтому V возвращается: uvG = (u, 1 - v).
Shader "Kvartal/Env/Stadium"
{
    Properties
    {
        _wet ("wet", Range(0, 1)) = 1
        _rain ("rain", Range(0, 1)) = 1
        _tex_on ("tex_on", Float) = 1
        [NoScaleOffset] _grass_ar ("grass_ar", 2D) = "gray" {}
        [NoScaleOffset] _rubber_ar ("rubber_ar", 2D) = "gray" {}
        [NoScaleOffset] _rubber_n ("rubber_n", 2D) = "bump" {}
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "KvartalEnvLitCore.hlsl"
        TEXTURE2D(_grass_ar);  SAMPLER(sampler_grass_ar);
        TEXTURE2D(_rubber_ar); SAMPLER(sampler_rubber_ar);
        TEXTURE2D(_rubber_n);  SAMPLER(sampler_rubber_n);
        CBUFFER_START(UnityPerMaterial)
            float _wet, _rain, _tex_on;
        CBUFFER_END

        float rrect(float2 p, float2 b, float r)
        {
            float2 q = abs(p) - b + r;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
        }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wp = KToGodot(IN.positionWS);
            float2 uvG = float2(IN.uv.x, 1.0 - IN.uv.y);
            float2 p = (uvG - 0.5) * float2(80.0, 40.0);
            float3 outside = k_srgb(float3(0.36, 0.48, 0.30));
            float3 red = k_srgb(float3(0.773, 0.408, 0.314));
            float3 field = k_srgb(float3(0.27, 0.48, 0.20));
            float3 line_ = k_srgb(float3(1.0, 0.88, 0.78));
            float d = rrect(p, float2(40.0, 20.0), 9.0);
            float3 c = outside; float rough = 0.95; float grass = 1.0;
            if (d < 0.0) { c = red; rough = 0.8; grass = 0.0; }
            for (int j = 0; j < 5; j++)
            {
                float i = 0.32 + float(j) * 0.94;
                float dj = rrect(p, float2(40.0 - i, 20.0 - i), 9.0 - i);
                if (abs(dj) < 0.046) c = line_;
            }
            float df = rrect(p, float2(40.0 - 4.3, 20.0 - 4.3), 4.9);
            if (df < 0.0) { c = field; rough = 0.95; grass = 1.0; }
            if (p.y < -15.9 && p.y > -20.0 && p.x > 6.0 && p.x < 13.7 && frac((p.x - 6.0) / 1.1) < 0.09) c = line_;
            float3 tn = float3(0, 0, 1);
            if (_tex_on > 0.5)
            {
                float2 q = wp.xz, dqx = ddx(wp.xz), dqy = ddy(wp.xz);
                if (grass > 0.5) c *= k_tex(TEXTURE2D_ARGS(_grass_ar, sampler_grass_ar), q / 2.6, dqx / 2.6, dqy / 2.6).rgb / k_srgb(float3(0.38, 0.42, 0.18));
                else
                {
                    c *= clamp(dot(k_tex(TEXTURE2D_ARGS(_rubber_ar, sampler_rubber_ar), q / 2.0, dqx / 2.0, dqy / 2.0).rgb, float3(0.333, 0.333, 0.333)) / 0.022, 0.6, 1.5);
                    tn = UnpackNormal(k_tex(TEXTURE2D_ARGS(_rubber_n, sampler_rubber_n), q / 2.0, dqx / 2.0, dqy / 2.0));
                }
            }
            c *= lerp(0.86, 1.08, k_fbm(wp.xz * 0.5));
            if (grass > 0.5) c *= lerp(0.92, 1.06, step(0.5, frac(wp.x / 4.0)));
            float pm = k_fbm(wp.xz * 0.13 + 4.0);
            float puddle = k_smooth(0.64, 0.68, pm) * _wet * lerp(1.0, 0.4, grass);
            c *= lerp(1.0, 0.62, _wet);
            rough = lerp(rough, grass > 0.5 ? 0.82 : 0.6, _wet);
            c = lerp(c, c * 0.5, puddle); rough = lerp(rough, 0.1, puddle);
            float3 nm = normalize(float3(tn.xy * (1.0 - puddle) + k_ripples(wp.xz, _Time.y) * puddle * _rain, tn.z));
            float3 Ng = KNormalGodot(IN, front);
            float3 ng = normalize(Ng * nm.z + float3(1, 0, 0) * nm.x + float3(0, 0, 1) * nm.y);
            o.albedo = c;
            o.rough = rough;
            o.normalWS = KToGodot(ng);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex KVert
            #pragma fragment KFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            // Имя ключевого слова Forward+ меняется между версиями URP (_FORWARD_PLUS, в новых _CLUSTER_LIGHT_LOOP): держим оба.
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex KShadowVert
            #pragma fragment KShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex KDepthVert
            #pragma fragment KDepthFrag
            #pragma multi_compile_instancing
            #include "KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex KDepthNormalsVert
            #pragma fragment KDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
    }
}
