shader_type spatial;
render_mode cull_disabled;
// Штора: складки и покачивание от сквозняка. INSTANCE_CUSTOM.x — фаза, .y — сила ветра.
uniform vec3 tint : source_color = vec3(0.75, 0.62, 0.42);
uniform float pleats = 26.0;
uniform float depth = 0.05;
uniform float sheer = 0.0;
varying float shade;
varying float tear;
varying float burned;
void vertex(){
	float ph = INSTANCE_CUSTOM.x * 6.283;
	tear = INSTANCE_CUSTOM.z;
	burned = INSTANCE_CUSTOM.w;
	float wind = 0.3 + INSTANCE_CUSTOM.y + tear * 3.0;
	float hang = 1.0 - UV.y;           // 0 — верх, 1 — низ
	float hang2 = hang * hang;
	float s = sin(UV.x * pleats + ph);
	VERTEX.z += s * depth * (0.6 + 0.4 * hang);
	VERTEX.z += hang2 * wind * 0.08 * sin(TIME * 0.9 + ph + UV.x * 2.0);
	VERTEX.x += hang2 * wind * 0.03 * sin(TIME * 0.7 + ph * 1.7);
	// порванная штора: хлещет сквозняком, нижние лоскуты скручиваются
	VERTEX.z += tear * hang2 * 0.5 * sin(TIME * 7.0 + UV.x * 14.0 + ph);
	VERTEX.x += tear * hang2 * 0.12 * sin(TIME * 5.0 + UV.y * 9.0 + ph);
	VERTEX.y += tear * hang2 * 0.18;
	shade = 0.75 + 0.25 * s;
}
float h21(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment(){
	if (tear > 0.01) {
		float hang = 1.0 - UV.y;
		float col = floor(UV.x * 9.0);
		float cut = h21(vec2(col, 3.0)) * 0.75 * tear;
		if (hang > 1.0 - cut) discard;
		if (h21(floor(UV * vec2(16.0, 10.0)) + col) < tear * 0.22) discard;
	}
	float edge = (1.0 - UV.y) * 0.85 + 0.14 * h21(floor(UV * vec2(18.0, 20.0)));
	if (edge < burned) discard;
	ALBEDO = tint * shade * (1.0 - smoothstep(edge - 0.22, edge, burned) * min(1.0, burned * 8.0));
	ROUGHNESS = 0.95;
	BACKLIGHT = tint * (0.35 + sheer);
}
