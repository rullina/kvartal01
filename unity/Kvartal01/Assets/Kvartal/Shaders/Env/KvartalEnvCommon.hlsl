// Общие функции шейдеров квартала (перенос assets/env/common.gdshaderinc, U-22a). Формулы те же, что в Godot.
// Соглашение: узоры (шум, лужи, проекция текстур) считаются в мировых координатах GODOT, то есть с z = -z Unity
// (импортёр зеркалит ось Z: docs/unity/export-format.md). Поэтому шейдеры сначала переводят позицию и нормаль
// через KToGodot и обратно, и узор совпадает с Godot в числах.
#ifndef KVARTAL_ENV_COMMON_INCLUDED
#define KVARTAL_ENV_COMMON_INCLUDED

float3 KToGodot(float3 v) { return float3(v.x, v.y, -v.z); }   // зеркало Z: Unity <-> Godot (в обе стороны)

// smoothstep как в GLSL, но с формулой явно: у Godot встречаются перевёрнутые границы (smoothstep(0.45, 0.0, r)).
float k_smooth(float e0, float e1, float x)
{
    float t = saturate((x - e0) / (e1 - e0));
    return t * t * (3.0 - 2.0 * t);
}

float k_mod(float x, float y) { return x - y * floor(x / y); }   // GLSL mod

float k_hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float k_noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(k_hash(i), k_hash(i + float2(1, 0)), f.x), lerp(k_hash(i + float2(0, 1)), k_hash(i + float2(1, 1)), f.x), f.y);
}

float k_fbm(float2 p)
{
    float a = 0.0, w = 0.5;
    for (int i = 0; i < 4; i++)
    {
        a += k_noise(p) * w;
        p = float2(1.6 * p.x - 1.2 * p.y, 1.2 * p.x + 1.6 * p.y);   // mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p
        w *= 0.5;
    }
    return a;
}

float3 k_srgb(float3 c) { return pow(max(c, 0.0), float3(2.2, 2.2, 2.2)); }

// Круги от капель на луже: наклон нормали (xy).
float2 k_ripples(float2 p, float t)
{
    float2 acc = float2(0.0, 0.0);
    for (int l = 0; l < 2; l++)
    {
        float2 q = p * (2.2 + float(l) * 1.3) + float(l) * 7.31;
        float2 c = floor(q);
        float h = k_hash(c);
        float ph = frac(t * (0.9 + 0.3 * h) + h * 7.0);
        float2 o = float2(k_hash(c + 3.1), k_hash(c + 5.7)) * 0.6 + 0.2;
        float2 d = frac(q) - o;
        float r = length(d);
        float wave = sin((r - ph * 0.45) * 55.0) * (1.0 - ph) * k_smooth(0.45, 0.0, r) * k_smooth(0.0, 0.05, ph * 0.45 - r + 0.05);
        acc += normalize(d + 1e-4) * wave;
    }
    return acc * 0.35;
}

// Выборка с явными производными: у Godot текстуры берутся внутри ветвей по виду поверхности, а в HLSL выборка
// с автоматическими производными внутри расходящегося ветвления запрещена. UV переворачивается по V
// (u, -v): так картинка и карта нормалей лежат относительно мировых осей так же, как в Godot (v вниз).
float4 k_tex(TEXTURE2D_PARAM(t, s), float2 uv, float2 gx, float2 gy)
{
    return SAMPLE_TEXTURE2D_GRAD(t, s, float2(uv.x, -uv.y), float2(gx.x, -gx.y), float2(gy.x, -gy.y));
}

#endif
