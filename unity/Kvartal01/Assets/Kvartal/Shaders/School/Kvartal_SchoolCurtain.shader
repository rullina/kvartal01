// Штора школы (перенос scripts/school/curtain.gdshader, U-22a): складки и покачивание от сквозняка,
// разрывы и прогары через INSTANCE_CUSTOM (_InstCustom: x фаза, y сила ветра, z tear, w burned).
// Двусторонняя (Cull Off), альфа-отсечение в ForwardLit/ShadowCaster/DepthOnly/DepthNormals. НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/School/Curtain"
{
    Properties
    {
        _tint ("tint", Color) = (0.75, 0.62, 0.42, 1)
        _pleats ("pleats", Float) = 26
        _depth ("depth", Float) = 0.05
        _sheer ("sheer", Float) = 0
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #define K_VERTEX_MOD_EX
        #define K_ALPHACLIP
        #define K_BACKLIGHT
        #define K_DEPTHNORMALS_GEO
        #include "../Env/KvartalEnvLitCore.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _tint;
            float _pleats, _depth, _sheer;
        CBUFFER_END

        float k_curtain_h21(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

        void KModifyVertexEx(inout float3 positionOS, float2 uv, float4 cust)
        {
            float2 uvG = float2(uv.x, 1.0 - uv.y);
            float ph = cust.x * 6.283;
            float tear = cust.z;
            float wind = 0.3 + cust.y + tear * 3.0;
            float hang = 1.0 - uvG.y;           // 0 — верх, 1 — низ (в осях Godot UV)
            float hang2 = hang * hang;
            float s = sin(uvG.x * _pleats + ph);
            float dz = s * _depth * (0.6 + 0.4 * hang)
                     + hang2 * wind * 0.08 * sin(_Time.y * 0.9 + ph + uvG.x * 2.0)
                     + tear * hang2 * 0.5 * sin(_Time.y * 7.0 + uvG.x * 14.0 + ph);
            float dx = hang2 * wind * 0.03 * sin(_Time.y * 0.7 + ph * 1.7)
                     + tear * hang2 * 0.12 * sin(_Time.y * 5.0 + uvG.y * 9.0 + ph);
            float dy = tear * hang2 * 0.18;
            // Ось Z в Unity зеркальна Godot (KToGodot): смещение по Z инвертируется
            positionOS.x += dx;
            positionOS.y += dy;
            positionOS.z -= dz;
        }

        float KAlphaClipValue(float2 uv)
        {
            float2 uvG = float2(uv.x, 1.0 - uv.y);
            float4 cust = UNITY_ACCESS_INSTANCED_PROP(KInst, _InstCustom);
            float tear = cust.z;
            float burned = cust.w;
            if (tear > 0.01)
            {
                float hang = 1.0 - uvG.y;
                float col = floor(uvG.x * 9.0);
                float cut = k_curtain_h21(float2(col, 3.0)) * 0.75 * tear;
                if (hang > 1.0 - cut) return -1.0;
                if (k_curtain_h21(floor(uvG * float2(16.0, 10.0)) + col) < tear * 0.22) return -1.0;
            }
            float edge = (1.0 - uvG.y) * 0.85 + 0.14 * k_curtain_h21(floor(uvG * float2(18.0, 20.0)));
            if (edge < burned) return -1.0;
            return 1.0;
        }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float2 uvG = float2(IN.uv.x, 1.0 - IN.uv.y);
            float ph = IN.custom.x * 6.283;
            float burned = IN.custom.w;
            float shade = 0.75 + 0.25 * sin(uvG.x * _pleats + ph);
            float edge = (1.0 - uvG.y) * 0.85 + 0.14 * k_curtain_h21(floor(uvG * float2(18.0, 20.0)));
            float keep = KAlphaClipValue(IN.uv);
            o.alpha = keep > 0.0 ? 1.0 : 0.0;
            o.alphaClip = 0.5;
            o.albedo = _tint.rgb * shade * (1.0 - k_smooth(edge - 0.22, edge, burned) * min(1.0, burned * 8.0));
            o.rough = 0.95;
            o.backlight = _tint.rgb * (0.35 + _sheer);
            o.normalWS = KToGodot(KNormalGodot(IN, front));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
            Cull Off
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
            Cull Off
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
            Cull Off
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
