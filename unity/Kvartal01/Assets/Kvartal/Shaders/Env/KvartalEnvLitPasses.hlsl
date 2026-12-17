// Проходы освещаемых шейдеров квартала: UniversalForward, ShadowCaster, DepthOnly, DepthNormals (для SSAO).
// Подключается внутри HLSLPROGRAM после KvartalEnvLitCore.hlsl и после определения в шейдере функции
// KSurface(Varyings, bool, out KSurfaceOut).
// Необязательные хуки шейдера: K_VERTEX_MOD + void KModifyVertex(inout float3 positionOS) (ветер),
// K_VERTEX_MOD_EX + void KModifyVertexEx(inout float3 positionOS, float2 uv, float4 custom) (шторы),
// K_ALPHACLIP + float KAlphaClipValue(float2 uv) (альфа-отсечение в проходах тени, глубины и DepthNormals),
// K_BACKLIGHT, K_DEPTHNORMALS_GEO (быстрый путь DepthNormals по геометрической нормали без расчёта KSurface).
// НЕ ПРОВЕРЕНО в Unity.
#ifndef KVARTAL_ENV_LIT_PASSES_INCLUDED
#define KVARTAL_ENV_LIT_PASSES_INCLUDED

Varyings KVert(Attributes IN)
{
    Varyings OUT = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(IN);
    UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
    float3 pos = IN.positionOS.xyz;
    float4 instCustom = UNITY_ACCESS_INSTANCED_PROP(KInst, _InstCustom);
#ifdef K_VERTEX_MOD
    KModifyVertex(pos);
#endif
#ifdef K_VERTEX_MOD_EX
    KModifyVertexEx(pos, IN.uv, instCustom);
#endif
    VertexPositionInputs vp = GetVertexPositionInputs(pos);
    OUT.positionCS = vp.positionCS;
    OUT.positionWS = vp.positionWS;
    OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
    OUT.uv = IN.uv;
    OUT.color = IN.color * UNITY_ACCESS_INSTANCED_PROP(KInst, _InstColor);
    OUT.custom = instCustom;
    float4x4 M = GetObjectToWorldMatrix();
    float3 sc = float3(length(float3(M._m00, M._m10, M._m20)), length(float3(M._m01, M._m11, M._m21)), length(float3(M._m02, M._m12, M._m22)));
    OUT.sc = sc;
    OUT.lp = KToGodot(pos) * sc;
    OUT.ln = KToGodot(IN.normalOS);
    OUT.fog = ComputeFogFactor(vp.positionCS.z);
    return OUT;
}

half4 KFrag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(IN);
    KSurfaceOut s = KDefaultSurface();
    KSurface(IN, IS_FRONT_VFACE(face, true, false), s);
#ifdef K_ALPHACLIP
    clip(s.alpha - s.alphaClip);
#endif
    float3 N = normalize(s.normalWS);

    InputData inputData = (InputData)0;
    inputData.positionWS = IN.positionWS;
    inputData.normalWS = N;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
    inputData.fogCoord = IN.fog;
    inputData.vertexLighting = half3(0, 0, 0);
    inputData.bakedGI = SampleSH(N);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);

    // Godot: F0 = mix(0.08 * SPECULAR, ALBEDO, METALLIC); диффузная часть металла нулевая.
    SurfaceData sd = (SurfaceData)0;
    sd.albedo = s.albedo * (1.0 - s.metallic);
    sd.specular = lerp(float3(1, 1, 1) * 0.08 * s.specular, s.albedo, s.metallic);
    sd.metallic = 0;
    sd.smoothness = 1.0 - s.rough;
    sd.occlusion = 1;
    sd.emission = s.emission;
    sd.alpha = 1;
    sd.normalTS = float3(0, 0, 1);

    half4 col = UniversalFragmentPBR(inputData, sd);
#ifdef K_BACKLIGHT
    // Godot BACKLIGHT: свет, проходящий сквозь лист/ткань (диффузия с обратной нормалью). Приблизительно, только главный свет.
    Light ml = GetMainLight(inputData.shadowCoord);
    col.rgb += s.backlight * ml.color * (ml.distanceAttenuation * ml.shadowAttenuation) * saturate(dot(-N, ml.direction));
#endif
    col.rgb = MixFog(col.rgb, inputData.fogCoord);
    col.a = 1;
    return col;
}

// ---- ShadowCaster
float3 _LightDirection;
float3 _LightPosition;

struct ShadowVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

ShadowVaryings KShadowVert(Attributes IN)
{
    ShadowVaryings OUT = (ShadowVaryings)0;
    UNITY_SETUP_INSTANCE_ID(IN);
    UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
    float3 pos = IN.positionOS.xyz;
#ifdef K_VERTEX_MOD
    KModifyVertex(pos);
#endif
#ifdef K_VERTEX_MOD_EX
    KModifyVertexEx(pos, IN.uv, UNITY_ACCESS_INSTANCED_PROP(KInst, _InstCustom));
#endif
    float3 positionWS = TransformObjectToWorld(pos);
    float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
    OUT.positionCS = ApplyShadowClamping(positionCS);
    OUT.uv = IN.uv;
    return OUT;
}

half4 KShadowFrag(ShadowVaryings IN) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(IN);
#ifdef K_ALPHACLIP
    clip(KAlphaClipValue(IN.uv));
#endif
    return 0;
}

// ---- DepthOnly
ShadowVaryings KDepthVert(Attributes IN)
{
    ShadowVaryings OUT = (ShadowVaryings)0;
    UNITY_SETUP_INSTANCE_ID(IN);
    UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
    float3 pos = IN.positionOS.xyz;
#ifdef K_VERTEX_MOD
    KModifyVertex(pos);
#endif
#ifdef K_VERTEX_MOD_EX
    KModifyVertexEx(pos, IN.uv, UNITY_ACCESS_INSTANCED_PROP(KInst, _InstCustom));
#endif
    OUT.positionCS = TransformObjectToHClip(pos);
    OUT.uv = IN.uv;
    return OUT;
}

half4 KDepthFrag(ShadowVaryings IN) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(IN);
#ifdef K_ALPHACLIP
    clip(KAlphaClipValue(IN.uv));
#endif
    return 0;
}

// ---- DepthNormals (для SSAO и экранных эффектов URP)
Varyings KDepthNormalsVert(Attributes IN)
{
    return KVert(IN);
}

half4 KDepthNormalsFrag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(IN);
#ifdef K_DEPTHNORMALS_GEO
    #ifdef K_ALPHACLIP
        clip(KAlphaClipValue(IN.uv));
    #endif
    float3 normalWS = NormalizeNormalPerPixel(KToGodot(KNormalGodot(IN, IS_FRONT_VFACE(face, true, false))));
#else
    KSurfaceOut s = KDefaultSurface();
    KSurface(IN, IS_FRONT_VFACE(face, true, false), s);
    #ifdef K_ALPHACLIP
        clip(s.alpha - s.alphaClip);
    #endif
    float3 normalWS = NormalizeNormalPerPixel(s.normalWS);
#endif
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = PackNormalOctRectEncode(normalWS);
    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
    return half4(packedNormalWS, 0.0);
#else
    return half4(normalWS, 0.0);
#endif
}

#endif
