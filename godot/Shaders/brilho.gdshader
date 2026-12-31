shader_type spatial;
// O que acende: cristais e o vidro das lanternas. A cor do vértice também é a da luz.
render_mode cull_disabled;

uniform float forca = 0.7;

void fragment() {
	// A cor foi gravada como se vê na tela.
	vec3 cor = pow(COLOR.rgb, vec3(2.2));
	ALBEDO = cor;
	EMISSION = cor * forca;
	ROUGHNESS = 0.35;
}
