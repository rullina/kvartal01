shader_type spatial;
// Беговая дорожка стадиона 80×40 (UV плоскости) с разметкой дорожек, как текстура track в kvartal-12.
#include "res://assets/env/common.gdshaderinc"
uniform float wet : hint_range(0.0, 1.0) = 1.0;
uniform float rain : hint_range(0.0, 1.0) = 1.0;
uniform float tex_on = 1.0;
uniform sampler2D grass_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubber_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubber_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 wp;
float rrect(vec2 p, vec2 b, float r) { vec2 q = abs(p) - b + r; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r; }
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 p = (UV - 0.5) * vec2(80.0, 40.0);
	vec3 outside = k_srgb(vec3(0.36, 0.48, 0.30));
	vec3 red = k_srgb(vec3(0.773, 0.408, 0.314));
	vec3 field = k_srgb(vec3(0.27, 0.48, 0.20));
	vec3 line = k_srgb(vec3(1.0, 0.88, 0.78));
	float d = rrect(p, vec2(40.0, 20.0), 9.0);
	vec3 c = outside; float rough = 0.95; float grass = 1.0;
	if (d < 0.0) { c = red; rough = 0.8; grass = 0.0; }
	for (int j = 0; j < 5; j++) {
		float i = 0.32 + float(j) * 0.94;
		float dj = rrect(p, vec2(40.0 - i, 20.0 - i), 9.0 - i);
		if (abs(dj) < 0.046) c = line;
	}
	float df = rrect(p, vec2(40.0 - 4.3, 20.0 - 4.3), 4.9);
	if (df < 0.0) { c = field; rough = 0.95; grass = 1.0; }
	if (p.y < -15.9 && p.y > -20.0 && p.x > 6.0 && p.x < 13.7 && fract((p.x - 6.0) / 1.1) < 0.09) c = line;
	vec3 tn = vec3(0, 0, 1);
	if (tex_on > 0.5) {
		if (grass > 0.5) c *= texture(grass_ar, wp.xz / 2.6).rgb / k_srgb(vec3(0.38, 0.42, 0.18));
		else { c *= clamp(dot(texture(rubber_ar, wp.xz / 2.0).rgb, vec3(0.333)) / 0.022, 0.6, 1.5);
			tn = k_unpack_normal(texture(rubber_n, wp.xz / 2.0)); }
	}
	c *= mix(0.86, 1.08, k_fbm(wp.xz * 0.5));
	if (grass > 0.5) c *= mix(0.92, 1.06, step(0.5, fract(wp.x / 4.0)));
	float pm = k_fbm(wp.xz * 0.13 + 4.0);
	float puddle = smoothstep(0.64, 0.68, pm) * wet * mix(1.0, 0.4, grass);
	c *= mix(1.0, 0.62, wet);
	rough = mix(rough, grass > 0.5 ? 0.82 : 0.6, wet);
	c = mix(c, c * 0.5, puddle); rough = mix(rough, 0.1, puddle);
	NORMAL_MAP = normalize(vec3(tn.xy * (1.0 - puddle) + k_ripples(wp.xz, TIME) * puddle * rain, tn.z)) * 0.5 + 0.5;
	ALBEDO = c; ROUGHNESS = rough;
}
