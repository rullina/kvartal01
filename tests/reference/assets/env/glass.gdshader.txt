shader_type spatial;
// Стёкла окон (MultiMesh): цвет экземпляра; INSTANCE_CUSTOM.x = 1 — окно светится ночью.
#include "res://assets/env/common.gdshaderinc"
uniform float night : hint_range(0.0, 1.0) = 1.0;
uniform float wet : hint_range(0.0, 1.0) = 1.0;
varying vec4 cust;
varying vec3 wp;
void vertex() { cust = INSTANCE_CUSTOM; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 base = k_srgb(COLOR.rgb) * 0.35;
	float lit = cust.x * night;
	vec3 warm = mix(vec3(1.0, 0.66, 0.36), vec3(0.95, 0.9, 0.75), cust.y);
	float blind = 0.7 + 0.3 * step(0.5, fract(wp.y * 9.0));
	ALBEDO = base;
	ROUGHNESS = 0.05 + 0.08 * k_noise(wp.xy * 3.0 + wp.z) * wet;
	METALLIC = 0.7;
	EMISSION = warm * lit * 1.8 * blind;
}
