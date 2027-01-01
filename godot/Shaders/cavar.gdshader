// Área marcada para cavar: fundo leve com listras, contorno forte na borda da área e uma linha fina entre os blocos.
// UV = lugar na face, de 0 a 1. CUSTOM0 diz quais lados são borda da área: -u, +u, -v, +v.
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_back, shadows_disabled;

varying vec4 bordas;

void vertex() {
	bordas = CUSTOM0;
}

void fragment() {
	vec4 lado = vec4(UV.x, 1.0 - UV.x, UV.y, 1.0 - UV.y);
	float pixel = max(fwidth(UV.x), fwidth(UV.y));
	vec4 perto = 1.0 - smoothstep(vec4(0.075 - pixel), vec4(0.075 + pixel), lado);
	vec4 forte = perto * bordas;
	float contorno = max(max(forte.x, forte.y), max(forte.z, forte.w));
	float grade = 1.0 - smoothstep(0.012, 0.02 + pixel, min(min(lado.x, lado.y), min(lado.z, lado.w)));
	float listra = step(mod(FRAGCOORD.x + FRAGCOORD.y, 9.0), 3.0);
	ALBEDO = mix(COLOR.rgb, vec3(1.0), contorno * 0.25);
	// O alfa do vértice é a força da marca: menor na obra que não está em foco.
	ALPHA = max(max(0.16 + 0.16 * listra, grade * 0.45), contorno * 0.95) * COLOR.a;
}
