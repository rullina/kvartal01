shader_type spatial;
// Земля: 0 трава, 1 асфальт, 2 грунт, 3 резина/корт, 4 плитка. PBR-текстуры ambientCG (альбедо+шероховатость,
// нормаль), подкрашенные цветом участка (tint относительно опорного цвета вида). Лужи, мокрый блеск, круги от капель.
#include "res://assets/env/common.gdshaderinc"
instance uniform vec4 tint : source_color = vec4(0.5, 0.5, 0.5, 1.0);
instance uniform float kind = 1.0;
uniform float wet : hint_range(0.0, 1.0) = 1.0;
uniform float rain : hint_range(0.0, 1.0) = 1.0;
uniform float tex_on = 1.0;
uniform sampler2D grass_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubber_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rubber_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D paving_ar : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D paving_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 wp;

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = wp.xz;
	int k = int(kind + 0.5);
	vec3 tcol = k_srgb(tint.rgb);
	float n = k_fbm(p * 0.33);
	float macro = k_fbm(p * 0.045 + 7.0);
	vec3 base = tcol;
	float rough = 0.9;
	float pud_amt = 1.0;
	vec3 tn = vec3(0, 0, 1);
	if (tex_on > 0.5) {
		vec4 ar; vec4 nn;
		if (k == 0) {
			vec2 uv = p / 2.6;
			ar = mix(texture(grass_ar, uv), texture(grass_ar, p / 7.3 + 0.37), 0.35); nn = texture(grass_n, uv);
			base = ar.rgb * tcol / k_srgb(vec3(0.498, 0.608, 0.322));
			base *= mix(vec3(0.85, 0.92, 0.8), vec3(1.12, 1.06, 0.88), macro);
			pud_amt = 0.12;
		} else if (k == 1) {
			vec2 uv = p / 3.5;
			ar = texture(asphalt_ar, uv); nn = texture(asphalt_n, uv);
			base = ar.rgb * tcol / k_srgb(vec3(0.373, 0.392, 0.4)) * 1.3;
			base *= mix(0.85, 1.1, macro);
		} else if (k == 2) {
			vec2 uv = p / 3.0;
			ar = texture(dirt_ar, uv); nn = texture(dirt_n, uv);
			base = ar.rgb * tcol / k_srgb(vec3(0.725, 0.663, 0.569)) * 0.95;
			base *= mix(0.8, 1.12, macro);
			pud_amt = 1.3;
		} else if (k == 3) {
			vec2 uv = p / 2.0;
			ar = texture(rubber_ar, uv); nn = texture(rubber_n, uv);
			float l = dot(ar.rgb, vec3(0.333)) / 0.022;
			base = tcol * clamp(l, 0.6, 1.5);
			pud_amt = 0.6;
		} else {
			vec2 uv = p / 2.2;
			ar = texture(paving_ar, uv); nn = texture(paving_n, uv);
			base = ar.rgb * tcol / k_srgb(vec3(0.663, 0.678, 0.675)) * 1.4;
		}
		rough = ar.a;
		tn = k_unpack_normal(nn);
	} else {
		base *= mix(0.78, 1.1, n);
	}
	float pm = k_fbm(p * 0.11 + vec2(17.0, 3.0)) + 0.12 * k_noise(p * 1.3);
	float puddle = smoothstep(0.64, 0.68, pm * (0.85 + 0.15 * pud_amt)) * wet * min(pud_amt, 1.0);
	float damp = smoothstep(0.5, 0.6, pm) * wet;
	base *= mix(1.0, k == 0 ? 0.8 : 0.6, wet) * mix(1.0, 0.75, damp);
	rough = mix(rough, k == 0 ? 0.8 : 0.55 * rough + 0.3, wet);
	rough = mix(rough, 0.4, damp * 0.6);
	base = mix(base, base * 0.45, puddle);
	rough = mix(rough, 0.1, puddle);
	vec2 rip = k_ripples(p, TIME) * puddle * rain;
	vec3 nm = normalize(vec3(tn.xy * (1.0 - puddle) + rip, tn.z));
	NORMAL_MAP = nm * 0.5 + 0.5;
	NORMAL_MAP_DEPTH = 1.0;
	ALBEDO = base;
	ROUGHNESS = rough;
	SPECULAR = mix(0.3, 0.5, puddle);
}
