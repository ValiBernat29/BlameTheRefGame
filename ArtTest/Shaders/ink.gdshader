shader_type canvas_item;
// Redraws the hidden data picture as pen, marker and chalk.
uniform sampler2D data : filter_nearest, repeat_disable;
uniform sampler2D under : hint_screen_texture, filter_linear, repeat_disable;
uniform vec4 colours[40];
uniform vec2 anchors[16];
uniform vec2 pixels = vec2(1280.0, 720.0);
uniform float redraw = 0.0;
uniform float wobble = 1.0;
uniform float pen = 1.0;
uniform float closeness = 1.0; // Thinner lines when everybody is small.
uniform float pale = 1.0;
uniform float hatching = 1.0;
uniform float slip = 1.0;
uniform float grain = 1.0;
uniform float dots = 1.0;
uniform float body_fixed = 1.0;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}
// Colour number, player * 13 + limb, and flag * 48 + shade. All zero where there is nothing.
ivec3 look(vec2 px) {
	ivec3 raw = ivec3(textureLod(data, px / pixels, 0.0).rgb * 255.0 + 0.5);
	return raw.r < 30 ? ivec3(0) : ivec3((raw.r - 56) / 8, raw.g - 60, raw.b - 16);
}
int flag_of(ivec3 d) { return d.b / 48; }
bool solid(ivec3 d) { return flag_of(d) == 1; }

vec2 drift(vec2 px, float unit, float seed) {
	vec2 q = px / (unit * 26.0) + seed * 13.7 + redraw * 3.1;
	return (vec2(noise(q), noise(q + 51.0)) - 0.5) * unit;
}

// 1 on a pen line: where one body part, colour or player meets another.
float line_at(vec2 px, float radius) {
	ivec3 here = look(px);
	float hits = 0.0;
	for (int i = 0; i < 4; i++) {
		float a = float(i) * PI / 4.0;
		vec2 o = vec2(cos(a), sin(a)) * radius;
		ivec3 x = look(px + o), y = look(px - o);
		bool inside = solid(x) || solid(y);
		// Eyes and mouths are painted on the head without a line of their own.
		if (inside && (x.g != y.g || (x.r != y.r && x.g % 13 != 3))) hits = 1.0;
	}
	return hits;
}

float stroke(vec2 q, float angle, float gap, float width) {
	vec2 d = vec2(cos(angle), sin(angle));
	float along = dot(q, d), across = dot(q, vec2(-d.y, d.x));
	across += (noise(vec2(along * 0.06, floor(across / gap)) + redraw) - 0.5) * gap * 0.5;
	float row = floor(across / gap);
	float cut = step(0.16, fract(along / (gap * 9.0) + hash(vec2(row, 2.0))));
	return step(abs(fract(across / gap) - 0.5), width * 0.5) * cut;
}

void fragment() {
	float unit = pixels.y / 720.0;
	vec2 px = UV * pixels;
	vec3 colour = texture(under, SCREEN_UV).rgb;
	vec2 wob = drift(px, unit * 4.5 * wobble * closeness, 0.0);
	vec2 wob2 = drift(px, unit * 6.5 * wobble * closeness, 4.0);
	vec3 ink = colours[1].rgb, paper = colours[2].rgb;

	ivec3 fill = look(px + wob * 0.6 + vec2(1.6, 1.1) * unit * slip + drift(px * 0.5, unit * 3.0 * slip, 9.0));
	ivec3 here = look(px + wob);
	int flag = flag_of(here);

	// Shadows and ghosts lie on the pitch.
	if (flag == 3) {
		float h = stroke(px - anchors[here.g / 13], -0.45, 5.6 * unit, 0.62);
		colour = mix(colour, ink, h * 0.78);
	}
	float near_solid = 0.0, near_dotted = 0.0, near_ghost = 0.0;
	for (int i = 0; i < 12; i++) {
		float a = float(i) * TAU / 12.0;
		vec2 o = vec2(cos(a), sin(a));
		ivec3 d = look(px + wob + o * unit * 4.4 * pale * closeness);
		if (solid(d)) near_solid = 1.0;
		ivec3 e = look(px + wob + o * unit * 2.2);
		if (flag_of(e) == 2) near_dotted = 1.0;
		if (flag_of(e) == 4) near_ghost = 1.0;
	}
	if (near_ghost > 0.5 && flag != 4 && flag != 1) colour = mix(colour, paper, 0.4 * step(0.35, noise(px / unit * 0.5)));

	// Players the referee can't see: a dotted guess with a broken outline.
	if (flag == 2) {
		vec2 q = px - anchors[here.g / 13];
		float size = 6.2 * unit * mix(0.6, 1.0, closeness * closeness);
		vec2 cell = mat2(vec2(0.707, 0.707), vec2(-0.707, 0.707)) * q / size;
		float r = length(fract(cell) - 0.5);
		vec3 kit = colours[here.r].rgb;
		colour = mix(colour * 0.55, mix(kit, paper, 0.25), step(r, 0.33 * dots));
	} else if (near_dotted > 0.5 && !solid(here)) {
		colour = mix(colour, paper, step(0.42, noise(px / unit * 0.09 + redraw * 0.7)) * 0.9);
	}

	// The pale cut-out edge.
	if (near_solid > 0.5 && pale > 0.05) colour = mix(colour, paper, 0.95);

	// Marker colour, in flat bands, not quite inside the lines.
	if (solid(fill)) {
		vec3 flat_colour = colours[fill.r].rgb;
		float light = float(fill.b % 48) / 30.0;
		vec2 q = mix(px, px - anchors[fill.g / 13], body_fixed);
		bool dark = dot(flat_colour, vec3(0.33)) < 0.22;
		float marker = noise(vec2(dot(q, vec2(0.8, 0.6)) / unit * 0.35, dot(q, vec2(-0.6, 0.8)) / unit * 0.03));
		flat_colour *= 0.94 + marker * 0.1;
		if (light < 0.42) flat_colour *= dark ? 1.0 : 0.82;
		if (light > 0.86 && !dark) flat_colour = mix(flat_colour, paper, 0.16);
		colour = flat_colour;
		if (dark) {
			// Black kit is drawn with pale strokes instead.
			if (light > 0.38) colour = mix(colour, vec3(0.62, 0.58, 0.62), stroke(q, 1.15, 5.6 * unit, 0.26) * 0.75 * hatching);
		} else {
			if (light < 0.50) colour = mix(colour, ink, stroke(q, 0.95, 5.4 * unit, 0.30) * 0.85 * hatching);
			if (light < 0.30) colour = mix(colour, ink, stroke(q, -0.6, 5.8 * unit, 0.28) * 0.8 * hatching);
		}
	}

	// Two loose passes of the pen.
	float thick = unit * 1.25 * pen * closeness * (0.65 + 0.7 * noise(px / unit * 0.03));
	float drawn = max(line_at(px + wob, thick), line_at(px + wob2, thick * 0.6) * step(0.4, noise(px / unit * 0.035 + 8.0)));
	colour = mix(colour, ink, drawn * min(1.0, pen * 2.0));

	// Paper.
	float fibre = noise(px / unit * 0.9) * 0.5 + noise(px / unit * vec2(0.25, 1.6)) * 0.5;
	colour *= 1.0 + (fibre - 0.5) * 0.2 * grain;
	COLOR = vec4(colour, 1.0);
}
