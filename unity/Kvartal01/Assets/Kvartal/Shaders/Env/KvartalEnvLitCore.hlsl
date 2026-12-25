// District URP lit shader core (U-22a) defines structures, instance data and surface output.
// Include inside HLSLINCLUDE before shader properties and KSurface. Include KvartalEnvLitPasses.hlsl
// in each Pass for vertex, fragment, shadow, depth and DepthNormals code.
// Unverified in Unity. No cloud Editor available (see docs/unity/env-shaders.md).
#ifndef KVARTAL_ENV_LIT_CORE_INCLUDED
#define KVARTAL_ENV_LIT_CORE_INCLUDED

// Enable the URP specular workflow keyword to preserve Godot SPECULAR (0..1, F0 = 0.08 * SPECULAR).
#define _SPECULAR_SETUP 1

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "KvartalEnvCommon.hlsl"

// Kvartal.World.Runtime.InstancedMeshGroup sets Godot MultiMesh COLOR and INSTANCE_CUSTOM
// via MaterialPropertyBlock.SetVectorArray in batches of up to 1023. Without a block, Properties default to (1,1,1,1) and (0,0,0,0).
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
    float2 uv : TEXCOORD2;                      // Unity UV (importer already flipped V). Godot UV = (u, 1 - v).
    float4 color : TEXCOORD3;                   // Godot COLOR = vertex color * instance color
    nointerpolation float4 custom : TEXCOORD4;  // INSTANCE_CUSTOM without interpolation (Godot flat)
    float3 lp : TEXCOORD5;                      // VERTEX * model scale in local Godot axes (mirrored z)
    float3 ln : TEXCOORD6;                      // local normal in Godot axes
    float3 sc : TEXCOORD7;                      // model scale by column
    half fog : TEXCOORD8;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// Shader outputs equivalent to Godot fragment(). The normal already uses Unity world axes.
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
    float alphaClip;     // Threshold for clip(alpha - alphaClip) with K_ALPHACLIP enabled.
};

KSurfaceOut KDefaultSurface()
{
    KSurfaceOut o;
    o.albedo = float3(1, 1, 1); o.alpha = 1; o.normalWS = float3(0, 1, 0); o.rough = 1; o.metallic = 0;
    o.specular = 0.5; o.emission = float3(0, 0, 0); o.backlight = float3(0, 0, 0); o.alphaClip = 0;
    return o;
}

// Godot world normal from the varying (mirrored z).
float3 KNormalGodot(Varyings IN, bool front)
{
    float3 n = normalize(KToGodot(IN.normalWS));
    return front ? n : -n;
}

#endif
