// Кроны деревьев и кусты (MultiMesh), перенос assets/env/foliage.gdshader (U-22a): цвет экземпляра, комки листвы,
// ветер, мокрый блеск. BACKLIGHT Godot заменён приближением (главный свет, обратная нормаль), см. K_BACKLIGHT.
Shader "Kvartal/Env/Foliage"
{
    Properties
    {
        _wet ("wet", Range(0, 1)) = 1
        _wind ("wind", Float) = 1
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #define K_VERTEX_MOD
        #define K_BACKLIGHT
        #include "KvartalEnvLitCore.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _wet, _wind;
        CBUFFER_END

        // vertex() Godot: смещение в мировых осях, переведённое в локальные через inverse(mat3(MODEL_MATRIX)).
        void KModifyVertex(inout float3 positionOS)
        {
            float4x4 M = GetObjectToWorldMatrix();
            float3 o = KToGodot(float3(M._m03, M._m13, M._m23));
            float ph = _Time.y * 1.3 + o.x * 0.21 + o.z * 0.17;
            float amp = 0.05 * _wind * clamp(o.y * 0.1, 0.0, 1.0);
            float3 dispG = float3(sin(ph), 0.0, cos(ph * 0.8)) * amp;
            positionOS += mul((float3x3)GetWorldToObjectMatrix(), KToGodot(dispG));
        }

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wp = KToGodot(IN.positionWS);
            float3 base = k_srgb(IN.color.rgb);
            float clump = k_noise(wp.xz * 2.7 + wp.y * 1.9) * 0.6 + k_noise(wp.xy * 6.0) * 0.4;
            base *= lerp(0.62, 1.12, clump);
            base *= lerp(1.0, 0.7, _wet);
            // NORMAL_MAP: возмущение нормали шумом; базис — произвольный, построенный от нормали меша.
            float3 N = KNormalGodot(IN, front);
            float3 T = normalize(cross(abs(N.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), N));
            float3 B = cross(N, T);
            float3 nm = normalize(float3(float2(k_noise(wp.xz * 9.0), k_noise(wp.zy * 9.0)) * 0.6 + 0.2, 1.0));
            float3 ng = normalize(T * nm.x + B * nm.y + N * nm.z);
            o.albedo = base;
            o.rough = lerp(0.85, 0.65, _wet);
            o.specular = 0.35;
            o.backlight = base * 0.5;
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
