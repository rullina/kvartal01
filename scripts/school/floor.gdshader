shader_type spatial;
// Полы школы. kind: 0 — плитка коридора, 1 — линолеум, 2 — спортзал (доска + разметка), 3 — кафель, 4 — паркет
uniform int kind = 0;
uniform vec3 c1 : source_color = vec3(0.55, 0.52, 0.47);
uniform vec3 c2 : source_color = vec3(0.36, 0.30, 0.26);
uniform vec2 center = vec2(0.0);
varying vec3 wpos;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
	return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }
void vertex(){ wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
float line(float d, float w){ return 1.0 - smoothstep(w * 0.5, w * 0.5 + 0.01, abs(d)); }
void fragment(){
	vec2 p = wpos.xz;
	float g = noise(p * 2.0) * 0.6 + noise(p * 9.0) * 0.4;
	vec3 col; float rough = 0.6;
	if (kind == 0) {
		vec2 t = floor(p / 0.4);
		float chk = mod(t.x + t.y, 2.0);
		col = mix(c1, c2, chk) * (0.9 + 0.15 * g);
		vec2 f = fract(p / 0.4);
		if (min(f.x, f.y) < 0.03) col *= 0.7;
		rough = 0.35 + 0.2 * g;
	} else if (kind == 1) {
		col = c1 * (0.85 + 0.2 * g);
		if (fract(p.x / 2.0) < 0.004) col *= 0.75;
		col *= 1.0 - 0.15 * noise(p * 0.7);
		rough = 0.5;
	} else if (kind == 2) {
		float b = floor(p.x / 0.12);
		float plank = floor((p.y + hash(vec2(b, 1.0)) * 3.0) / 2.4);
		col = c1 * (0.8 + 0.25 * hash(vec2(b, plank))) * (0.9 + 0.12 * noise(vec2(p.x * 40.0, p.y * 1.5)));
		if (fract(p.x / 0.12) < 0.04) col *= 0.75;
		vec2 q = p - center;
		float m = 0.0;
		m += line(abs(q.x) - 4.25, 0.05) * step(abs(q.y), 9.5);
		m += line(abs(q.y) - 9.5, 0.05) * step(abs(q.x), 4.25);
		m += line(q.y, 0.05) * step(abs(q.x), 4.25);
		m += line(length(q) - 1.6, 0.05);
		m += line(length(vec2(q.x, abs(q.y) - 9.5)) - 3.0, 0.05) * step(abs(q.y), 9.5);
		col = mix(col, vec3(0.85, 0.2, 0.15), clamp(m, 0.0, 1.0) * 0.85);
		rough = 0.35;
	} else if (kind == 3) {
		vec2 f = fract(p / 0.2);
		col = c1 * (0.92 + 0.1 * g);
		if (min(f.x, f.y) < 0.05) col = vec3(0.45, 0.45, 0.43);
		rough = 0.25;
	} else {
		vec2 q = p / vec2(0.07, 0.42);
		float row = floor(q.x);
		float k = floor(q.y + mod(row, 2.0) * 0.5);
		col = mix(c1, c2, hash(vec2(row, k))) * (0.85 + 0.2 * noise(vec2(p.x * 3.0, p.y * 30.0)));
		if (fract(q.x) < 0.06 || fract(q.y + mod(row, 2.0) * 0.5) < 0.02) col *= 0.7;
		rough = 0.45;
	}
	ALBEDO = col;
	ROUGHNESS = rough;
}
