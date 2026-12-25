// Тело материала коробок квартала (общий код city.gdshader и city_roof.gdshader).
// Цвет — из экземпляра (COLOR); PBR-текстура ambientCG проецируется по доминирующей оси мира
// и добавляет деталь (альбедо/шероховатость/нормаль), сохраняя исходный цвет. tex_on = 0 — без текстур.
// INSTANCE_CUSTOM.x > 0 — фасад с окнами (шаг окон, высота этажа, зерно, флаги).
// флаги: 1 — швы панелей, 2 — балконные ниши, 4 — частный дом (окна ниже)
#include "res://assets/env/common.gdshaderinc"
uniform float wet : hint_range(0.0, 1.0) = 1.0;
uniform float lit_windows : hint_range(0.0, 1.0) = 0.35;
uniform float night : hint_range(0.0, 1.0) = 1.0;
uniform float base_rough = 0.86;
uniform float metal = 0.0;
uniform float tex_on = 0.0;
uniform sampler2D tex_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 tex_mean = vec3(0.5);
uniform float tex_scale = 2.0;
uniform float use_color = 1.0;
uniform float normal_strength = 1.0;
varying vec3 lp;
varying vec3 ln;
varying vec3 sc;
varying vec4 cust;
varying vec3 wp;
varying vec3 wn;

void vertex() {
	sc = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	lp = VERTEX * sc;
	ln = NORMAL;
	cust = INSTANCE_CUSTOM;
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 base = k_srgb(COLOR.rgb);
	float rough = base_rough;
	float met = metal;
	vec3 emis = vec3(0.0);
	vec3 nw = wn;
	if (!FRONT_FACING) nw = -nw;
	float up = clamp(nw.y, 0.0, 1.0);
	float g = k_fbm(wp.xz * 0.45 + vec2(wp.y * 0.21, wp.y * 0.6));
	if (tex_on > 0.5) {
		vec3 an = abs(nw);
		vec2 uv; vec3 T; vec3 Bv;
		if (an.y > an.x && an.y > an.z) { uv = wp.xz; T = vec3(1, 0, 0); Bv = vec3(0, 0, 1); }
		else if (an.x > an.z) { uv = vec2(wp.z * sign(nw.x), -wp.y); T = vec3(0, 0, sign(nw.x)); Bv = vec3(0, -1, 0); }
		else { uv = vec2(-wp.x * sign(nw.z), -wp.y); T = vec3(-sign(nw.z), 0, 0); Bv = vec3(0, -1, 0); }
		uv /= tex_scale;
		vec4 ar = texture(tex_ar, uv);
		vec3 tn = k_unpack_normal(texture(tex_n, uv));
		vec3 detail = clamp(ar.rgb / tex_mean, 0.0, 3.0);
		base = use_color > 0.5 ? base * detail : ar.rgb;
		base *= mix(0.92, 1.06, g);
		rough = mix(base_rough, ar.a, 0.8);
		nw = normalize(nw * tn.z + (T * tn.x + Bv * tn.y) * normal_strength);
	} else {
		base *= mix(0.84, 1.07, g);
	}
	float streak = k_noise(vec2((wp.x + wp.z) * 3.1, wp.y * 0.18));
	base *= 1.0 - (1.0 - up) * wet * 0.18 * smoothstep(0.45, 0.9, streak);
	float glass = 0.0;
	if (cust.x > 0.0 && abs(ln.y) < 0.5) {
		float S = cust.x, F = cust.y, seed = cust.z;
		int flags = int(cust.w + 0.5);
		bool side_x = abs(ln.x) > 0.5;
		float u = side_x ? lp.z * sign(ln.x) : -lp.x * sign(ln.z);
		float L = side_x ? sc.z : sc.x;
		float y = lp.y + sc.y * 0.5;
		float N = max(1.0, floor((L - 1.2) / S));
		float uu = u + N * S * 0.5;
		float col = floor(uu / S);
		float fx = fract(uu / S) * S - S * 0.5;
		float y0 = (flags & 4) != 0 ? 0.55 : 0.45;
		float row = floor((y - y0) / F);
		float fy = (y - y0) - row * F;
		float ww = min(1.45, S * 0.6) * 0.5;
		float wb = F * 0.28, wt = F * 0.76;
		float rows = floor((sc.y - y0) / F + 0.15);
		bool inside = col >= 0.0 && col < N && row >= 0.0 && row < rows;
		if ((flags & 1) != 0) {
			float seam = max(1.0 - smoothstep(0.0, 0.035, abs(fy)), 1.0 - smoothstep(0.0, 0.035, abs(abs(fx) - S * 0.5)));
			base *= 1.0 - 0.35 * seam;
		}
		if (inside && abs(fx) < ww + 0.08 && fy > wb - 0.08 && fy < wt + 0.08) {
			float h = k_hash(vec2(col + seed * 13.0 + (side_x ? 50.0 : 0.0) * sign(ln.x + ln.z), row + seed));
			bool frame = abs(fx) > ww || fy < wb || fy > wt || abs(fx) < 0.035 || abs(fy - mix(wb, wt, 0.72)) < 0.03;
			nw = wn;
			if (frame) { base = vec3(0.82, 0.82, 0.8); rough = 0.5; }
			else {
				glass = 1.0;
				float h2 = k_hash(vec2(h * 91.0, seed));
				float lit = step(1.0 - lit_windows, h) * night;
				float curtain = 0.55 + 0.45 * k_noise(vec2(fx * 4.0, h * 20.0));
				vec3 warm = mix(vec3(1.0, 0.62, 0.3), vec3(1.0, 0.85, 0.62), h2);
				if (h2 > 0.82) warm = vec3(0.55, 0.75, 1.0);
				base = vec3(0.025, 0.03, 0.035);
				rough = 0.06; met = 0.6;
				emis = warm * lit * curtain * 2.4 * smoothstep(wb, wb + 0.35, fy);
			}
		}
		if (inside && abs(fx) < ww + 0.15 && fy > wb - 0.2 && fy < wb - 0.08) { base *= 0.55; }
		if ((flags & 2) != 0 && inside && abs(fx) < ww + 0.5 && fy < wb && fy > 0.05 && mod(col, 2.0) < 1.0) { base *= 0.8; }
	}
	if (glass < 0.5) {
		base *= mix(1.0, 0.62, wet * (0.6 + 0.4 * up));
		rough = mix(rough, 0.45 + 0.2 * g, wet * up);
		rough = mix(rough, rough * 0.85, wet * (1.0 - up));
	}
	NORMAL = normalize((VIEW_MATRIX * vec4(nw, 0.0)).xyz);
	ALBEDO = base;
	ROUGHNESS = rough;
	METALLIC = met;
	SPECULAR = 0.4;
	EMISSION = emis;
}
