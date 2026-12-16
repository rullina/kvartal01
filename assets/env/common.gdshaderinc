// Общие функции материалов квартала: шум, мокрость, лужи, круги от капель.
float k_hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float k_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(k_hash(i), k_hash(i + vec2(1, 0)), f.x), mix(k_hash(i + vec2(0, 1)), k_hash(i + vec2(1, 1)), f.x), f.y);
}
float k_fbm(vec2 p) {
	float a = 0.0, w = 0.5;
	for (int i = 0; i < 4; i++) { a += k_noise(p) * w; p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p; w *= 0.5; }
	return a;
}
vec3 k_srgb(vec3 c) { return pow(c, vec3(2.2)); }
// Круги от капель на луже: возвращает наклон нормали (xy).
vec2 k_ripples(vec2 p, float t) {
	vec2 acc = vec2(0.0);
	for (int l = 0; l < 2; l++) {
		vec2 q = p * (2.2 + float(l) * 1.3) + float(l) * 7.31;
		vec2 c = floor(q);
		float h = k_hash(c);
		float ph = fract(t * (0.9 + 0.3 * h) + h * 7.0);
		vec2 o = vec2(k_hash(c + 3.1), k_hash(c + 5.7)) * 0.6 + 0.2;
		vec2 d = fract(q) - o;
		float r = length(d);
		float wave = sin((r - ph * 0.45) * 55.0) * (1.0 - ph) * smoothstep(0.45, 0.0, r) * smoothstep(0.0, 0.05, ph * 0.45 - r + 0.05);
		acc += normalize(d + 1e-4) * wave;
	}
	return acc * 0.35;
}
// Нормаль из карты (GL, возможно сжатая до RG) в мировом пространстве для проекции по оси.
vec3 k_unpack_normal(vec4 t) {
	vec2 xy = t.xy * 2.0 - 1.0;
	return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
}
