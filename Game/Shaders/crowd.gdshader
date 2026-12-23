shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Four thousand people, drawn as one sloping sheet. UV is in metres: along the row, and up the steps.
uniform float excite = 0.0;
uniform float heat = 0.4;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
vec3 hex(int c) { return vec3(float((c >> 16) & 255), float((c >> 8) & 255), float(c & 255)) / 255.0; }

void fragment() {
	vec3 night = mix(hex(0x0d2136), hex(0x2a0e33), smoothstep(0.35, 0.8, heat));
	vec2 g = UV / vec2(0.95, 1.15);
	float row = floor(g.y);
	g.x += mod(row, 2.0) * 0.5;
	float h = hash(vec2(floor(g.x), row));
	bool away = mod(floor(g.x / 34.0), 4.0) == 3.0;
	vec3 shirt = h < 0.25 ? hex(0xfbf0d6) : hex(away ? 0x3fb6ff : 0xff5a3c);
	vec3 skin = mix(hex(0x5e3a26), hex(0xf3c9a5), hash(vec2(row, floor(g.x) + 7.0)));
	float dim = 0.34 + 0.22 * excite;
	vec2 p = (fract(g) - 0.5) * vec2(0.95, 1.15);
	p.y -= max(0.0, sin(TIME * (6.0 + 4.0 * h) + h * 40.0)) * excite * 0.28 - 0.08;
	vec3 colour = night * (0.8 + 0.2 * step(0.1, fract(g.y)));
	if (h > 0.08) {
		float body = length((p + vec2(0.0, 0.36)) / vec2(0.34, 0.42));
		float head = length(p - vec2(0.0, 0.14));
		if (body < 1.12) colour = night * 0.45;
		if (body < 0.95) colour = mix(night, shirt, dim);
		if (head < 0.21) colour = night * 0.45;
		if (head < 0.17) colour = mix(night, skin, dim);
	}
	// Too far away to draw one by one.
	float blur = smoothstep(0.25, 0.8, length(fwidth(UV)));
	ALBEDO = mix(colour, mix(night, hex(away ? 0x3fb6ff : 0xff5a3c), dim * 0.4), blur);
}
