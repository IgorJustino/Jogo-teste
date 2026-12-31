shader_type spatial;
// Capim e samambaia: folhas de uma face só, que recebem a mesma luz nos dois lados. Nada aqui se mexe com o vento.
// As contas ficam no vértice, porque são milhares de moitas na tela.
render_mode cull_disabled, specular_disabled;

void vertex() {
	// A cor foi gravada como se vê na tela.
	COLOR.rgb = pow(COLOR.rgb, vec3(2.2));
	// As espigas estão em todas as moitas, na metade de cima da imagem, e somem em três de cada cinco.
	// Assim o capim inteiro é um desenho só, e cada região do mapa vai de uma vez para a placa de vídeo.
	if (UV.y < 0.5) {
		vec2 bloco = floor(MODEL_MATRIX[3].xz);
		if (fract(sin(dot(bloco, vec2(12.9898, 78.233))) * 43758.5453) > 0.4) VERTEX = vec3(0.0);
	}
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ROUGHNESS = 1.0;
	// A engine vira a luz do avesso, e metade das folhas ficaria escura.
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
}
