// «Запечённый» луч света, перенос assets/env/beam.gdshader (U-22a): статичная сетка (конус или призма) с аддитивным
// мягким свечением. UV.y сетки = путь от источника (0) до конца луча (1); в Unity V перевёрнут импортёром, поэтому vt = 1 - uv.y.
// Нужна текстура глубины: в URP-ассете включить «Depth Texture» (иначе луч не стыкуется с геометрией).
// Туман не применяется (fog_disabled в Godot); DepthNormals не нужен (аддитивная прозрачная сетка, ZWrite Off). НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/Env/Beam"
{
    Properties
    {
        _tint ("tint", Color) = (0.8, 0.9, 1.0, 1.0)
        _power ("power", Float) = 1
        _alpha ("alpha", Range(0, 1)) = 0.32
        _density ("density", Range(0, 2)) = 0.45
        _edge_pow ("edge_pow", Range(0.5, 8)) = 2.6
        _edge_fade ("edge_fade", Range(0, 0.9)) = 0.22
        _fade_in ("fade_in", Float) = 0.10
        _len_pow ("len_pow", Float) = 1.6
        _soft_dist ("soft_dist", Float) = 2.4
        _near_fade ("near_fade", Vector) = (1.0, 3.6, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "KvartalEnvCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _tint;
                float _power, _alpha, _density, _edge_pow, _edge_fade, _fade_in, _len_pow, _soft_dist;
                float4 _near_fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float vt : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.vt = 1.0 - IN.uv.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float f = abs(dot(normalize(IN.normalWS), viewDir));
                float edge = k_smooth(0.0, max(_edge_fade, 0.001), f) * pow(max(f, 0.0), _edge_pow);
                float vt = IN.vt;
                float along = k_smooth(0.0, max(_fade_in, 0.001), vt) * pow(max(1.0 - vt, 0.0), _len_pow);
                float2 suv = GetNormalizedScreenSpaceUV(IN.positionCS);
                float scene_z = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float frag_z = -TransformWorldToView(IN.positionWS).z;
                float soft = clamp((scene_z - frag_z) / max(_soft_dist, 0.001), 0.0, 1.0);
                float near = k_smooth(_near_fade.x, _near_fade.y, distance(_WorldSpaceCameraPos, IN.positionWS));
                float mask = edge * along * soft * near;
                return half4(_tint.rgb * _density * _power, saturate(mask * _alpha));
            }
            ENDHLSL
        }
    }
}
