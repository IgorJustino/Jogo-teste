// A parte enterrada da área marcada para cavar, bem fraca.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_inverted, cull_back, shadows_disabled;

void fragment() {
	float canto = min(min(UV.x, 1.0 - UV.x), min(UV.y, 1.0 - UV.y));
	ALBEDO = COLOR.rgb;
	ALPHA = (canto < 0.04 ? 0.22 : 0.05) * COLOR.a;
}
