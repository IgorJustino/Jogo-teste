shader_type spatial;

// Bloco em queda: usa as mesmas texturas do terreno, mas presas ao bloco, para não escorrerem enquanto ele se move.
// INSTANCE_CUSTOM.x = número da textura, .yz = pedaço da textura que o bloco mostra.
uniform sampler2DArray texturas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

const float BLOCOS_POR_TEXTURA = 4.0;

varying vec2 plano;
varying flat int camada;

void vertex() {
	vec3 p = VERTEX + 0.5;
	plano = abs(NORMAL.y) > 0.5 ? p.xz : (abs(NORMAL.x) > 0.5 ? vec2(p.z, -p.y) : vec2(p.x, -p.y));
	plano = (plano + floor(INSTANCE_CUSTOM.yz)) / BLOCOS_POR_TEXTURA;
	camada = int(INSTANCE_CUSTOM.x + 0.5);
}

void fragment() {
	ALBEDO = texture(texturas, vec3(plano, float(camada))).rgb;
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
}
