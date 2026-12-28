shader_type spatial;

// Projeta a textura pela posição no mundo: blocos vizinhos emendam sem repetir o desenho.
// UV.x = número da textura, UV.y = brilho calculado na malha.
uniform sampler2DArray texturas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

const float BLOCOS_POR_TEXTURA = 4.0;

varying vec2 plano;
varying flat int camada;

void vertex() {
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	plano = abs(NORMAL.y) > 0.5 ? p.xz : (abs(NORMAL.x) > 0.5 ? vec2(p.z, -p.y) : vec2(p.x, -p.y));
	plano /= BLOCOS_POR_TEXTURA;
	camada = int(UV.x + 0.5);
}

void fragment() {
	ALBEDO = texture(texturas, vec3(plano, float(camada))).rgb * UV.y;
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
}
