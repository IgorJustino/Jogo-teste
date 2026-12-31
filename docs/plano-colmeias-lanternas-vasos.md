# Plano: flores, colmeias, cristal, lanternas e vasos

**No jogo desde 2026-12-30**, com as frutas, a horta e os cogumelos, que estão em `mecanicas.md`. Os números são valores iniciais, a ajustar jogando.
Os testes de combate da flecha de mel ficam para quando os inimigos e as estatísticas existirem.

## Flores

- Dez tipos: margarida, papoula, lavanda, girassol, tulipa, hortênsia, lírio, rosa, sininho e orquídea. Substituem as duas flores simples do mapa, nos mesmos grupos perto da água.
- A flor já fica guardada na partida, mas sem regra nenhuma. Ela entra no `plantas.json`, para poder ser plantada e contada pela colmeia.
- Não barra o caminho. Cavar ou construir no bloco dela a remove.
- Plantar: o jogador escolhe a flor e marca a área em grama ou terra, como nas árvores, sem semente. 2 s por flor; cresce em 4 min.
- A vegetação aparece só no bloco da flor.

## Colmeias

**Natural** (`base:colmeia_natural`)
- O mapa nasce com 4 a 6, longe da árvore-mãe: metade no chão, metade pendurada em árvores médias. Já vem com abelhas.
- Transporte: o jogador clica nela e marca o destino. Um Gelmo a amarra no shoiko, leva e assenta no chão. Enquanto anda, ela não produz.
- Cortar a árvore não a destrói: ela fica no chão, ao lado do toco.
- Se o Gelmo a larga numa emergência, ela fica no chão, inteira, e a ordem espera com o motivo à vista.

**Artificial** (`base:colmeia`, 1 bloco)
- Custa 6 tábuas. Montagem: 6 s.
- Começa vazia. Quando uma colmeia a até 8 blocos chega a 10 abelhas, 4 delas se mudam para a vazia. Até lá, ela espera e mostra o motivo.
- Depois de habitada, também pode ser levada para outro lugar e manda abelhas para as próximas.

**Polinização: tudo sai das visitas às flores**
- De dia e ao entardecer, cada abelha visita uma flor a cada 20 s. À noite, ficam dentro.
- Contam as flores crescidas a até 8 blocos, uma abelha por flor. Cada flor é só da colmeia mais próxima. Sem flor por perto, a colmeia para e mostra o motivo.
- **Abelhas:** a natural começa com 6; o limite é 10. A cada 60 visitas nasce mais uma. Elas não morrem nesta versão.
- **Favo:** a cada 120 visitas. Com 8 abelhas e 8 flores, 1 a cada 5 min. Cada tipo de flor além do primeiro dá +5%, até +35% com oito tipos diferentes.
- A simulação guarda só três números por colmeia (abelhas, visitas e favos) e faz a conta uma vez por segundo. As abelhas que voam são desenho:
  no máximo 10 por colmeia, apenas perto da câmera, num lote só.

**Favo e pote de mel**
- Cabem 6 favos na colmeia. Com 3 prontos, um Gelmo livre colhe (3 s). Cheia, para com "colmeia cheia". O favo à mostra na artificial acompanha a quantidade.
- Se houver pote vazio na colônia, quem vai colher leva um e volta com **1 pote de mel**, no lugar dos 3 favos. Sem pote, traz os favos.
- Favo (`base:favo`): come-se direto e devolve 40 de saciedade; a batata devolve 60. É um complemento: com 8 abelhas e 8 flores de tipos diferentes, descontada a noite, alimenta 1 Gelmo.
- Pote vazio (`base:pote`): no forno de pedra, 10 cascalhos e 1 tora viram 4 potes em 15 s.
- Pote de mel (`base:pote_mel`): ingrediente de receitas. Os Gelmos não o comem sozinhos, para não gastar o que é das flechas. Guardado, aparece tampado.
- Receitas que ainda vierem entram em `postos.json`, sem código novo.

**Flecha de mel** (`base:flecha_mel`)
- Na fila de flechas da bancada avançada: 1 tábua, 5 cascalhos e 1 pote de mel viram 20 flechas em 15 s. O pote volta vazio.
- Mesmo dano da flecha de pedra (16). Quem é atingido anda na metade da velocidade por 4 s; outra flecha recomeça os 4 s, sem somar.
  Na água, que também reduz à metade, vale só um dos dois efeitos.
- O inimigo lento fica com mel escorrendo, para o jogador ver o efeito. Os números são provisórios até existirem os inimigos de fungo.

## Plantas de cristal (`base:cristaleira_ciano` e as outras cores, nome provisório)

