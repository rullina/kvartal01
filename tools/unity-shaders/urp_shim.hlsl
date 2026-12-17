// Заглушка URP для проверки синтаксиса и типов шейдеров квартала компилятором glslang без Unity (check_hlsl.py).
// Повторяет только то, что используют наши файлы; настоящие определения лежат в пакете URP. Это не рабочий код.
#define half float
#define half2 float2
#define half3 float3
#define half4 float4
#define TEXTURE2D(n) Texture2D n
#define SAMPLER(n) SamplerState n
#define TEXTURE2D_PARAM(t, s) Texture2D t, SamplerState s
#define TEXTURE2D_ARGS(t, s) t, s
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_GRAD(t, s, uv, gx, gy) t.SampleGrad(s, uv, gx, gy)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END }
#define UNITY_INSTANCING_BUFFER_START(n) cbuffer n {
#define UNITY_INSTANCING_BUFFER_END(n) }
#define UNITY_DEFINE_INSTANCED_PROP(t, n) t n;
#define UNITY_ACCESS_INSTANCED_PROP(b, n) n
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_SETUP_INSTANCE_ID(x)
#define UNITY_TRANSFER_INSTANCE_ID(a, b)
#define FRONT_FACE_TYPE bool
#define FRONT_FACE_SEMANTIC SV_IsFrontFace
#define IS_FRONT_VFACE(f, a, b) ((f) ? (a) : (b))

cbuffer Globals { float4 _Time; float3 _WorldSpaceCameraPos; float4 _ZBufferParams; float3 _LightDirection; float3 _LightPosition; float4x4 gObjToWorld; float4x4 gWorldToObj; float4x4 UNITY_MATRIX_I_V; }
struct VertexPositionInputs { float3 positionWS; float4 positionCS; };
VertexPositionInputs GetVertexPositionInputs(float3 p) { VertexPositionInputs v; v.positionWS = mul(gObjToWorld, float4(p, 1)).xyz; v.positionCS = float4(v.positionWS, 1); return v; }
float4x4 GetObjectToWorldMatrix() { return gObjToWorld; }
float4x4 GetWorldToObjectMatrix() { return gWorldToObj; }
float3 TransformObjectToWorld(float3 p) { return mul(gObjToWorld, float4(p, 1)).xyz; }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)gWorldToObj, n)); }
float4 TransformWorldToHClip(float3 p) { return float4(p, 1); }
float4 TransformObjectToHClip(float3 p) { return float4(p, 1); }
float3 TransformWorldToView(float3 p) { return p; }
float3 ApplyShadowBias(float3 p, float3 n, float3 l) { return p; }
float4 ApplyShadowClamping(float4 p) { return p; }
float ComputeFogFactor(float z) { return z; }
float3 MixFog(float3 c, float f) { return c; }
float LinearEyeDepth(float d, float4 zbp) { return d; }
float SampleSceneDepth(float2 uv) { return uv.x; }
float3 SampleSceneColor(float2 uv) { return float3(uv, 0); }
float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy; }
float3 GetWorldSpaceNormalizeViewDir(float3 p) { return normalize(_WorldSpaceCameraPos - p); }
float4 TransformWorldToShadowCoord(float3 p) { return float4(p, 1); }
float3 SampleSH(float3 n) { return n; }
float3 SRGBToLinear(float3 c) { return c; }
float3 UnpackNormal(float4 p) { return normalize(p.xyz * 2 - 1); }
float3 NormalizeNormalPerPixel(float3 n) { return normalize(n); }
float2 PackNormalOctRectEncode(float3 n) { return n.xy; }
float3 PackFloat2To888(float2 f) { return float3(f, 0); }
struct InputData { float3 positionWS; float3 normalWS; float3 viewDirectionWS; float4 shadowCoord; float fogCoord; float3 vertexLighting; float3 bakedGI; float2 normalizedScreenSpaceUV; float4 shadowMask; };
struct SurfaceData { float3 albedo; float3 specular; float metallic; float smoothness; float occlusion; float3 emission; float alpha; float3 normalTS; };
float4 UniversalFragmentPBR(InputData i, SurfaceData s) { return float4(s.albedo + s.specular * i.normalWS + s.emission, s.alpha); }
struct Light { float3 direction; float3 color; float distanceAttenuation; float shadowAttenuation; };
Light GetMainLight(float4 sc) { Light l; l.direction = float3(0, 1, 0); l.color = float3(1, 1, 1); l.distanceAttenuation = 1; l.shadowAttenuation = 1; return l; }
