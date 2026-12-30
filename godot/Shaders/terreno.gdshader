shader_type spatial;

// Projeta a textura pela posição no mundo: blocos vizinhos emendam sem repetir o desenho.
// UV.x = número da textura, UV.y = brilho calculado na malha.
// CUSTOM0 = lugar dentro da peça: xy na face, em blocos; z = largura + 8 x altura da face; w = semente da peça.
// Com z em zero a face não tem borda desenhada; a semente continua valendo, e só é zero fora da pedra talhada. Na textura, transparente quer dizer luz própria.
// Com z negativo a face é de uma peça que não é caixa (arco, escada, coluna...): xy é o lugar no plano dela, -z é o tamanho do
// chanfro, e CUSTOM1 a 3 trazem até seis quinas, duas em cada. As contas são as de MalhaPedaco.Quinas.cs.
uniform sampler2DArray texturas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float escuridao = 0.0;
// Para cada textura, a posição da segunda versão dela, ou a dela mesma se não houver.
uniform int variacao[64];

const float BLOCOS_POR_TEXTURA = 4.0;
// Medidas da borda, em blocos: são as mesmas numa pedra de 1 e numa de 2.
const float CHANFRO = 0.07;
// Quanto a largura do chanfro varia ao longo da quina.
const float DESGASTE = 0.018;
// Quanto cada peça puxa para o vermelho ou para o azul.
const float MATIZ = 0.02;
// Quanto a luz contorna o volume.
const float ENVOLVE = 0.3;

varying vec2 plano;
varying flat int camada;
varying flat float parede;
varying vec2 na_face;
varying flat vec2 tamanho;
varying flat float semente;
varying flat vec3 rumo_u;
varying flat vec3 rumo_v;
varying vec3 no_mundo;
varying flat vec4 quinas1;
varying flat vec4 quinas2;
varying flat vec4 quinas3;

void vertex() {
	bool recortada = CUSTOM0.z < 0.0;
	tamanho = recortada ? vec2(CUSTOM0.z) : vec2(mod(CUSTOM0.z, 8.0), floor(CUSTOM0.z / 8.0));
	na_face = CUSTOM0.xy;
	semente = CUSTOM0.w;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	no_mundo = p;
	plano = abs(NORMAL.y) > 0.5 ? p.xz : (abs(NORMAL.x) > 0.5 ? vec2(p.z, -p.y) : vec2(p.x, -p.y));
	plano /= BLOCOS_POR_TEXTURA;
	// Cada pedra mostra um pedaço da imagem, para duas vizinhas não terem as mesmas manchas.
	if (tamanho.x > 0.0) plano += vec2(fract(semente * 37.0), fract(semente * 91.0)) + NORMAL.xz * 0.37;
	// Na peça com curva o pedaço é um só, para as faixas dela emendarem.
	if (recortada) plano += vec2(fract(semente * 37.0), fract(semente * 91.0));
	// Para onde a imagem cresce no mundo, na mesma escolha de eixos acima.
	rumo_u = abs(NORMAL.y) > 0.5 || abs(NORMAL.x) <= 0.5 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 0.0, 1.0);
	rumo_v = abs(NORMAL.y) > 0.5 ? vec3(0.0, 0.0, 1.0) : vec3(0.0, -1.0, 0.0);
	if (recortada) {
		rumo_u = normalize(abs(NORMAL.y) > 0.9 ? cross(NORMAL, vec3(0.0, 0.0, 1.0)) : cross(vec3(0.0, 1.0, 0.0), NORMAL));
		rumo_v = cross(NORMAL, rumo_u);
	}
	quinas1 = recortada ? CUSTOM1 : vec4(0.0);
	quinas2 = recortada ? CUSTOM2 : vec4(0.0);
	quinas3 = recortada ? CUSTOM3 : vec4(0.0);
	camada = int(UV.x + 0.5);
	parede = round(dot(p, NORMAL)) + NORMAL.x * 31.0 + NORMAL.z * 57.0;
}

