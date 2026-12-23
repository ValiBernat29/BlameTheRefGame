shader_type spatial;
render_mode unshaded, shadows_disabled;
uniform float heat = 0.3;
uniform float twist = 3.6;
// How far the swirl has turned. The game adds to it bit by bit, so a change of Heat changes the speed and never the place.
uniform float turned = 0.0;
uniform float redraw = 0.0;
uniform float cone_on = 0.0;
uniform float cone_edges = 1.0;
uniform float big_call = 0.0;
uniform vec2 centre = vec2(0.0, 7.0);
uniform vec2 referee = vec2(0.0, 24.0);
uniform float cone_from = 0.0;
uniform float cone_width = 1.2;
// How far the referee sees along each line of sight, straight from the rules.
uniform float sight[256];
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}
vec3 hex(int c) { return vec3(float((c >> 16) & 255), float((c >> 8) & 255), float(c & 255)) / 255.0; }

float segment(vec2 p, vec2 a, vec2 b) {
	vec2 d = b - a;
	return length(p - a - d * clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0));
}

// How far along the swirl a point is. Cut into bands for colour, and into many more for pen strokes.
float flow(vec2 p, float time) {
	vec2 d = p - centre;
	float r = length(d);
	float turn = twist * exp(-r * 0.075) + time;
	d = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * d;
	vec2 q = d * vec2(0.12, 0.24);
	for (int i = 1; i < 5; i++) {
		float k = float(i);
		q += 0.55 / k * vec2(sin(q.y * k * 1.7 + k * 2.1 + time * 0.6), cos(q.x * k * 1.5 + k * 1.3 - time * 0.5));
	}
	return q.x * 1.7 + q.y * 2.0;
}

void fragment() {
	float time = turned;
	vec2 p = world.xz;
	vec2 shake = (vec2(noise(p * 2.3 + redraw * 7.1), noise(p * 2.3 + 40.0 + redraw * 5.3)) - 0.5) * 0.16;
	float along = flow(p, time);
	float s = 0.5 + 0.5 * sin(along);

	// Seen or not: the rules' answer, with a slightly hand-drawn edge.
	vec2 from = p + shake * 0.6 - referee;
	float away = length(from);
	float angle = mod(atan(from.y, from.x) - cone_from, TAU);
	float across = angle / cone_width;
	bool lit = cone_on > 0.5 && across <= 1.0 && away < sight[int(clamp(across, 0.0, 1.0) * 255.0)];

	// Heat arrives as red swirls that take over, so the colours never turn to mud.
	bool hot = 0.5 + 0.375 * sin(flow(p * 0.8 + 11.0, time * 0.7)) < smoothstep(0.35, 0.85, heat) * 1.02;
	int band = int(clamp(s * 4.0, 0.0, 3.99));
	int cool_seen[4] = {0x12665f, 0x1c8573, 0x2cab8b, 0x52cda0};
	int cool_dark[4] = {0x0a1a2c, 0x0d2136, 0x112a42, 0x16354f};
	int hot_seen[4] = {0x8c1230, 0xc7252f, 0xee4a2e, 0xff8440};
	int hot_dark[4] = {0x1d0a26, 0x2a0e33, 0x3a1240, 0x4a184a};
	vec3 colour = hex(lit ? (hot ? hot_seen[band] : cool_seen[band]) : (hot ? hot_dark[band] : cool_dark[band]));

	// Fine drawn lines that follow the swirl.
	float strokes = abs(fract(along * 5.0 + noise(p * 1.1) * 0.9) - 0.5);
	float broken = smoothstep(0.35, 0.6, noise(p * 0.7 + 9.0));
	colour = mix(colour, lit ? colour * 1.28 + 0.03 : colour * 1.35 + 0.012, (1.0 - smoothstep(0.04, 0.13, strokes)) * broken * 0.6);

	// Chalk.
	vec2 c = p + shake * 0.35;
	if (c.y > 52.5) c = vec2(-c.x, 105.0 - c.y); // Both halves are the same.
	float chalk = segment(c, vec2(-34, 0), vec2(34, 0));
	chalk = min(chalk, min(segment(c, vec2(-34, 0), vec2(-34, 105)), segment(c, vec2(34, 0), vec2(34, 105))));
	chalk = min(chalk, segment(c, vec2(-34, 52.5), vec2(34, 52.5)));
	chalk = min(chalk, abs(length(c - vec2(0, 52.5)) - 0.14));
	if (abs(c.x) < 34.0 && c.y > 0.0) chalk = min(chalk, abs(length(vec2(34.0 - abs(c.x), c.y)) - 1.0));
	chalk = min(chalk, abs(length(c - vec2(0, 52.5)) - 9.15));
	chalk = min(chalk, min(segment(c, vec2(-20.15, 0), vec2(-20.15, 16.5)), segment(c, vec2(20.15, 0), vec2(20.15, 16.5))));
	chalk = min(chalk, segment(c, vec2(-20.15, 16.5), vec2(20.15, 16.5)));
	chalk = min(chalk, min(segment(c, vec2(-9.16, 0), vec2(-9.16, 5.5)), segment(c, vec2(9.16, 0), vec2(9.16, 5.5))));
	chalk = min(chalk, segment(c, vec2(-9.16, 5.5), vec2(9.16, 5.5)));
	if (c.y > 16.5) chalk = min(chalk, abs(length(c - vec2(0, 11)) - 9.15));
	chalk = min(chalk, abs(length(c - vec2(0, 11)) - 0.14));
	float dust = noise(p * 26.0) * 0.55 + 0.5;
	float on_line = (1.0 - smoothstep(0.045, 0.085, chalk)) * dust;
	colour = mix(colour, hex(0xfbf0d6), on_line * (lit ? 0.95 : 0.42));

	// The edges of the cone, in the referee's yellow.
	if (cone_on * cone_edges > 0.5 && cone_width < 6.0 && away < 30.0 && away > 0.7) {
		float edge = min(abs(sin(angle)) * away + (cos(angle) < 0.0 ? 99.0 : 0.0), abs(sin(angle - cone_width)) * away + (cos(angle - cone_width) < 0.0 ? 99.0 : 0.0));
		float dash = step(fract(away * 0.72 + noise(vec2(redraw, 3.0)) * 0.12), 0.68);
		colour = mix(colour, hex(0xffd21a), (1.0 - smoothstep(0.06, 0.11, edge)) * dash);
	}

	if (big_call > 0.0) {
		vec2 d = p + shake - referee;
		float ray = fract(atan(d.y, d.x) / TAU * 13.0 + 0.08 * sin(length(d) * 0.9) + TIME * 0.05);
		int golds[4] = {0xf2a900, 0xffc917, 0xffd84a, 0xffe27a};
		vec3 rays = ray < 0.5 ? hex(0x17131f) : hex(golds[band]);
		if (length(d) < 2.0) rays = hex(0x17131f);
		if (abs(length(d) - 2.0) < 0.09) rays = hex(0xffd21a);
		if (length(d) < big_call * 70.0) colour = rays;
	}
	ALBEDO = colour;
}
