// Коробки квартала (MultiMesh), перенос assets/env/city.gdshader (U-22a). Тело — в KvartalCityBody.hlsl.
// Цвет и custom экземпляра приходят из Kvartal.World.Runtime.InstancedMeshGroup (_InstColor, _InstCustom).
Shader "Kvartal/Env/City"
{
    Properties
    {
        _wet ("wet", Range(0, 1)) = 1
        _lit_windows ("lit_windows", Range(0, 1)) = 0.35
        _night ("night", Range(0, 1)) = 1
        _base_rough ("base_rough", Float) = 0.86
        _metal ("metal", Float) = 0
        _tex_on ("tex_on", Float) = 0
        [NoScaleOffset] _tex_ar ("tex_ar", 2D) = "gray" {}
        [NoScaleOffset] _tex_n ("tex_n", 2D) = "bump" {}
        _tex_mean ("tex_mean", Vector) = (0.5, 0.5, 0.5, 0)
        _tex_scale ("tex_scale", Float) = 2
        _use_color ("use_color", Float) = 1
        _normal_strength ("normal_strength", Float) = 1
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "KvartalEnvLitCore.hlsl"
        #include "KvartalCityBody.hlsl"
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
