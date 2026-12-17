// Стены школы из ячеек (MultiMesh), перенос scripts/school/wall.gdshader (U-22a).
// INSTANCE_CUSTOM (_InstCustom): x,z — нормаль наружу (в осях Godot), y — 1 если наружная стена,
// w — >= 0.5 если соседняя ячейка выбита (боковые грани показывают кирпич), frac(w) — копоть.
// Литералы цветов плинтуса/раствора/копоти заданы в линейном пространстве фрагмента (как в wall.gdshader). НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/School/Wall"
{
    Properties
    {
        _paint_col ("paint_col", Color) = (0.33, 0.52, 0.50, 1)
        _white_col ("white_col", Color) = (0.86, 0.85, 0.80, 1)
        _facade_col ("facade_col", Color) = (0.90, 0.89, 0.83, 1)
        _plinth_col ("plinth_col", Color) = (0.62, 0.62, 0.58, 1)
        _brick_col ("brick_col", Color) = (0.55, 0.29, 0.22, 1)
        _panel_h ("panel_h", Float) = 1.45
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
            float4 _paint_col, _white_col, _facade_col, _plinth_col, _brick_col;
            float _panel_h;
        CBUFFER_END

        float3 k_school_brick(float2 p)
        {
            float row = floor(p.y / 0.077);
            float x = p.x / 0.25 + (k_mod(row, 2.0) * 0.5);
            float2 f = float2(frac(x), frac(p.y / 0.077));
            float mortar = step(f.x, 0.05) + step(f.y, 0.12);
            float3 c = _brick_col.rgb * (0.8 + 0.4 * k_hash(float2(floor(x), row)));
            return lerp(c, float3(0.6, 0.58, 0.54), clamp(mortar, 0.0, 1.0));
        }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wpos = KToGodot(IN.positionWS);
            float3 wnrm = KNormalGodot(IN, front);
            float4 cd = IN.custom;
            float2 nxz = cd.xz;
            float nlen = length(nxz);
            float3 n = nlen > 1e-4 ? float3(nxz.x / nlen, 0.0, nxz.y / nlen) : float3(0.0, 0.0, 1.0);
            float facing = dot(wnrm, n);
            float along = abs(wnrm.y);
            float floor_y = wpos.y < 4.2 ? 0.6 : 4.35;
            float ly = wpos.y - floor_y;
            float2 uvw = float2(dot(wpos.xz, float2(-n.z, n.x)), wpos.y);
            float g = k_noise(uvw * 3.0) * 0.5 + k_noise(uvw * 17.0) * 0.5;
            float3 col;
            float rough = 0.9;
            if (facing > 0.5 && cd.y > 0.5)
            {
                // фасад
                col = _facade_col.rgb * (0.92 + 0.12 * g);
                if (wpos.y < 0.58) col = _plinth_col.rgb * (0.85 + 0.2 * g);
                // потёки под окнами и грязь снизу
                col *= 1.0 - 0.18 * k_smooth(1.2, 0.0, wpos.y) * k_noise(uvw * float2(6.0, 0.6));
            }
            else if (abs(facing) > 0.5)
            {
                // интерьер: панель масляной краской снизу, побелка сверху
                bool panel = ly > -0.05 && ly < _panel_h;
                col = panel ? _paint_col.rgb * (0.94 + 0.1 * g) : _white_col.rgb * (0.93 + 0.1 * g);
                rough = panel ? 0.45 : 0.95;
                if (abs(ly - _panel_h) < 0.018) col = _paint_col.rgb * 0.55;   // полоска по краю панели
                if (ly > -0.05 && ly < 0.1) col = float3(0.24, 0.17, 0.12);   // плинтус
                col *= 1.0 - 0.12 * k_smooth(0.5, 0.0, ly) * g;
            }
            else
            {
                // торцы ячеек: штукатурка у проёмов, кирпич у пробоин
                col = cd.w > 0.5 ? k_school_brick(float2(uvw.x + wpos.z * 0.37, wpos.y)) : _white_col.rgb * 0.9;
                if (along > 0.5 && cd.w < 0.5) col = _white_col.rgb * 0.92;
            }
            float soot = clamp(frac(cd.w) * 2.5 * (0.7 + g), 0.0, 1.0);
            o.albedo = lerp(col, float3(0.024, 0.016, 0.012), soot);
            o.rough = rough;
            o.normalWS = KToGodot(wnrm);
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
