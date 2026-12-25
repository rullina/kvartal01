shader_type spatial;
// Стены школы из ячеек (MultiMesh). INSTANCE_CUSTOM: x,z — нормаль наружу (мир), y — 1 если наружная стена,
// w — 1 если соседняя ячейка выбита (боковые грани показывают кирпич).
uniform vec3 paint_col : source_color = vec3(0.33, 0.52, 0.50);
uniform vec3 white_col : source_color = vec3(0.86, 0.85, 0.80);
uniform vec3 facade_col : source_color = vec3(0.90, 0.89, 0.83);
uniform vec3 plinth_col : source_color = vec3(0.62, 0.62, 0.58);
uniform vec3 brick_col : source_color = vec3(0.55, 0.29, 0.22);
uniform float panel_h = 1.45;
varying vec3 wpos;
varying vec3 wnrm;
varying flat vec4 cd;

float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
	return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }

void vertex(){
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	cd = INSTANCE_CUSTOM;
}

vec3 brick(vec2 p){
	float row = floor(p.y / 0.077);
	float x = p.x / 0.25 + (mod(row, 2.0) * 0.5);
	vec2 f = vec2(fract(x), fract(p.y / 0.077));
	float mortar = step(f.x, 0.05) + step(f.y, 0.12);
	vec3 c = brick_col * (0.8 + 0.4 * hash(vec2(floor(x), row)));
	return mix(c, vec3(0.6, 0.58, 0.54), clamp(mortar, 0.0, 1.0));
}

void fragment(){
	vec3 n = normalize(vec3(cd.x, 0.0, cd.z));
	float facing = dot(wnrm, n);
	float along = abs(wnrm.y);
	float floor_y = wpos.y < 4.2 ? 0.6 : 4.35;
	float ly = wpos.y - floor_y;
	vec2 uvw = vec2(dot(wpos.xz, vec2(-n.z, n.x)), wpos.y);
	float g = noise(uvw * 3.0) * 0.5 + noise(uvw * 17.0) * 0.5;
	vec3 col;
	float rough = 0.9;
	if (facing > 0.5 && cd.y > 0.5) {
		// фасад
		col = facade_col * (0.92 + 0.12 * g);
		if (wpos.y < 0.58) col = plinth_col * (0.85 + 0.2 * g);
		// потёки под окнами и грязь снизу
		col *= 1.0 - 0.18 * smoothstep(1.2, 0.0, wpos.y) * noise(uvw * vec2(6.0, 0.6));
	} else if (abs(facing) > 0.5) {
		// интерьер: панель масляной краской снизу, побелка сверху
		bool panel = ly > -0.05 && ly < panel_h;
		col = panel ? paint_col * (0.94 + 0.1 * g) : white_col * (0.93 + 0.1 * g);
		rough = panel ? 0.45 : 0.95;
		if (abs(ly - panel_h) < 0.018) col = paint_col * 0.55;   // полоска по краю панели
		if (ly > -0.05 && ly < 0.1) col = vec3(0.24, 0.17, 0.12); // плинтус
		col *= 1.0 - 0.12 * smoothstep(0.5, 0.0, ly) * g;
	} else {
		// торцы ячеек: штукатурка у проёмов, кирпич у пробоин
		col = cd.w > 0.5 ? brick(vec2(uvw.x + wpos.z * 0.37, wpos.y)) : white_col * 0.9;
		if (along > 0.5 && cd.w < 0.5) col = white_col * 0.92;
	}
	float soot = clamp(fract(cd.w) * 2.5 * (0.7 + g), 0.0, 1.0);
	ALBEDO = mix(col, vec3(0.024,0.016,0.012), soot);
	ROUGHNESS = rough;
}
