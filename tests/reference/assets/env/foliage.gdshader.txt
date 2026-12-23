shader_type spatial;
// Кроны деревьев и кусты (MultiMesh): цвет экземпляра, комки листвы, ветер, мокрый блеск.
#include "res://assets/env/common.gdshaderinc"
uniform float wet : hint_range(0.0, 1.0) = 1.0;
uniform float wind = 1.0;
varying vec3 wp;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	float ph = TIME * 1.3 + o.x * 0.21 + o.z * 0.17;
	float amp = 0.05 * wind * clamp(o.y * 0.1, 0.0, 1.0);
	VERTEX += (inverse(mat3(MODEL_MATRIX)) * vec3(sin(ph), 0.0, cos(ph * 0.8)) * amp);
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
	vec3 base = k_srgb(COLOR.rgb);
	float clump = k_noise(wp.xz * 2.7 + wp.y * 1.9) * 0.6 + k_noise(wp.xy * 6.0) * 0.4;
	base *= mix(0.62, 1.12, clump);
	base *= mix(1.0, 0.7, wet);
	ALBEDO = base;
	ROUGHNESS = mix(0.85, 0.65, wet);
	SPECULAR = 0.35;
	BACKLIGHT = base * 0.5;
	NORMAL_MAP = normalize(vec3(vec2(k_noise(wp.xz * 9.0), k_noise(wp.zy * 9.0)) * 0.6 + 0.2, 1.0));
}
