// Мебель и детали школы (перенос scripts/school/props.gdshader, U-22a): цвет вершин, альфа вершины = шероховатость,
// обугливание через instance uniform charring. Литерал цвета сажи (0.045, 0.025, 0.013) в Godot задан напрямую в линейном
// пространстве фрагмента (без k_srgb), в URP Linear переносится 1:1. НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/School/Props"
{
    Properties
    {
        _charring ("charring (instance)", Range(0, 1)) = 0
        _grain ("grain", Float) = 0.12
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #define K_DEPTHNORMALS_GEO
        #include "../Env/KvartalEnvLitCore.hlsl"

        UNITY_INSTANCING_BUFFER_START(KSchoolProps)
            UNITY_DEFINE_INSTANCED_PROP(float, _charring)
        UNITY_INSTANCING_BUFFER_END(KSchoolProps)

        CBUFFER_START(UnityPerMaterial)
            float _grain;
        CBUFFER_END

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wpos = KToGodot(IN.positionWS);
            float2 uvG = float2(IN.uv.x, 1.0 - IN.uv.y);
            float g = k_noise(uvG * float2(3.0, 24.0)) * 0.6 + k_noise(wpos.xz * 11.0 + wpos.y * 7.0) * 0.4;
            float3 albedo = IN.color.rgb * (1.0 - _grain + _grain * 2.0 * g);
            float charring = UNITY_ACCESS_INSTANCED_PROP(KSchoolProps, _charring);
            float ash = k_smooth(0.0, 0.9, charring * (g + 0.69));
            o.albedo = lerp(albedo, float3(0.045, 0.025, 0.013) * (g + 0.5), ash);
            o.rough = lerp(IN.color.a, 0.95, ash);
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