float sorteio(vec2 lugar, float muro) {
	return fract(sin(dot(vec3(lugar, muro), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
}

vec2 desempacotar(float numero) {
	float n = abs(numero) - 1.0, x = floor(n / 4096.0);
	return vec2(x, n - x * 4096.0) / 1024.0;
}

// Guarda as duas quinas mais próximas: x é a distância; yz, o lado de fora; w, a inclinação do chanfro.
// A segunda só conta se vier de outro lado: duas faixas da mesma curva não fazem um canto.
void medir_quina(vec2 lugar, vec2 pontas, inout vec4 perto1, inout vec4 perto2) {
	if (pontas.x == 0.0) return;
	vec2 a = desempacotar(pontas.x), ab = desempacotar(pontas.y) - a, daqui = lugar - a;
	vec2 fora = vec2(ab.y, -ab.x) / length(ab);
	// Do lado de fora da quina já não é esta pedra: é o degrau seguinte, por exemplo.
	if (dot(daqui, fora) > 0.004) return;
	float distancia = length(daqui - ab * clamp(dot(daqui, ab) / dot(ab, ab), 0.0, 1.0));
	float inclinacao = pontas.x > 0.0 ? (pontas.y > 0.0 ? 1.0 : 0.577) : (pontas.y > 0.0 ? 0.414 : 1.6);
	vec4 esta = vec4(distancia, fora, inclinacao);
	if (distancia < perto1.x) {
		if (abs(dot(fora, perto1.yz)) < 0.7) perto2 = perto1;
		perto1 = esta;
	} else if (distancia < perto2.x && abs(dot(fora, perto1.yz)) < 0.7) perto2 = esta;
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
	// Umas pedras um pouco mais quentes, outras mais frias. A potência é porque aqui a cor é linear.
	float matiz = semente > 0.0 ? (fract(semente * 53.0) * 2.0 - 1.0) * MATIZ : 0.0;
	ALBEDO *= pow(vec3(1.0 + matiz, 1.0, 1.0 - matiz), vec3(2.2));
	EMISSION = cor.rgb * cristal * mix(0.15, 2.5, escuridao);
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
	if (tamanho.x != 0.0) {
		// Tudo aqui sai da posição no mundo: as faces que dividem uma quina ou um canto fazem a mesma conta e combinam.
		// De longe o traço fica menor que um pixel: some aos poucos, para não cintilar.
		float pixel = max(length(dFdx(na_face)), length(dFdy(na_face)));
		float perto = 1.0 - smoothstep(0.04, 0.14, pixel);
		// A quina gasta: o chanfro engorda e afina ao longo dela.
		float onda = 0.6 * sin(dot(no_mundo, vec3(5.3, 6.7, 5.9)) + semente * 40.0) + 0.4 * sin(dot(no_mundo, vec3(13.1, -11.3, 12.7)) + semente * 70.0);
		float escala = tamanho.x < 0.0 ? -tamanho.x : 1.0;
		float largura = (CHANFRO + DESGASTE * onda) * escala;
		// Distância até a quina e até o canto, e para onde pendem o chanfro e a lasca.
		float borda, ate_o_canto, corte = 0.1;
		vec2 pende, pende_no_canto;
		if (tamanho.x > 0.0) {
			vec2 ate = min(na_face, tamanho - na_face), fora = sign(na_face - tamanho * 0.5);
			borda = min(ate.x, ate.y);
			ate_o_canto = ate.x + ate.y;
			pende = ate.x < ate.y ? vec2(fora.x, 0.0) : vec2(0.0, fora.y);
			pende_no_canto = fora;
			// Cada canto perde uma lasca em plano inclinado, quase sempre pequena.
			vec2 ate_canto = step(tamanho * 0.5, na_face) * tamanho - na_face;
			vec3 canto = floor(no_mundo + rumo_u * ate_canto.x + rumo_v * ate_canto.y + 0.5);
			float sorte = fract(sin(dot(canto, vec3(12.9898, 78.233, 37.719)) + semente * 31.0) * 43758.5453);
			if (sorte >= 0.6) corte = mix(0.13, 0.25, (sorte - 0.6) * 2.5);
		} else {
			vec4 perto1 = vec4(9.0, 0.0, 0.0, 0.0), perto2 = perto1;
			medir_quina(na_face, quinas1.xy, perto1, perto2);
			medir_quina(na_face, quinas1.zw, perto1, perto2);
			medir_quina(na_face, quinas2.xy, perto1, perto2);
			medir_quina(na_face, quinas2.zw, perto1, perto2);
			medir_quina(na_face, quinas3.xy, perto1, perto2);
			medir_quina(na_face, quinas3.zw, perto1, perto2);
			borda = perto1.x;
			ate_o_canto = perto1.x + perto2.x;
			pende = perto1.yz * perto1.w;
			pende_no_canto = pende + perto2.yz * perto2.w;
		}
		corte = (corte + DESGASTE * onda) * escala;
		float chanfro = 1.0 - smoothstep(largura - 0.006, largura + 0.006 + pixel, borda);
		float lasca = 1.0 - smoothstep(corte - 0.006, corte + 0.006 + pixel, ate_o_canto);
		float sombra = 1.0 - smoothstep(0.012, 0.03 + pixel, borda);
		float fio = max(0.0, 1.0 - abs(borda - largura) / (0.013 + pixel)) * perto * (1.0 - lasca);
		// Os tons foram medidos na imagem final; aqui a cor é linear, daí a potência.
		ALBEDO *= pow((1.0 - 0.08 * sombra + 0.05 * fio) * (1.0 - 0.14 * lasca), 2.2);
		// 45 graus: na quina reta a normal anda tanto para o lado quanto para a frente; no canto, igual para os três.
		vec2 rampa = mix(pende * chanfro, pende_no_canto, lasca) * perto;
		NORMAL = normalize(NORMAL + mat3(VIEW_MATRIX) * (rumo_u * rampa.x + rumo_v * rampa.y));
		SPECULAR = 0.1;
	}
}

// A luz passa um pouco da linha onde a face deixaria de recebê-la, e a virada do claro para o escuro fica macia.
// O reflexo direto fica de fora: com esta rugosidade ele quase não aparece.
void light() {
	float difuso = max((dot(NORMAL, LIGHT) + ENVOLVE) / (1.0 + ENVOLVE), 0.0);
	DIFFUSE_LIGHT += difuso * ATTENUATION * LIGHT_COLOR / PI;
}
