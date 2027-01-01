shader_type spatial;
// CORTE é definido por VisualTerreno na visão por camadas: some com o que está acima e pinta de escuro a terra cortada.
#ifdef CORTE
render_mode cull_disabled;
uniform float altura_do_corte = 1000.0;
#endif

// FANTASMA é definido por VisualPecas: a mesma pedra, translúcida e puxada para uma cor, nas obras marcadas e na prévia.
#ifdef FANTASMA
render_mode depth_draw_always;
uniform vec4 tinta : source_color = vec4(1.0);
uniform float quanto_tinge = 0.25;
#endif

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
// Quantas versões cada textura tem. Com três ou mais ela é "solta": pedaços de 2x2 blocos, sorteados, girados e espelhados.
uniform int versoes[64];
// Manchas grandes de tom do chão, já prontas: uma leitura sai bem mais barata que fazer a conta em cada ponto da tela.
uniform sampler2D manchas : filter_linear, repeat_enable;

const float BLOCOS_POR_TEXTURA = 4.0;
// Medidas da borda, em blocos: são as mesmas numa pedra de 1 e numa de 2.
const float CHANFRO = 0.07;
// Quanto a largura do chanfro varia ao longo da quina.
const float DESGASTE = 0.018;
// Quanto cada peça puxa para o vermelho ou para o azul.
const float MATIZ = 0.02;
// Quanto a luz contorna o volume.
const float ENVOLVE = 0.3;
// O passo com que o relevo compara os tons, na imagem: um quadradinho do desenho.
const float PASSO = 1.0 / 48.0;

// Relevo só na luz: o claro da própria textura faz as vezes de altura. A imagem e a forma do bloco não mudam. Zero desliga.
uniform float relevo = 0.45;

varying vec2 plano;
varying flat int camada;
varying flat int primeira_versao;
varying flat int quantas_versoes;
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
	// De 100 em diante é uma face talhada: a imagem não segue o mundo, segue a peça.
	if (camada >= 100) {
		camada -= 100;
		plano = na_face;
	}
	primeira_versao = variacao[camada];
	quantas_versoes = versoes[camada];
	parede = round(dot(p, NORMAL)) + NORMAL.x * 31.0 + NORMAL.z * 57.0;
}

