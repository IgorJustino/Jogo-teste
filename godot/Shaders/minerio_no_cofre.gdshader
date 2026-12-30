// O minério atrás das grades do estoque: sobe e desce com a quantidade, e as pedras com veio tomam a cor do metal.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D imagem : source_color, filter_linear_mipmap;
uniform vec3 veio : source_color = vec3(0.66, 0.38, 0.24);
// Altura até onde há minério, nas medidas do arquivo.
uniform float nivel = 0.0;

varying float altura;

void vertex() {
	altura = VERTEX.y;
}

void fragment() {
	vec3 cor = texture(imagem, UV).rgb;
	// O topo do monte não é reto.
	float torto = sin(UV.x * 90.0) * 0.05 + sin(UV.x * 37.0) * 0.06;
	if (altura > nivel + torto) discard;
	float mais = max(cor.r, max(cor.g, cor.b));
	float viva = mais > 0.001 ? (mais - min(cor.r, min(cor.g, cor.b))) / mais : 0.0;
	ALBEDO = mix(cor, veio * mais * 1.6, smoothstep(0.25, 0.5, viva));
	ROUGHNESS = 0.95;
}
