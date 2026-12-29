shader_type spatial;
render_mode unshaded, shadows_disabled, depth_draw_never;

// Rachaduras sobre um bloco danificado. O tom do desenho diz em que ponto do dano cada pedaço aparece.
// INSTANCE_CUSTOM.x = dano, de 0 a 1; .yz = qual dos 16 desenhos.
uniform sampler2D desenho : filter_linear_mipmap_anisotropic, repeat_enable;

varying vec2 plano;
varying flat float dano;
varying vec2 no_bloco;

void vertex() {
	vec3 p = VERTEX + 0.5;
	vec2 face = abs(NORMAL.y) > 0.5 ? p.xz : (abs(NORMAL.x) > 0.5 ? vec2(p.z, 1.0 - p.y) : vec2(p.x, 1.0 - p.y));
	no_bloco = face;
	plano = (clamp(face, 0.01, 0.99) + floor(INSTANCE_CUSTOM.yz)) / 4.0;
	// O primeiro golpe já deixa marca.
	dano = 0.12 + 0.88 * INSTANCE_CUSTOM.x;
}

void fragment() {
	float hora = texture(desenho, plano).r;
	ALBEDO = vec3(0.045, 0.038, 0.03);
	ALPHA = (1.0 - smoothstep(dano - 0.05, dano, hora)) * 0.9;
	// Some antes da quina, que pode ser chanfrada.
	vec2 beira = min(no_bloco, 1.0 - no_bloco);
	ALPHA *= smoothstep(0.02, 0.07, min(beira.x, beira.y));
}
