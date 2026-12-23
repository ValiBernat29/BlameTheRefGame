shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Not a picture: red is the colour number, green is player * 13 + limb, blue is the flag and
// the shade. ink.gdshader turns this into a drawing. Everything is kept above 60, because the
// Compatibility renderer loses the darkest values.
uniform float colour_number = 1.0;
uniform float part = 0.0;
uniform float flag = 1.0; // 1 seen, 2 unseen, 3 shadow, 4 ghost
uniform float glow = 0.0; // The least light it ever gets.
varying vec3 world_normal;

void vertex() {
	world_normal = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	// Ghosts go behind everybody without moving on screen.
	if (flag > 3.5) view.xyz *= 1.5;
	POSITION = PROJECTION_MATRIX * view;
}

void fragment() {
	vec3 n = length(world_normal) > 0.0001 ? normalize(world_normal) : vec3(0.0, 1.0, 0.0);
	float light = clamp(dot(n, normalize(vec3(-0.55, 0.75, 0.45))) * 0.5 + 0.5, glow, 1.0);
	ALBEDO = vec3(60.0 + colour_number * 8.0, 60.0 + part, 16.0 + flag * 48.0 + floor(light * 30.0)) / 255.0;
}
