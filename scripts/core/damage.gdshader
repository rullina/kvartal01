shader_type canvas_item;
render_mode unshaded;
uniform sampler2D view : hint_screen_texture, repeat_disable, filter_nearest;
uniform float hit;
uniform float critical;
uniform float pulse;
uniform vec3 tint_dark = vec3(0.37, 0.018, 0.024);
uniform vec3 tint_bright = vec3(0.84, 0.063, 0.053);

void fragment() {
	vec3 scene = textureLod(view, SCREEN_UV, 0.0).rgb;
	float gray = dot(scene, vec3(0.2126, 0.7152, 0.0722));
	scene = mix(scene, vec3(gray), critical * 0.42);
	vec2 q = abs(UV * 2.0 - 1.0);
	float border = max(q.x, q.y);
	float edge = smoothstep(0.66, 1.0, border);
	float corner = smoothstep(0.86, 1.4, length(q));
	float strength = hit * 0.74 + critical * (0.28 + 0.24 * pulse);
	vec3 red = mix(tint_dark, tint_bright, hit);
	float alpha = clamp(strength * (edge + corner * 0.55), 0.0, 0.85);
	COLOR = vec4(mix(scene, red, alpha), 1.0);
}
