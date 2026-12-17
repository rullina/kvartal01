// Ядро освещаемых шейдеров квартала на URP (U-22a): структуры, данные экземпляра, выход поверхности.
// Подключается внутри HLSLINCLUDE шейдера ПЕРЕД его свойствами и функцией KSurface; проходы (вершина, фрагмент,
// тень, глубина, DepthNormals) лежат в KvartalEnvLitPasses.hlsl и подключаются в каждом Pass.
// НЕ ПРОВЕРЕНО в Unity: в облаке редактора нет (см. docs/unity/env-shaders.md).
#ifndef KVARTAL_ENV_LIT_CORE_INCLUDED
#define KVARTAL_ENV_LIT_CORE_INCLUDED

// Godot SPECULAR (0..1, F0 = 0.08 * SPECULAR) задаётся в specular workflow URP; без этого ключа SPECULAR терялся бы.
#define _SPECULAR_SETUP 1

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "KvartalEnvCommon.hlsl"

// Цвет и custom экземпляра MultiMesh Godot (COLOR, INSTANCE_CUSTOM). Заполняет Kvartal.World.Runtime.InstancedMeshGroup
// через MaterialPropertyBlock.SetVectorArray по пачкам до 1023. Без блока свойств действуют значения из Properties (1,1,1,1) и (0,0,0,0).
UNITY_INSTANCING_BUFFER_START(KInst)
    UNITY_DEFINE_INSTANCED_PROP(float4, _InstColor)
    UNITY_DEFINE_INSTANCED_PROP(float4, _InstCustom)
UNITY_INSTANCING_BUFFER_END(KInst)

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;                      // UV Unity (V уже перевёрнут импортёром); Godot-UV = (u, 1 - v)
    float4 color : TEXCOORD3;                   // COLOR Godot: цвет вершины * цвет экземпляра
    nointerpolation float4 custom : TEXCOORD4;  // INSTANCE_CUSTOM (без интерполяции, аналог flat в Godot)
    float3 lp : TEXCOORD5;                      // VERTEX * масштаб модели, в локальных осях Godot (z зеркален)
    float3 ln : TEXCOORD6;                      // локальная нормаль в осях Godot
    float3 sc : TEXCOORD7;                      // масштаб модели по столбцам
    half fog : TEXCOORD8;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// Что считает шейдер (аналог выходов fragment() Godot). Нормаль уже в мировых осях Unity.
struct KSurfaceOut
{
    float3 albedo;
    float alpha;
    float3 normalWS;
    float rough;
    float metallic;
    float specular;      // Godot SPECULAR
    float3 emission;
    float3 backlight;    // Godot BACKLIGHT
    float alphaClip;     // порог для clip(alpha - alphaClip), если у шейдера включён K_ALPHACLIP
};

KSurfaceOut KDefaultSurface()
{
    KSurfaceOut o;
    o.albedo = float3(1, 1, 1); o.alpha = 1; o.normalWS = float3(0, 1, 0); o.rough = 1; o.metallic = 0;
    o.specular = 0.5; o.emission = float3(0, 0, 0); o.backlight = float3(0, 0, 0); o.alphaClip = 0;
    return o;
}

// Мировая нормаль Godot (z зеркален) из варьинга.
float3 KNormalGodot(Varyings IN, bool front)
{
    float3 n = normalize(KToGodot(IN.normalWS));
    return front ? n : -n;
}

#endif
