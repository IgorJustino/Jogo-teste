shader_type spatial;
render_mode cull_disabled, shadows_disabled;

// Um texel por coluna do mapa: altura da superfície e profundidade. Zero de profundidade: seco.
uniform sampler2D colunas : filter_nearest, repeat_disable;
uniform vec4 rasa : source_color = vec4(0.36, 0.55, 0.55, 0.62);
uniform vec4 funda : source_color = vec4(0.16, 0.32, 0.37, 0.9);

uniform float corte = 1000.0;

varying float profundidade;
varying vec2 lugar;

vec2 coluna(ivec2 c) {
	return texelFetch(colunas, clamp(c, ivec2(0), textureSize(colunas, 0) - 1), 0).rg;
}

void vertex() {
	// UV2 diz de qual coluna do pedaço é o vértice; os quatro cantos são só dela.
	ivec2 dona = ivec2(round(UV2)) + ivec2(round(NODE_POSITION_WORLD.xz));
	vec2 propria = coluna(dona);
	if (propria.y < 0.03 || propria.x > corte + 0.5) {
		VERTEX = vec3(0.0, -100.0, 0.0);
	} else {
		// Cada canto usa a média das colunas molhadas em volta, para a superfície ficar contínua.
		ivec2 canto = ivec2(round(VERTEX.xz + NODE_POSITION_WORLD.xz));
		vec2 soma = vec2(0.0);
		float fundo = 0.0;
		for (int dz = -1; dz <= 0; dz++) {
			for (int dx = -1; dx <= 0; dx++) {
				vec2 c = coluna(canto + ivec2(dx, dz));
				if (c.y >= 0.03) {
					soma += vec2(c.x, 1.0);
					fundo += c.y;
				}
			}
		}
		VERTEX.y = soma.x / soma.y;
		profundidade = fundo / soma.y;
	}
	lugar = VERTEX.xz + NODE_POSITION_WORLD.xz;
}

void fragment() {
	vec4 cor = mix(rasa, funda, smoothstep(0.1, 2.5, profundidade));
	// Ondinhas que descem o rio.
	float t = TIME;
	vec2 onda = vec2(
		sin(lugar.x * 2.1 + lugar.y * 0.9 - t * 1.1) + 0.6 * sin(lugar.x * 4.7 - lugar.y * 2.3 + t * 1.7),
		cos(lugar.y * 1.7 - t * 1.6) + 0.6 * cos(lugar.y * 3.9 + lugar.x * 1.9 - t * 2.3));
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(onda.x * 0.035, 1.0, onda.y * 0.035)), 0.0)).xyz);
	ALBEDO = cor.rgb;
	ALPHA = cor.a;
	ROUGHNESS = 0.14;
}
