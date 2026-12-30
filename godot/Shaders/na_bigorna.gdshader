// Peça na bigorna: só aparece a parte já feita, e o que acabou de ser batido ainda está em brasa.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D imagem : source_color, hint_default_white, filter_linear_mipmap;
// De onde a onde a peça vai, ao comprido (X), e quanto dela está pronto.
uniform float de = -0.5;
uniform float ate = 0.5;
uniform float feito = 0.0;
// 1 na forja; 0 na bancada de madeira, onde se trabalha a frio.
uniform float calor = 1.0;

varying float x;

void vertex() {
	x = VERTEX.x;
}

void fragment() {
	float corte = mix(de, ate, feito);
	if (x > corte) {
		discard;
	}
	ALBEDO = texture(imagem, UV).rgb * COLOR.rgb;
	ROUGHNESS = 0.6;
	METALLIC = 0.15;
	float brasa = smoothstep(corte - 0.35, corte, x);
	EMISSION = mix(vec3(0.7, 0.05, 0.0), vec3(1.0, 0.45, 0.08), brasa) * brasa * 1.3 * calor;
}
