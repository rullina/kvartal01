// Земля квартала (перенос assets/env/ground.gdshader, U-22a): 0 трава, 1 асфальт, 2 грунт, 3 резина/корт, 4 плитка;
// PBR-текстуры ambientCG (альбедо + шероховатость в альфе, нормаль), цвет участка, лужи, мокрый блеск, круги от капель.
// Параметры: свойства = "_" + имя uniform Godot. instance uniform tint и kind задаёт импортёр через MaterialPropertyBlock
// (WorldTag.instanceParam*).
Shader "Kvartal/Env/Ground"
{
    Properties
    {
        _tint ("tint (instance, сырой Vector)", Vector) = (0.5, 0.5, 0.5, 1)
        _kind ("kind (instance)", Float) = 1
        _wet ("wet", Range(0, 1)) = 1
        _rain ("rain", Range(0, 1)) = 1
        _tex_on ("tex_on", Float) = 1
        [NoScaleOffset] _grass_ar ("grass_ar", 2D) = "gray" {}
        [NoScaleOffset] _grass_n ("grass_n", 2D) = "bump" {}
        [NoScaleOffset] _asphalt_ar ("asphalt_ar", 2D) = "gray" {}
        [NoScaleOffset] _asphalt_n ("asphalt_n", 2D) = "bump" {}
        [NoScaleOffset] _dirt_ar ("dirt_ar", 2D) = "gray" {}
        [NoScaleOffset] _dirt_n ("dirt_n", 2D) = "bump" {}
        [NoScaleOffset] _rubber_ar ("rubber_ar", 2D) = "gray" {}
        [NoScaleOffset] _rubber_n ("rubber_n", 2D) = "bump" {}
        [NoScaleOffset] _paving_ar ("paving_ar", 2D) = "gray" {}
        [NoScaleOffset] _paving_n ("paving_n", 2D) = "bump" {}
        _InstColor ("(служебное) цвет экземпляра", Color) = (1, 1, 1, 1)
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "KvartalEnvLitCore.hlsl"

        UNITY_INSTANCING_BUFFER_START(KGround)
            UNITY_DEFINE_INSTANCED_PROP(float4, _tint)
            UNITY_DEFINE_INSTANCED_PROP(float, _kind)
        UNITY_INSTANCING_BUFFER_END(KGround)

        TEXTURE2D(_grass_ar);   SAMPLER(sampler_grass_ar);
        TEXTURE2D(_grass_n);    SAMPLER(sampler_grass_n);
        TEXTURE2D(_asphalt_ar); SAMPLER(sampler_asphalt_ar);
        TEXTURE2D(_asphalt_n);  SAMPLER(sampler_asphalt_n);
        TEXTURE2D(_dirt_ar);    SAMPLER(sampler_dirt_ar);
        TEXTURE2D(_dirt_n);     SAMPLER(sampler_dirt_n);
        TEXTURE2D(_rubber_ar);  SAMPLER(sampler_rubber_ar);
        TEXTURE2D(_rubber_n);   SAMPLER(sampler_rubber_n);
        TEXTURE2D(_paving_ar);  SAMPLER(sampler_paving_ar);
        TEXTURE2D(_paving_n);   SAMPLER(sampler_paving_n);
        CBUFFER_START(UnityPerMaterial)
            float _wet, _rain, _tex_on;
        CBUFFER_END

        // texture(tex, uv) Godot, uv = p / sc: производные берём от p (в ветках по виду поверхности).
        #define GT(tex, uvexpr, sc) k_tex(TEXTURE2D_ARGS(tex, sampler##tex), (uvexpr), dPx / (sc), dPy / (sc))

        void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
        {
            float3 wp = KToGodot(IN.positionWS);
            float2 p = wp.xz;
            float2 dPx = ddx(p), dPy = ddy(p);
            int k = (int)(UNITY_ACCESS_INSTANCED_PROP(KGround, _kind) + 0.5);
            // instance uniform tint (source_color): Godot линеаризует его при передаче, затем шейдер ещё раз применяет k_srgb.
            // Импортёр отдаёт tint как Vector (сырые значения), поэтому линеаризация здесь.
            float3 tcol = k_srgb(SRGBToLinear(UNITY_ACCESS_INSTANCED_PROP(KGround, _tint).rgb));
            float n = k_fbm(p * 0.33);
            float macro = k_fbm(p * 0.045 + 7.0);
            float3 base = tcol;
            float rough = 0.9;
            float pud_amt = 1.0;
            float3 tn = float3(0, 0, 1);
            if (_tex_on > 0.5)
            {
                float4 ar; float4 nn;
                if (k == 0)
                {
                    float2 uv = p / 2.6;
                    ar = lerp(GT(_grass_ar, uv, 2.6), GT(_grass_ar, p / 7.3 + 0.37, 7.3), 0.35);
                    nn = GT(_grass_n, uv, 2.6);
                    base = ar.rgb * tcol / k_srgb(float3(0.498, 0.608, 0.322));
                    base *= lerp(float3(0.85, 0.92, 0.8), float3(1.12, 1.06, 0.88), macro);
                    pud_amt = 0.12;
                }
                else if (k == 1)
                {
                    float2 uv = p / 3.5;
                    ar = GT(_asphalt_ar, uv, 3.5); nn = GT(_asphalt_n, uv, 3.5);
                    base = ar.rgb * tcol / k_srgb(float3(0.373, 0.392, 0.4)) * 1.3;
                    base *= lerp(0.85, 1.1, macro);
                }
                else if (k == 2)
                {
                    float2 uv = p / 3.0;
                    ar = GT(_dirt_ar, uv, 3.0); nn = GT(_dirt_n, uv, 3.0);
                    base = ar.rgb * tcol / k_srgb(float3(0.725, 0.663, 0.569)) * 0.95;
                    base *= lerp(0.8, 1.12, macro);
                    pud_amt = 1.3;
                }
                else if (k == 3)
                {
                    float2 uv = p / 2.0;
                    ar = GT(_rubber_ar, uv, 2.0); nn = GT(_rubber_n, uv, 2.0);
                    float l = dot(ar.rgb, float3(0.333, 0.333, 0.333)) / 0.022;
                    base = tcol * clamp(l, 0.6, 1.5);
                    pud_amt = 0.6;
                }
                else
                {
                    float2 uv = p / 2.2;
                    ar = GT(_paving_ar, uv, 2.2); nn = GT(_paving_n, uv, 2.2);
                    base = ar.rgb * tcol / k_srgb(float3(0.663, 0.678, 0.675)) * 1.4;
                }
                rough = ar.a;
                tn = UnpackNormal(nn);
            }
            else
            {
                base *= lerp(0.78, 1.1, n);
            }
            float pm = k_fbm(p * 0.11 + float2(17.0, 3.0)) + 0.12 * k_noise(p * 1.3);
            float puddle = k_smooth(0.64, 0.68, pm * (0.85 + 0.15 * pud_amt)) * _wet * min(pud_amt, 1.0);
            float damp = k_smooth(0.5, 0.6, pm) * _wet;
            base *= lerp(1.0, k == 0 ? 0.8 : 0.6, _wet) * lerp(1.0, 0.75, damp);
            rough = lerp(rough, k == 0 ? 0.8 : 0.55 * rough + 0.3, _wet);
            rough = lerp(rough, 0.4, damp * 0.6);
            base = lerp(base, base * 0.45, puddle);
            rough = lerp(rough, 0.1, puddle);
            float2 rip = k_ripples(p, _Time.y) * puddle * _rain;
            float3 nm = normalize(float3(tn.xy * (1.0 - puddle) + rip, tn.z));
            // Касательный базис плоской земли в осях Godot: T = +x, B = +z (направление роста v), N = нормаль меша.
            float3 Ng = KNormalGodot(IN, front);
            float3 ng = normalize(Ng * nm.z + float3(1, 0, 0) * nm.x + float3(0, 0, 1) * nm.y);
            o.albedo = base;
            o.rough = rough;
            o.specular = lerp(0.3, 0.5, puddle);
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
