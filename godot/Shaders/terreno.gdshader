shader_type spatial;

// Projeta a textura pela posição no mundo: blocos vizinhos emendam sem repetir o desenho.
// UV.x = número da textura, UV.y = brilho calculado na malha.
// Na textura, transparente quer dizer luz própria: é o cristal preso nas juntas da pedra talhada.
uniform sampler2DArray texturas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float escuridao = 0.0;
// Para cada textura, a posição da segunda versão dela, ou a dela mesma se não houver.
uniform int variacao[64];

const float BLOCOS_POR_TEXTURA = 4.0;

varying vec2 plano;
varying flat int camada;
varying flat float parede;

void vertex() {
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	plano = abs(NORMAL.y) > 0.5 ? p.xz : (abs(NORMAL.x) > 0.5 ? vec2(p.z, -p.y) : vec2(p.x, -p.y));
	plano /= BLOCOS_POR_TEXTURA;
	camada = int(UV.x + 0.5);
	parede = round(dot(p, NORMAL)) + NORMAL.x * 31.0 + NORMAL.z * 57.0;
}

float sorteio(vec2 lugar, float muro) {
	return fract(sin(dot(vec3(lugar, muro), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
}

void fragment() {
	// As duas versões têm a mesma borda: trocar a cada 4x4 blocos não deixa emenda.
	int desenho = sorteio(floor(plano) + 0.5, parede) < 0.5 ? camada : variacao[camada];
	vec4 cor = texture(texturas, vec3(plano, float(desenho)));
	// Pouco mais de um terço dos trechos de 2 blocos tem cristal, para o desenho não se repetir pelo muro inteiro.
	vec2 trecho = floor(plano * 2.0);
	float cristal = (1.0 - cor.a) * step(sorteio(trecho, parede), 0.35);
	vec3 junta = vec3(0.112, 0.102, 0.084);
	ALBEDO = mix(cor.rgb, junta, (1.0 - cor.a) - cristal) * UV.y;
	EMISSION = cor.rgb * cristal * mix(0.15, 2.5, escuridao);
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
}
