shader_type sky;
// Небо квартала: ночь → рассвет → пасмурное утро (как dawn-cycle.js). Управляет sky_cycle.gd.
// dawn_s: x — день, y — луна, z — тёплое свечение рассвета, w — солнце сквозь тучи
uniform vec4 dawn_s = vec4(0.0, 1.0, 0.0, 0.0);
uniform vec3 sun_dir = vec3(0.8, -0.1, -0.5);
uniform vec3 moon_dir = vec3(-0.4, 0.36, -0.85);
uniform vec3 fog_tint : source_color = vec3(0.22, 0.31, 0.37);
uniform float brightness = 1.0;
// HDRI Poly Haven (CC0): рассвет (kloppenheim_01_puresky) и пасмурное утро (kloofendal_overcast_puresky)
uniform sampler2D hdri_dawn : filter_linear, repeat_enable;
uniform sampler2D hdri_day : filter_linear, repeat_enable;
uniform float hdri_mix = 0.0;     // 0 — процедурное небо, 1 — HDRI
uniform float hdri_day_w = 0.0;   // 0 — рассвет, 1 — утро
uniform float hdri_energy = 1.0;
uniform float hdri_yaw = 0.0;
float h1(vec2 p) { return fract(sin(dot(p, vec2(43.11, 77.41))) * 458.341); }
float n2(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h1(i), h1(i + vec2(1, 0)), f.x), mix(h1(i + vec2(0, 1)), h1(i + 1.0), f.x), f.y); }
vec3 lin(vec3 c) { return pow(c, vec3(2.2)); }
void sky() {
	vec3 n = normalize(EYEDIR);
	float day = dawn_s.x;
	float h = max(n.y, 0.0);
	float horizon = 1.0 - smoothstep(0.0, 0.5, h);
	vec3 air = mix(mix(vec3(0.036, 0.076, 0.146), vec3(0.47, 0.53, 0.60), day), mix(vec3(0.24, 0.345, 0.45), vec3(0.76, 0.77, 0.77), day), horizon);
	vec2 uv = n.xz / (h + 0.09) * 1.25 + vec2(TIME * 0.006, TIME * 0.002);
	float a = 0.0, w = 0.54; vec2 q = uv;
	for (int i = 0; i < 6; i++) { a += n2(q) * w; q = mat2(vec2(1.65, 1.25), vec2(-1.25, 1.65)) * q; w *= 0.51; }
	float cover = mix(0.55, 1.0, smoothstep(0.38, 0.72, a)) * smoothstep(-0.02, 0.1, n.y);
	float shade = smoothstep(0.35, 0.85, a);
	float rim = smoothstep(0.55, 0.75, a) - smoothstep(0.75, 0.95, a);
	vec3 cloud = mix(mix(vec3(0.037, 0.063, 0.107), vec3(0.44, 0.47, 0.51), day), mix(vec3(0.21, 0.31, 0.425), vec3(0.80, 0.81, 0.82), day), shade);
	vec3 col = mix(air, cloud, cover);
	// луна
	float md = max(0.0, dot(n, normalize(moon_dir)));
	col += vec3(0.86, 0.94, 1.0) * dawn_s.y * (smoothstep(0.9993, 0.9996, md) * (1.0 - 0.85 * cover) * 3.0 + pow(md, 60.0) * 0.25 * (1.0 - 0.5 * cover));
	// солнце за тучами
	float sd = max(0.0, dot(n, normalize(sun_dir)));
	vec3 warm = vec3(1.0, 0.56, 0.32);
	float halo = pow(sd, 5.0) * 0.45 + pow(sd, 40.0) * 0.8;
	col += warm * dawn_s.z * (halo * (1.0 - 0.55 * cover) + pow(sd, 3.0) * cover * (0.22 + 0.9 * rim + 0.25 * (1.0 - shade)));
	col += warm * dawn_s.z * 0.22 * horizon * pow(sd * 0.5 + 0.5, 3.0);
	col += vec3(1.0, 0.93, 0.84) * dawn_s.w * (pow(sd, 12.0) * 0.32 * (1.0 - 0.6 * cover) + pow(sd, 4.0) * 0.06);
	vec3 mist = fog_tint + vec3(0.18, 0.077, 0.023) * (1.0 + 2.6 * dawn_s.z) * pow(sd * 0.5 + 0.5, 4.0) * 0.4;
	col = mix(col, mist, 1.0 - smoothstep(-0.05, 0.12, n.y));
	vec3 outc = lin(col) * brightness;
	if (hdri_mix > 0.001) {
		float az = atan(n.x, -n.z) + hdri_yaw;
		vec2 uv = vec2(fract(az / 6.2831853 + 0.5), acos(clamp(n.y, -1.0, 1.0)) / 3.14159265);
		vec3 hd = min(mix(texture(hdri_dawn, uv).rgb, texture(hdri_day, uv).rgb, hdri_day_w) * hdri_energy, vec3(6.0));
		hd = mix(hd, lin(mist), 1.0 - smoothstep(-0.02, 0.1, n.y));
		outc = mix(outc, hd, hdri_mix);
	}
	COLOR = outc;
}
