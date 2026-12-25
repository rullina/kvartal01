shader_type spatial;
// Мебель и детали: цвет вершин, альфа вершины = шероховатость.
instance uniform float charring : hint_range(0.0,1.0) = 0.0;
uniform float grain = 0.12;
varying vec3 wpos;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
	return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }
void vertex(){ wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment(){
	float g = noise(UV * vec2(3.0, 24.0)) * 0.6 + noise(wpos.xz * 11.0 + wpos.y * 7.0) * 0.4;
	ALBEDO = COLOR.rgb * (1.0 - grain + grain * 2.0 * g);
	float ash = smoothstep(0.0, 0.9, charring * (g + 0.69));
	ALBEDO = mix(ALBEDO, vec3(0.045,0.025,0.013) * (g + 0.5), ash);
	ROUGHNESS = mix(COLOR.a, 0.95, ash);
}
