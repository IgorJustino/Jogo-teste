// Só grava a profundidade da casca da frente, antes da cor: as faces de dentro não se somam.
shader_type spatial;
render_mode unshaded, depth_draw_always, cull_back, shadows_disabled;

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
}
