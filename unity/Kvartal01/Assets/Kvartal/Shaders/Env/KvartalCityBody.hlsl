// Тело материала коробок квартала (перенос assets/env/city_body.gdshaderinc, U-22a): общий код city и city_roof.
// Цвет — из экземпляра (COLOR); PBR-текстура ambientCG проецируется по доминирующей оси мира и добавляет деталь,
// сохраняя исходный цвет. INSTANCE_CUSTOM.x > 0 — фасад с окнами (шаг окон, высота этажа, зерно, флаги:
// 1 швы панелей, 2 балконные ниши, 4 частный дом). Подключается после свойств шейдера внутри HLSLINCLUDE.
#ifndef KVARTAL_CITY_BODY_INCLUDED
#define KVARTAL_CITY_BODY_INCLUDED

TEXTURE2D(_tex_ar); SAMPLER(sampler_tex_ar);
TEXTURE2D(_tex_n);  SAMPLER(sampler_tex_n);
CBUFFER_START(UnityPerMaterial)
    float _wet, _lit_windows, _night, _base_rough, _metal, _tex_on, _tex_scale, _use_color, _normal_strength;
    float4 _tex_mean;
CBUFFER_END

void KSurface(Varyings IN, bool front, inout KSurfaceOut o)
{
    float3 wp = KToGodot(IN.positionWS);
    float3 wn = normalize(KToGodot(IN.normalWS));
    float3 ln = IN.ln;
    float3 lp = IN.lp;
    float3 sc = IN.sc;
    float4 cust = IN.custom;
    float3 base = k_srgb(IN.color.rgb);
    float rough = _base_rough;
    float met = _metal;
    float3 emis = float3(0, 0, 0);
    float3 nw = wn;
    if (!front) nw = -nw;
    float up = clamp(nw.y, 0.0, 1.0);
    float g = k_fbm(wp.xz * 0.45 + float2(wp.y * 0.21, wp.y * 0.6));
    if (_tex_on > 0.5)
    {
        float3 an = abs(nw);
        float2 uv; float3 T; float3 Bv;
        float2 dwx, dwy;     // производные uv: берём от мировой позиции той же оси
        float3 px = ddx(wp), py = ddy(wp);
        if (an.y > an.x && an.y > an.z) { uv = wp.xz; T = float3(1, 0, 0); Bv = float3(0, 0, 1); dwx = px.xz; dwy = py.xz; }
        else if (an.x > an.z) { float s = sign(nw.x); uv = float2(wp.z * s, -wp.y); T = float3(0, 0, s); Bv = float3(0, -1, 0); dwx = float2(px.z * s, -px.y); dwy = float2(py.z * s, -py.y); }
        else { float s = sign(nw.z); uv = float2(-wp.x * s, -wp.y); T = float3(-s, 0, 0); Bv = float3(0, -1, 0); dwx = float2(-px.x * s, -px.y); dwy = float2(-py.x * s, -py.y); }
        uv /= _tex_scale; dwx /= _tex_scale; dwy /= _tex_scale;
        float4 ar = k_tex(TEXTURE2D_ARGS(_tex_ar, sampler_tex_ar), uv, dwx, dwy);
        float3 tn = UnpackNormal(k_tex(TEXTURE2D_ARGS(_tex_n, sampler_tex_n), uv, dwx, dwy));
        float3 detail = clamp(ar.rgb / _tex_mean.rgb, 0.0, 3.0);
        base = _use_color > 0.5 ? base * detail : ar.rgb;
        base *= lerp(0.92, 1.06, g);
        rough = lerp(_base_rough, ar.a, 0.8);
        nw = normalize(nw * tn.z + (T * tn.x + Bv * tn.y) * _normal_strength);
    }
    else
    {
        base *= lerp(0.84, 1.07, g);
    }
    float streak = k_noise(float2((wp.x + wp.z) * 3.1, wp.y * 0.18));
    base *= 1.0 - (1.0 - up) * _wet * 0.18 * k_smooth(0.45, 0.9, streak);
    float glass = 0.0;
    if (cust.x > 0.0 && abs(ln.y) < 0.5)
    {
        float S = cust.x, F = cust.y, seed = cust.z;
        int flags = (int)(cust.w + 0.5);
        bool side_x = abs(ln.x) > 0.5;
        float u = side_x ? lp.z * sign(ln.x) : -lp.x * sign(ln.z);
        float L = side_x ? sc.z : sc.x;
        float y = lp.y + sc.y * 0.5;
        float N = max(1.0, floor((L - 1.2) / S));
        float uu = u + N * S * 0.5;
        float col = floor(uu / S);
        float fx = frac(uu / S) * S - S * 0.5;
        float y0 = (flags & 4) != 0 ? 0.55 : 0.45;
        float row = floor((y - y0) / F);
        float fy = (y - y0) - row * F;
        float ww = min(1.45, S * 0.6) * 0.5;
        float wb = F * 0.28, wt = F * 0.76;
        float rows = floor((sc.y - y0) / F + 0.15);
        bool inside = col >= 0.0 && col < N && row >= 0.0 && row < rows;
        if ((flags & 1) != 0)
        {
            float seam = max(1.0 - k_smooth(0.0, 0.035, abs(fy)), 1.0 - k_smooth(0.0, 0.035, abs(abs(fx) - S * 0.5)));
            base *= 1.0 - 0.35 * seam;
        }
        if (inside && abs(fx) < ww + 0.08 && fy > wb - 0.08 && fy < wt + 0.08)
        {
            float h = k_hash(float2(col + seed * 13.0 + (side_x ? 50.0 : 0.0) * sign(ln.x + ln.z), row + seed));
            bool fr = abs(fx) > ww || fy < wb || fy > wt || abs(fx) < 0.035 || abs(fy - lerp(wb, wt, 0.72)) < 0.03;
            nw = wn;
            if (fr) { base = float3(0.82, 0.82, 0.8); rough = 0.5; }
            else
            {
                glass = 1.0;
                float h2 = k_hash(float2(h * 91.0, seed));
                float lit = step(1.0 - _lit_windows, h) * _night;
                float curtain = 0.55 + 0.45 * k_noise(float2(fx * 4.0, h * 20.0));
                float3 warm = lerp(float3(1.0, 0.62, 0.3), float3(1.0, 0.85, 0.62), h2);
                if (h2 > 0.82) warm = float3(0.55, 0.75, 1.0);
                base = float3(0.025, 0.03, 0.035);
                rough = 0.06; met = 0.6;
                emis = warm * lit * curtain * 2.4 * k_smooth(wb, wb + 0.35, fy);
            }
        }
        if (inside && abs(fx) < ww + 0.15 && fy > wb - 0.2 && fy < wb - 0.08) { base *= 0.55; }
        if ((flags & 2) != 0 && inside && abs(fx) < ww + 0.5 && fy < wb && fy > 0.05 && k_mod(col, 2.0) < 1.0) { base *= 0.8; }
    }
    if (glass < 0.5)
    {
        base *= lerp(1.0, 0.62, _wet * (0.6 + 0.4 * up));
        rough = lerp(rough, 0.45 + 0.2 * g, _wet * up);
        rough = lerp(rough, rough * 0.85, _wet * (1.0 - up));
    }
    o.normalWS = KToGodot(nw);
    o.albedo = base;
    o.rough = rough;
    o.metallic = met;
    o.specular = 0.4;
    o.emission = emis;
}

#endif
