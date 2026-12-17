// Экранный эффект урона (перенос scripts/core/damage.gdshader, U-22a): обесцвечивание при критическом здоровье
// и красная виньетка по краям. Использует Opaque Texture URP (SampleSceneColor; в URP-ассете включить «Opaque Texture»).
// НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/Core/DamageOverlay"
{
    Properties
    {
        _hit ("hit", Float) = 0
        _critical ("critical", Float) = 0
        _pulse ("pulse", Float) = 0
        _tint_dark ("tint_dark", Vector) = (0.37, 0.018, 0.024, 0)
        _tint_bright ("tint_bright", Vector) = (0.84, 0.063, 0.053, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" }
        Pass
        {
            Name "DamageOverlay"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "../Env/KvartalEnvCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _hit, _critical, _pulse;
                float4 _tint_dark, _tint_bright;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(IN.positionCS);
                float3 scene = SampleSceneColor(suv);
                float gray = dot(scene, float3(0.2126, 0.7152, 0.0722));
                scene = lerp(scene, float3(gray, gray, gray), _critical * 0.42);
                float2 q = abs(IN.uv * 2.0 - 1.0);
                float border = max(q.x, q.y);
                float edge = k_smooth(0.66, 1.0, border);
                float corner = k_smooth(0.86, 1.4, length(q));
                float strength = _hit * 0.74 + _critical * (0.28 + 0.24 * _pulse);
                float3 tint = lerp(_tint_dark.rgb, _tint_bright.rgb, _hit);
                float alpha = clamp(strength * (edge + corner * 0.55), 0.0, 0.85);
                return half4(lerp(scene, tint, alpha), 1.0);
            }
            ENDHLSL
        }
    }
}
