shader_type spatial;
render_mode cull_disabled;
// Кроны из листовых карт (MultiMesh): атлас «ветка с листьями» собран из листьев ambientCG (CC0),
// цвет экземпляра слегка подкрашивает, нормали «сферические» (мягкий свет кроны), ветер, мокрый блеск.
#include "res://assets/env/common.gdshaderinc"
uniform sampler2D leaf_tex : source_color, filter_linear_mipmap_anisotropic;
uniform float wet : hint_range(0.0, 1.0) = 1.0;
uniform float wind = 1.0;
uniform float alpha_cut = 0.45;
varying vec3 wp;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	float ph = TIME * 1.3 + o.x * 0.21 + o.z * 0.17;
	float amp = 0.06 * wind * clamp(o.y * 0.1, 0.0, 1.0);
	VERTEX += inverse(mat3(MODEL_MATRIX)) * vec3(sin(ph + VERTEX.y * 2.0), 0.0, cos(ph * 0.8)) * amp;
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
	vec4 t = texture(leaf_tex, UV);
	vec3 tint = k_srgb(COLOR.rgb) / vec3(0.14, 0.22, 0.05);
	vec3 base = t.rgb * mix(vec3(1.0), clamp(tint, 0.5, 1.6), 0.55);
	base *= mix(1.0, 0.72, wet);
	ALBEDO = base;
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
	ROUGHNESS = mix(0.8, 0.62, wet);
	SPECULAR = 0.35;
	BACKLIGHT = base * 0.6;
}