- Sete plantas, cada uma com porte, folha e flor próprios, para reconhecer de longe e sem depender só da cor:
  - ciano: três hastes com taças de pétalas;
  - verde: suculenta rente ao chão, com uma drusa grande no meio;
  - amarela: espiga alta, com cristais em volta da haste;
  - vermelha: arbusto de ramos arqueados, com flores e cristais pendurados;
  - branca: haste só, com um globo que vira estrela de agulhas;
  - preta: caule torto e escuro, com pétalas em garra em volta do cristal;
  - cinza: parece um punhado de seixos partidos; a flor e o cristal saem da fenda.
- Fases: em flor, polinizada (fruto fechado) e madura (a casca abre e o cristal aparece).
- Precisa de 3 visitas de abelha para formar o fruto. Sem colmeia por perto, fica em flor e mostra "esperando abelhas". Também conta como flor para o mel.
- O fruto amadurece em 6 min. Colher (3 s) rende 3 lascas em todas, seja qual for o número de cristais do desenho, e a planta volta a florir em 4 min.
- O mapa nasce com 1 ou 2 de cada cor, longe da árvore-mãe. Plantar gasta 1 lasca, dá uma planta da mesma cor e leva 5 min para florir.
- Lascas: um item por cor (`base:lasca_ciano`, `_verde`, `_amarela`, `_vermelha`, `_branca`, `_preta`, `_cinza`). O amarelo é limão, para não se confundir com o âmbar da árvore-mãe.
  A ciano é a origem do cristal ciano que `mecanicas.md` já prevê
  para a liga de cristal, os canhões e as sentinelas. O uso das outras cores está em aberto. Nesta etapa todas são só colhidas, guardadas e replantadas.

## Lanternas

- Ferro (`base:lanterna_ferro`), luz âmbar; cobre (`base:lanterna_cobre`), luz verde-água. Cada uma custa 1 barra do metal. Montagem: 3 s.
- De pé, sobre chão ou bloco; pendurada, embaixo de um bloco, com 1 a 3 elos de corrente. Sem o apoio, ela cai e devolve a barra.
- Não gasta combustível: acende ao entardecer e apaga de manhã. Nesta versão só ilumina, sem efeito nos Gelmos ou nos inimigos.
- Só as 8 lanternas mais próximas do centro da vista iluminam de verdade, sem sombra; as outras mostram o vidro aceso. A troca é gradual, para não piscar.

## Vasos

- Pequeno (5 cascalhos) para flores, médio (8) para cogumelos, grande (12) para mudas. Montagem: 2 s.
- O jogador coloca o vaso e escolhe a planta com um clique; um Gelmo planta. Trocar ou esvaziar também é por clique.
- Flor em vaso conta para as abelhas. Cogumelo e muda em vaso são só enfeite: a muda não vira árvore e nada se colhe.
- Ocupa o bloco, mas pode ficar sobre muro, piso ou chão. Sem apoio, cai e devolve o cascalho.

## Salvamento

- Tudo é salvo com ids de texto. A colmeia guarda abelhas, favos e visitas; a planta de cristal guarda a fase e as visitas; o vaso guarda a planta; a lanterna guarda o apoio.
- Partida antiga: as flores amarelas e rosas viram um dos dez tipos, sempre o mesmo para o mesmo lugar. As colmeias naturais são criadas ao abrir, só em lugar livre.

## Ordem de construção

Cada etapa termina com testes, foto no jogo e FPS da onda 70 medido, comparado aos 67 a 70 de hoje.

1. **Flores:** dez modelos no jogo, plantio, mapa e partidas antigas.
2. **Colmeia natural:** aparecer no mapa, visitas, abelhas que se multiplicam, favos, colher e comer.
3. **Colmeia artificial e transporte:** construir, receber abelhas, levar no shoiko.
4. **Plantas de cristal:** as sete, em três fases, polinização, colheita e replantio.
5. **Potes e flecha de mel:** pote no forno, colheita com pote, flecha e inimigo lento.
6. **Lanternas:** de pé e penduradas, limite de luzes.
7. **Vasos:** os três tamanhos, escolha da planta, flor contando para as abelhas.

Testes principais: ritmo das visitas conforme abelhas, flores e tipos; abelha nova até o limite; mudança para a colmeia vazia; fruto só depois das visitas; a cor passa da lasca para a planta;
colheita com e sem pote; pote que volta vazio; lentidão que não soma e acaba; flor disputada por duas colmeias; parada à noite, cheia e sem flores; Gelmo que larga a colmeia
no caminho; árvore cortada com colmeia; colmeia vazia longe de outra; apoio removido de lanterna e vaso; salvar e abrir no meio de cada caso.

## Fora deste plano

Ficam para depois outras receitas com mel, usos da lasca de cristal, cera e abelhas que atacam.
