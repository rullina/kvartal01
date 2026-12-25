shader_type spatial;
// «Запечённый» луч света: статичная сетка (конус или призма) с аддитивным мягким свечением.
// Ничего не считается по кадрам, кроме одного множителя power (его ставит sky_cycle по времени суток).
// UV.y сетки = путь от источника (0) до конца луча (1). Объёмный туман не нужен, поэтому лучи видны и на
// качестве «Низкое/Среднее», где он выключен.
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, fog_disabled;
uniform vec4 tint : source_color = vec4(0.8, 0.9, 1.0, 1.0);
uniform float power = 1.0;
uniform float alpha : hint_range(0.0, 1.0) = 0.32;       // общая прозрачность луча (чтобы сквозь него читалась сцена)
uniform float density : hint_range(0.0, 2.0) = 0.45;     // плотность объёмного свечения
uniform float edge_pow : hint_range(0.5, 8.0) = 2.6;     // затухание к краям луча (выше — мягче края)
uniform float edge_fade : hint_range(0.0, 0.9) = 0.22;   // плавное обнуление на касательном контуре
uniform float fade_in = 0.10;                            // нарастание у источника
uniform float len_pow = 1.6;                             // затухание к концу
uniform float soft_dist = 2.4;                           // мягкая стыковка с геометрией (земля, стены)
uniform vec2 near_fade = vec2(1.0, 3.6);                 // растворять луч рядом с камерой: внутри луча не должно быть молочной пелены
uniform sampler2D depth_tex : hint_depth_texture, repeat_disable, filter_nearest;
varying float vt;
void vertex() { vt = UV.y; }
void fragment() {
	float f = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float edge = smoothstep(0.0, max(edge_fade, 0.001), f) * pow(f, edge_pow);
	float along = smoothstep(0.0, max(fade_in, 0.001), vt) * pow(max(1.0 - vt, 0.0), len_pow);
	float d = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	float scene_z = -v.z / v.w;
	float soft = clamp((scene_z - (-VERTEX.z)) / max(soft_dist, 0.001), 0.0, 1.0);
	float near = smoothstep(near_fade.x, near_fade.y, length(VERTEX));
	float mask = edge * along * soft * near;
	ALBEDO = tint.rgb * density * power;
	ALPHA = clamp(mask * alpha, 0.0, 1.0);
}
