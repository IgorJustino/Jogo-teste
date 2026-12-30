// Metal derretido atrás das janelas da fundição. A imagem dá o claro e o escuro; as cores vêm do minério que está lá dentro.
shader_type spatial;

uniform sampler2D imagem : source_color, filter_linear_mipmap;
uniform vec3 escuro : source_color = vec3(0.1, 0.15, 0.2);
uniform vec3 meio : source_color = vec3(0.3, 0.35, 0.4);
uniform vec3 claro : source_color = vec3(0.6, 0.65, 0.7);
// De 0, frio, a 1, derretendo.
uniform float calor = 0.0;

void fragment() {
	float luz = dot(texture(imagem, UV).rgb, vec3(0.3, 0.55, 0.15));
	// O brilho passeia devagar, e a imagem fica parada: assim nada escapa para a peça vizinha.
	vec3 p = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float onda = sin(p.x * 5.0 + TIME * 0.9 + sin(p.y * 6.0 - TIME * 0.7)) * 0.5 + sin(p.y * 9.0 - TIME * 1.1 + p.x * 3.0) * 0.5;
	float t = clamp(luz * 2.2 + onda * 0.16 * calor, 0.0, 1.0);
	vec3 cor = t < 0.5 ? mix(escuro, meio, t * 2.0) : mix(meio, claro, t * 2.0 - 1.0);
	ALBEDO = cor * mix(0.45, 1.0, calor);
	ROUGHNESS = 0.35;
	EMISSION = cor * 0.7 * calor;
}
