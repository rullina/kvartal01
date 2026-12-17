// Стёкла окон (MultiMesh), перенос assets/env/glass.gdshader (U-22a): цвет экземпляра, INSTANCE_CUSTOM.x = 1 — окно
// светится ночью. В Godot стекло непрозрачное (ALPHA не задаётся), здесь так же.
Shader "Kvartal/Env/Glass"
{
    Properties
    {
        _night ("night", Range(0, 1)) = 1
        _wet ("wet", Range(0, 1)) = 1
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #define K_DEPTHNORMALS_GEO
        #include "KvartalEnvLitCore.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _night, _wet;
        CBUFFER_END

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wp = KToGodot(IN.positionWS);
            float3 base = k_srgb(IN.color.rgb) * 0.35;
            float lit = IN.custom.x * _night;
            float3 warm = lerp(float3(1.0, 0.66, 0.36), float3(0.95, 0.9, 0.75), IN.custom.y);
            float blind = 0.7 + 0.3 * step(0.5, frac(wp.y * 9.0));
            o.albedo = base;
            o.rough = 0.05 + 0.08 * k_noise(wp.xy * 3.0 + wp.z) * _wet;
            o.metallic = 0.7;
            o.emission = warm * lit * 1.8 * blind;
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
