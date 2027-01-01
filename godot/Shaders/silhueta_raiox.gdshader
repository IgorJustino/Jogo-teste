// O pedaço da obra escondido atrás do terreno ou de outro bloco, bem fraco.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_inverted, cull_back, shadows_disabled;

uniform vec4 cor : source_color = vec4(0.1, 0.75, 1.0, 0.16);

void fragment() {
	ALBEDO = cor.rgb;
	ALPHA = cor.a * 0.75;
}
