Shader "Kvartal/Game/CanineCoat"
{
    Properties
    {
        _InstColor ("Tint", Color) = (1,1,1,1)
        _InstCustom ("Custom", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "../../../Shaders/Env/KvartalEnvLitCore.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        // Hair direction follows the loops. Fade unresolved fibres to reduce shimmer.
        float Fibre(float2 uv)
        {
            float2 cell = floor(uv);
            float3 q = frac(cell.xyx * float3(.1031,.1030,.0973));
            q += dot(q,q.yzx+33.33);
            return frac((q.x + q.y) * q.z) - .5;
        }

        void KSurface(Varyings IN, bool front, out KSurfaceOut s)
        {
            s = KDefaultSurface();
            float2 uv = IN.uv * float2(38,225);
            uv.y += 1.5*sin(uv.x*.63 + IN.uv.y*21);
            float mask = saturate(1 - fwidth(uv.y)) * IN.color.a;
            float strand = Fibre(uv) * mask + .45 * Fibre(uv*.31) *
                saturate(1 - .31*fwidth(uv.y)) * IN.color.a;
            s.normalWS = normalize(IN.normalWS);
            s.albedo = IN.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                s.albedo = SRGBToLinear(s.albedo);
            #endif
            s.albedo *= 1 + strand*.52;
            s.rough = lerp(.42,.91,IN.color.a);
            s.specular = lerp(.36,.16,IN.color.a);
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
            // Keep both URP Forward+ keywords for version compatibility (_FORWARD_PLUS, newer _CLUSTER_LIGHT_LOOP).
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "../../../Shaders/Env/KvartalEnvLitPasses.hlsl"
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
            #include "../../../Shaders/Env/KvartalEnvLitPasses.hlsl"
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
            #include "../../../Shaders/Env/KvartalEnvLitPasses.hlsl"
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
            #include "../../../Shaders/Env/KvartalEnvLitPasses.hlsl"
            ENDHLSL
        }
    }
}
