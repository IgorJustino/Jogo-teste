// A ponte de corda pronta: balança de leve e afunda onde alguém pisa. As pontas ficam presas.
shader_type spatial;
render_mode cull_disabled;

uniform float comprimento = 8.0;
// Onde está quem atravessa, em blocos a partir da primeira ponta.
uniform float pisando[8];
uniform int quantos = 0;
uniform float afunda = 0.16;

void vertex() {
	float preso = clamp(sin(PI * clamp(VERTEX.x / comprimento, 0.0, 1.0)), 0.0, 1.0);
	// O mais forte de cada ponto, e não a soma: a mesma conta de VisualPontes.Ajustar, para os pés não saírem da tábua.
	float peso = 0.0;
	for (int i = 0; i < quantos; i++)
		peso = max(peso, 1.0 - smoothstep(0.0, 3.0, abs(VERTEX.x - pisando[i])));
	VERTEX.y -= peso * afunda * preso;
	VERTEX.z += sin(TIME * 1.3 + VERTEX.x * 0.25) * 0.035 * preso;
}

void fragment() {
	ALBEDO = pow(COLOR.rgb, vec3(2.2));
	ROUGHNESS = 0.95;
}
