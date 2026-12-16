shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// Billboard с вертикальной осью. Случайная фаза частицы не синхронизирует языки.
uniform sampler2D flow : repeat_enable, filter_linear;
varying flat float seed;
varying flat float age;
void vertex() {
	seed = dot(MODEL_MATRIX[3].xz, vec2(1.91, -2.35)) + INSTANCE_CUSTOM.w * 3.2;
	age = INSTANCE_CUSTOM.y;
	float size = length(MODEL_MATRIX[0].xyz);
	vec3 right = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	vec3 up = vec3(0.0, 1.0, 0.0);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(size * right, 0.0), vec4(size * up, 0.0),
		vec4(size * cross(right, up), 0.0), MODEL_MATRIX[3]);
}

void fragment() {
	float y = 1.0 - UV.y;
	vec2 p = vec2(UV.x * 0.72 + seed, y * 0.73 - TIME * 1.18 + seed);
	float eddy = texture(flow, p * 0.75).r - 0.5;
	float fine = texture(flow, p * 1.84 + vec2(eddy * 0.42, -TIME * 0.41)).r;
	float x = (UV.x - 0.5) * 2.0 + eddy * (0.38 + 1.38 * y);
	float contour = abs(x) + pow(y, 1.55) + (0.53 - fine) * 0.82 + eddy * 0.54;
	float core = 1.0 - smoothstep(0.06, 0.97, contour + age * 0.22);
	// Края красно-оранжевые, середина жёлтая, самая горячая часть почти белая.
	vec3 ember = vec3(1.3, 0.05, 0.004);
	vec3 orange = vec3(1.75, 0.42, 0.02);
	vec3 yellow = vec3(2.1, 1.25, 0.28);
	vec3 white = vec3(2.3, 1.95, 1.2);
	vec3 body = mix(mix(ember, orange, smoothstep(0.1, 0.55, core)), yellow, smoothstep(0.5, 0.82, core));
	ALBEDO = mix(body, white, smoothstep(0.82, 1.0, core) * (1.0 - 0.45 * y));
	ALPHA = (0.44 * core + 0.04 * (1.0 - smoothstep(0.3, 0.95, abs(x)))) *
		smoothstep(0.0, 0.16, y) * (1.0 - smoothstep(0.68, 1.0, y)) *
		smoothstep(0.0, 0.10, age) * (1.0 - smoothstep(0.42, 1.0, age)) *
		(1.0 - smoothstep(0.4, 0.5, abs(UV.x - 0.5)));
}
