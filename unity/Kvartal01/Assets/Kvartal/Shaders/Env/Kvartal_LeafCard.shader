// Кроны из листовых карт (MultiMesh), перенос assets/env/leafcard.gdshader (U-22a): атлас «ветка с листьями»,
// цвет экземпляра слегка подкрашивает, ветер, мокрый блеск, альфа-отсечение (в тени, глубине и DepthNormals).
// Нормали «сферические» в Godot не меняются самим шейдером: берётся нормаль меша (K_DEPTHNORMALS_GEO).
Shader "Kvartal/Env/LeafCard"
{
    Properties
    {
        [NoScaleOffset] _leaf_tex ("leaf_tex", 2D) = "white" {}
        _wet ("wet", Range(0, 1)) = 1
        _wind ("wind", Float) = 1
        _alpha_cut ("alpha_cut", Float) = 0.45
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #define K_VERTEX_MOD
        #define K_ALPHACLIP
        #define K_BACKLIGHT
        #define K_DEPTHNORMALS_GEO
        #include "KvartalEnvLitCore.hlsl"
        TEXTURE2D(_leaf_tex); SAMPLER(sampler_leaf_tex);
        CBUFFER_START(UnityPerMaterial)
            float _wet, _wind, _alpha_cut;
        CBUFFER_END

        void KModifyVertex(inout float3 positionOS)
        {
            float4x4 M = GetObjectToWorldMatrix();
            float3 o = KToGodot(float3(M._m03, M._m13, M._m23));
            float ph = _Time.y * 1.3 + o.x * 0.21 + o.z * 0.17;
            float amp = 0.06 * _wind * clamp(o.y * 0.1, 0.0, 1.0);
            float3 dispG = float3(sin(ph + positionOS.y * 2.0), 0.0, cos(ph * 0.8)) * amp;
            positionOS += mul((float3x3)GetWorldToObjectMatrix(), KToGodot(dispG));
        }

        float KAlphaClipValue(float2 uv) { return SAMPLE_TEXTURE2D(_leaf_tex, sampler_leaf_tex, uv).a - _alpha_cut; }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float4 t = SAMPLE_TEXTURE2D(_leaf_tex, sampler_leaf_tex, IN.uv);   // UV уже в системе Unity (V перевёрнут импортёром)
            float3 tint = k_srgb(IN.color.rgb) / float3(0.14, 0.22, 0.05);
            float3 base = t.rgb * lerp(float3(1, 1, 1), clamp(tint, 0.5, 1.6), 0.55);
            base *= lerp(1.0, 0.72, _wet);
            o.albedo = base;
            o.alpha = t.a;
            o.alphaClip = _alpha_cut;
            o.rough = lerp(0.8, 0.62, _wet);
            o.specular = 0.35;
            o.backlight = base * 0.6;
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
            Cull Off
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
            Cull Off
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
            Cull Off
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
