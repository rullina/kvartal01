// Пламя пожара в школе (перенос scripts/school/fire/flame.gdshader, U-22a): цилиндрический billboard по оси Y,
// аддитивное смешивание (Blend SrcAlpha One, ZWrite Off, Cull Off). DepthNormals не нужен (аддитивная прозрачность).
// НЕ ПРОВЕРЕНО в Unity.
Shader "Kvartal/School/Flame"
{
    Properties
    {
        [NoScaleOffset] _flow ("flow", 2D) = "gray" {}
        _InstCustom ("(служебное) custom экземпляра", Vector) = (0, 0.25, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Flame"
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
            #include "../Env/KvartalEnvCommon.hlsl"

            TEXTURE2D(_flow); SAMPLER(sampler_flow);

            UNITY_INSTANCING_BUFFER_START(KFlameInst)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstCustom)
            UNITY_INSTANCING_BUFFER_END(KFlameInst)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float seed : TEXCOORD1;
                nointerpolation float age : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float4x4 M = GetObjectToWorldMatrix();
                float3 objPosWS = float3(M._m03, M._m13, M._m23);
                float3 objPosG = KToGodot(objPosWS);
                float4 cust = UNITY_ACCESS_INSTANCED_PROP(KFlameInst, _InstCustom);
                OUT.seed = dot(objPosG.xz, float2(1.91, -2.35)) + cust.w * 3.2;
                OUT.age = cust.y;
                float size = length(float3(M._m00, M._m10, M._m20));
                float3 right = normalize(float3(UNITY_MATRIX_I_V._m00, 0.0, UNITY_MATRIX_I_V._m20) + float3(1e-5, 0.0, 0.0));
                float3 up = float3(0.0, 1.0, 0.0);
                float3 fwd = cross(right, up);
                float3 posWS = objPosWS + (right * IN.positionOS.x + up * IN.positionOS.y + fwd * IN.positionOS.z) * size;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float2 uvG = float2(IN.uv.x, 1.0 - IN.uv.y);
                float y = 1.0 - uvG.y;
                float2 p = float2(uvG.x * 0.72 + IN.seed, y * 0.73 - _Time.y * 1.18 + IN.seed);
                float eddy = SAMPLE_TEXTURE2D(_flow, sampler_flow, p * 0.75).r - 0.5;
                float fine = SAMPLE_TEXTURE2D(_flow, sampler_flow, p * 1.84 + float2(eddy * 0.42, -_Time.y * 0.41)).r;
                float x = (uvG.x - 0.5) * 2.0 + eddy * (0.38 + 1.38 * y);
                float contour = abs(x) + pow(max(y, 0.0), 1.55) + (0.53 - fine) * 0.82 + eddy * 0.54;
                float core = 1.0 - k_smooth(0.06, 0.97, contour + IN.age * 0.22);
                float3 ember = float3(1.3, 0.05, 0.004);
                float3 orange = float3(1.75, 0.42, 0.02);
                float3 yellow = float3(2.1, 1.25, 0.28);
                float3 white = float3(2.3, 1.95, 1.2);
                float3 body = lerp(lerp(ember, orange, k_smooth(0.1, 0.55, core)), yellow, k_smooth(0.5, 0.82, core));
                float3 col = lerp(body, white, k_smooth(0.82, 1.0, core) * (1.0 - 0.45 * y));
                float alpha = (0.44 * core + 0.04 * (1.0 - k_smooth(0.3, 0.95, abs(x)))) *
                    k_smooth(0.0, 0.16, y) * (1.0 - k_smooth(0.68, 1.0, y)) *
                    k_smooth(0.0, 0.10, IN.age) * (1.0 - k_smooth(0.42, 1.0, IN.age)) *
                    (1.0 - k_smooth(0.4, 0.5, abs(uvG.x - 0.5)));
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
