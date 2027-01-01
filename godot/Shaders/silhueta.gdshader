// Passada de cor da silhueta de obra: azul liso, sem listras, igual em qualquer luz.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded, shadows_disabled;

uniform vec4 cor : source_color = vec4(0.13, 0.77, 1.0, 0.7);

void fragment() {
	// A cor dos vértices do modelo vira só claro e escuro, para as partes continuarem legíveis.
	float luz = dot(COLOR.rgb, vec3(0.299, 0.587, 0.114));
	vec3 rumo = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	// O topo é mais claro que os lados, para a forma aparecer sem depender do sol.
	float lado = 0.45 + 0.6 * max(rumo.y, 0.0) + 0.28 * abs(rumo.x);
	float borda = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = cor.rgb * lado * (0.8 + 0.25 * luz) + vec3(0.1, 0.25, 0.35) * borda;
	ALPHA = clamp(cor.a + borda * 0.2, 0.0, 0.96);
}
