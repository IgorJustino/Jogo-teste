// Marca redonda sobre o que foi escolhido para cortar, colher ou minerar: a ferramenta no meio e o anel na cor do setor.
// Fica de frente para a câmera e aparece através das folhas.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, shadows_disabled;

uniform sampler2D icone : source_color, filter_linear_mipmap;

void vertex() {
	float lado = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * lado, INV_VIEW_MATRIX[1] * lado, INV_VIEW_MATRIX[2] * lado, MODEL_MATRIX[3]);
}

void fragment() {
	float raio = length(UV - 0.5) * 2.0;
	float borda = fwidth(raio);
	float dentro = 1.0 - smoothstep(0.80 - borda, 0.80 + borda, raio);
	vec4 desenho = texture(icone, (UV - 0.5) * 1.45 + 0.5);
	vec3 meio = mix(vec3(0.024, 0.017, 0.012), desenho.rgb, desenho.a);
	ALBEDO = mix(COLOR.rgb, meio, dentro);
	ALPHA = 1.0 - smoothstep(1.0 - borda * 2.0, 1.0, raio);
}
