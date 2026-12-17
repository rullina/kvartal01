// Полы школы (перенос scripts/school/floor.gdshader, U-22a).
// kind: 0 — плитка коридора, 1 — линолеум, 2 — спортзал (доска + разметка относительно center в осях Godot XZ),
// 3 — кафель, 4 — паркет. Литералы цветов разметки/затирки заданы в линейном пространстве фрагмента (как в Godot).
// НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/School/Floor"
{
    Properties
    {
        _kind ("kind (0 плитка, 1 линолеум, 2 спортзал, 3 кафель, 4 паркет)", Float) = 0
        _c1 ("c1", Color) = (0.55, 0.52, 0.47, 1)
        _c2 ("c2", Color) = (0.36, 0.30, 0.26, 1)
        _center ("center (Godot XZ)", Vector) = (0, 0, 0, 0)
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #define K_DEPTHNORMALS_GEO
        #include "../Env/KvartalEnvLitCore.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _kind;
            float4 _c1, _c2, _center;
        CBUFFER_END

        float k_floor_line(float d, float w)
        {
            return 1.0 - k_smooth(w * 0.5, w * 0.5 + 0.01, abs(d));
        }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wpos = KToGodot(IN.positionWS);
            float2 p = wpos.xz;
            float g = k_noise(p * 2.0) * 0.6 + k_noise(p * 9.0) * 0.4;
            int k = (int)round(_kind);
            float3 col;
            float rough = 0.6;
            if (k == 0)
            {
                float2 t = floor(p / 0.4);
                float chk = k_mod(t.x + t.y, 2.0);
                col = lerp(_c1.rgb, _c2.rgb, chk) * (0.9 + 0.15 * g);
                float2 f = frac(p / 0.4);
                if (min(f.x, f.y) < 0.03) col *= 0.7;
                rough = 0.35 + 0.2 * g;
            }
            else if (k == 1)
            {
                col = _c1.rgb * (0.85 + 0.2 * g);
                if (frac(p.x / 2.0) < 0.004) col *= 0.75;
                col *= 1.0 - 0.15 * k_noise(p * 0.7);
                rough = 0.5;
            }
            else if (k == 2)
            {
                float b = floor(p.x / 0.12);
                float plank = floor((p.y + k_hash(float2(b, 1.0)) * 3.0) / 2.4);
                col = _c1.rgb * (0.8 + 0.25 * k_hash(float2(b, plank))) * (0.9 + 0.12 * k_noise(float2(p.x * 40.0, p.y * 1.5)));
                if (frac(p.x / 0.12) < 0.04) col *= 0.75;
                float2 q = p - _center.xy;
                float m = 0.0;
                m += k_floor_line(abs(q.x) - 4.25, 0.05) * step(abs(q.y), 9.5);
                m += k_floor_line(abs(q.y) - 9.5, 0.05) * step(abs(q.x), 4.25);
                m += k_floor_line(q.y, 0.05) * step(abs(q.x), 4.25);
                m += k_floor_line(length(q) - 1.6, 0.05);
                m += k_floor_line(length(float2(q.x, abs(q.y) - 9.5)) - 3.0, 0.05) * step(abs(q.y), 9.5);
                col = lerp(col, float3(0.85, 0.2, 0.15), clamp(m, 0.0, 1.0) * 0.85);
                rough = 0.35;
            }
            else if (k == 3)
            {
                float2 f = frac(p / 0.2);
                col = _c1.rgb * (0.92 + 0.1 * g);
                if (min(f.x, f.y) < 0.05) col = float3(0.45, 0.45, 0.43);
                rough = 0.25;
            }
            else
            {
                float2 q = p / float2(0.07, 0.42);
                float row = floor(q.x);
                float pk = floor(q.y + k_mod(row, 2.0) * 0.5);
                col = lerp(_c1.rgb, _c2.rgb, k_hash(float2(row, pk))) * (0.85 + 0.2 * k_noise(float2(p.x * 3.0, p.y * 30.0)));
                if (frac(q.x) < 0.06 || frac(q.y + k_mod(row, 2.0) * 0.5) < 0.02) col *= 0.7;
                rough = 0.45;
            }
            o.albedo = col;
            o.rough = rough;
            o.normalWS = KToGodot(KNormalGodot(IN, front));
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
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "../Env/KvartalEnvLitPasses.hlsl"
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
            #include "../Env/KvartalEnvLitPasses.hlsl"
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
            #include "../Env/KvartalEnvLitPasses.hlsl"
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
            #include "../Env/KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
    }
}