float sorteio(vec2 lugar, float muro) {
	return fract(sin(dot(vec3(lugar, muro), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
}

float claro_de(vec3 cor) {
	return sqrt(dot(cor, vec3(0.299, 0.587, 0.114)));
}

// O chão solto: escolhe um dos quatro quadrantes de uma das versões, numa das oito posições, e pinta manchas grandes por cima.
// Em subida vai o quanto o tom sobe um passo adiante em u e em v, já desfeitos o giro e o espelho do pedaço.
vec4 chao_solto(vec2 lugar, int base, int primeira, int quantas, float muro, bool medir, out vec2 subida) {
	vec2 pedaco = floor(lugar * 2.0), dentro = fract(lugar * 2.0) - 0.5, dx = dFdx(lugar), dy = dFdy(lugar);
	float s = sorteio(pedaco + 0.5, muro), s2 = fract(s * 57.31), s3 = fract(s * 911.7);
	// Um terço é a versão lisa; o resto se divide entre as que têm detalhes.
	int extra = int(s2 * 1.5 * float(quantas - 1));
	int desenho = extra >= quantas - 1 ? base : primeira + extra;
	// O pedaço mede metade da imagem, daí o passo em dobro.
	vec2 em_u = vec2(PASSO * 2.0, 0.0), em_v = vec2(0.0, PASSO * 2.0);
	if (s3 > 0.5) { dentro.x = -dentro.x; dx.x = -dx.x; dy.x = -dy.x; em_u.x = -em_u.x; }
	if (fract(s3 * 4.0) > 0.5) { dentro.y = -dentro.y; dx.y = -dx.y; dy.y = -dy.y; em_v.y = -em_v.y; }
	if (fract(s3 * 16.0) > 0.5) { dentro = dentro.yx; dx = dx.yx; dy = dy.yx; em_u = em_u.yx; em_v = em_v.yx; }
	// Um fio para dentro, para a imagem menor usada de longe não puxar a cor do quadrante ao lado.
	vec2 canto = floor(vec2(fract(s * 23.7), fract(s * 131.3)) * 2.0) * 0.5;
	vec3 aqui = vec3(canto + (dentro * 0.996 + 0.5) * 0.5, float(desenho));
	vec4 cor = textureGrad(texturas, aqui, dx, dy);
	subida = vec2(0.0);
	if (medir) {
		float daqui = claro_de(cor.rgb);
		subida = vec2(claro_de(textureGrad(texturas, aqui + vec3(em_u * 0.5, 0.0), dx, dy).rgb),
			claro_de(textureGrad(texturas, aqui + vec3(em_v * 0.5, 0.0), dx, dy).rgb)) - daqui;
	}
	// As manchas seguem os quadradinhos do desenho: 48 em cada 4 blocos.
	vec2 miudo = (floor(lugar * 48.0) + 0.5) / 48.0;
	float tom = textureLod(manchas, miudo / 16.0 + muro * 0.37, 0.0).r;
	cor.rgb *= mix(vec3(0.72, 0.84, 0.80), vec3(1.22, 1.10, 0.95), tom);
	return cor;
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
#ifdef CORTE
	// O teto bem na altura do corte é a face de baixo de um bloco que sumiu: some com ele, e o túnel abre.
	if (no_mundo.y > altura_do_corte + (FRONT_FACING ? 0.004 : -0.004)) discard;
#endif
	// As duas versões têm a mesma borda: trocar a cada 4x4 blocos não deixa emenda.
	vec4 cor;
	vec2 subida = vec2(0.0);
	// De longe o quadradinho fica menor que um pixel: o relevo some aos poucos, para não cintilar, e deixa de custar.
	float visivel = relevo * (1.0 - smoothstep(PASSO * 0.7, PASSO * 2.0, max(length(dFdx(plano)), length(dFdy(plano)))));
#ifdef FANTASMA
	visivel = 0.0;
#endif
	if (quantas_versoes > 2) cor = chao_solto(plano, camada, primeira_versao, quantas_versoes, parede, visivel > 0.0, subida);
	else {
		vec3 aqui = vec3(plano, float(sorteio(floor(plano) + 0.5, parede) < 0.5 ? camada : primeira_versao));
		cor = texture(texturas, aqui);
		if (visivel > 0.0) {
			vec2 dx = dFdx(plano), dy = dFdy(plano);
			subida = vec2(claro_de(textureGrad(texturas, aqui + vec3(PASSO, 0.0, 0.0), dx, dy).rgb),
				claro_de(textureGrad(texturas, aqui + vec3(0.0, PASSO, 0.0), dx, dy).rgb)) - claro_de(cor.rgb);
		}
	}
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
	// Onde o tom sobe, a face se inclina para o outro lado, como a encosta de uma pedrinha.
	NORMAL = normalize(NORMAL - mat3(VIEW_MATRIX) * (rumo_u * clamp(subida.x, -0.08, 0.08) + rumo_v * clamp(subida.y, -0.08, 0.08)) * visivel * 8.0);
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
#ifdef FANTASMA
	vec4 cor_da_obra = tinta * COLOR;
	float claro = dot(ALBEDO, vec3(0.299, 0.587, 0.114));
	float aba = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = mix(ALBEDO, cor_da_obra.rgb * (0.55 + 1.2 * claro), quanto_tinge);
	ALPHA = clamp(cor_da_obra.a + aba * 0.15, 0.0, 0.96);
	// Na obra marcada a cor vem de dentro: o sol não a deixa branca.
	if (quanto_tinge > 0.5) {
		// O topo é mais claro que os lados, para os blocos não virarem uma mancha só.
		vec3 rumo = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
		EMISSION = ALBEDO * (0.5 + 0.55 * max(rumo.y, 0.0) + 0.3 * abs(rumo.x)) + vec3(0.05, 0.12, 0.2) * aba;
		ALBEDO = vec3(0.0);
		SPECULAR = 0.0;
	} else {
		EMISSION = ALBEDO * 0.25;
	}
#endif
#ifdef CORTE
	if (!FRONT_FACING) {
		// Ver uma face por trás é olhar por dentro da terra: aqui o corte passou por um bloco cheio. O desenho é o do plano do corte.
		vec3 olho = INV_VIEW_MATRIX[3].xyz, rumo = no_mundo - olho;
		vec2 lugar = (olho + rumo * ((altura_do_corte - olho.y) / min(rumo.y, -0.001))).xz;
		vec2 ate = abs(fract(lugar) - 0.5), fio = fwidth(lugar);
		float longe = smoothstep(0.12, 0.35, max(fio.x, fio.y));
		vec2 risco = smoothstep(vec2(0.47) - fio, vec2(0.47) + fio, ate);
		vec2 miudo = floor(lugar * 6.0);
		float grao = fract(sin(dot(miudo, vec2(12.9898, 78.233))) * 43758.5453);
		vec3 tom = vec3(0.034, 0.027, 0.024) * mix(1.0 + 0.25 * (grao - 0.5), 1.0, longe);
		ALBEDO = vec3(0.0);
		SPECULAR = 0.0;
		EMISSION = mix(tom, vec3(0.013, 0.010, 0.009), max(risco.x, risco.y) * (1.0 - longe) * 0.8) * mix(1.0, 0.45, escuridao);
	}
#endif
}

// A luz passa um pouco da linha onde a face deixaria de recebê-la, e a virada do claro para o escuro fica macia.
// O reflexo direto fica de fora: com esta rugosidade ele quase não aparece.
void light() {
	float difuso = max((dot(NORMAL, LIGHT) + ENVOLVE) / (1.0 + ENVOLVE), 0.0);
	DIFFUSE_LIGHT += difuso * ATTENUATION * LIGHT_COLOR / PI;
}
