// Bolinha de puxar, com uma seta de pontas redondas que aponta para onde ela vai. O desenho é por distância, então fica liso em qualquer tamanho.
// INSTANCE_CUSTOM.xyz é o rumo no mundo; COLOR, a cor da bolinha.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, shadows_disabled;

varying flat vec2 rumo;

void vertex() {
	float lado = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * lado, INV_VIEW_MATRIX[1] * lado, INV_VIEW_MATRIX[2] * lado, MODEL_MATRIX[3]);
	vec2 na_tela = (VIEW_MATRIX * vec4(INSTANCE_CUSTOM.xyz, 0.0)).xy;
	rumo = na_tela / max(length(na_tela), 0.001);
}

float tracinho(vec2 p, vec2 a, vec2 b) {
	vec2 pa = p - a, ba = b - a;
	return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0));
}

void fragment() {
	vec2 p = (UV - 0.5) * vec2(2.0, -2.0);
	float raio = length(p);
	float borda = fwidth(raio);
	// A seta deitada no rumo: x para a frente, y para o lado.
	vec2 q = vec2(dot(p, rumo), abs(p.x * rumo.y - p.y * rumo.x));
	float seta = tracinho(q, vec2(0.36, 0.0), vec2(-0.16, 0.46)) - 0.11;
	vec3 escuro = vec3(0.045, 0.028, 0.012);
	vec3 cor = COLOR.rgb * (1.0 + 0.10 * p.y);
	cor = mix(escuro, cor, smoothstep(0.86 + borda, 0.86 - borda, raio));
	ALBEDO = mix(cor, escuro, smoothstep(borda, -borda, seta));
	ALPHA = smoothstep(1.0, 1.0 - borda * 2.0, raio);
}
