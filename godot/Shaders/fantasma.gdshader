// Fantasma de obra: face translúcida com listras diagonais e contorno forte nas arestas dos blocos.
// As arestas vêm da grade do mundo (cada bloco ocupa de um número inteiro ao próximo), então servem para
// caixas um pouco maiores ou menores que a célula, de um bloco ou de vários.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 cor : source_color = vec4(0.15, 0.8, 1.0, 0.45);
// 1 usa a cor de cada cópia, que é a do setor da obra, no lugar da cor única.
uniform float por_copia = 0.0;
// Até que distância da grade conta como aresta, em blocos. Cobre caixas até 0,04 fora da célula.
uniform float largura = 0.065;

varying vec3 mundo;

void vertex() {
	mundo = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 tom = mix(cor.rgb, COLOR.rgb, por_copia);
	vec3 d = abs(mundo - round(mundo));
	vec3 suave = fwidth(mundo);
	vec3 perto = 1.0 - smoothstep(vec3(largura) - suave, vec3(largura) + suave, d);
	// Na face, um eixo já está na grade; perto de outro, é aresta.
	float aresta = clamp(perto.x + perto.y + perto.z - 1.0, 0.0, 1.0);
	float listra = smoothstep(0.45, 0.55, abs(fract((mundo.x + mundo.y + mundo.z) * 2.5) - 0.5) * 2.0);
	ALBEDO = mix(tom * mix(0.85, 1.0, listra), mix(tom, vec3(1.0), 0.15), aresta);
	ALPHA = mix(cor.a * mix(0.65, 1.0, listra), 0.95, aresta);
}
