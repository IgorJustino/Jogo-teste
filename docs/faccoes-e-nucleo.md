# Facções, núcleo e fungo

Ideia proposta em 29/12/2026, em validação. No jogo só entrou o visual: a árvore-mãe Barriguda no lugar do Coração e a semente no peito do Gelmo. As regras são as antigas. Nomes e números são provisórios.
Enquanto não for aprovada por inteiro, vale o que está em `identidade-forja-de-cristal.md`; o que muda está no fim.

## Em uma frase
Um fungo corrompeu o mundo. Dois povos resistiram porque o núcleo deles continua vivo, e cada um o defende do seu jeito.

## O núcleo
- É o centro da colônia: dele nascem os trabalhadores novos, e é ele que o inimigo quer.
- Cada facção tem o seu, com aparência, nascimento e necessidades próprias.
- Perder o núcleo encerra a partida. O castelo existe para protegê-lo.

## As duas facções

| | Gelmos (natureza) | Povo do ferro |
|---|---|---|
| Núcleo | Árvore-mãe | Grande fornalha |
| Nascimento | Um casulo cresce na raiz e o Gelmo sai dele | O corpo é fundido e montado |
| O núcleo pede | Água, terra fértil e batata | Carvão, ferro e pedra |
| Jeito de defender | Muros, arcos, espinhos e cura | Mosquetes e canhões antigos |
| Ponto fraco | Fogo e seca | Gasta muito minério e tem pouca comida |
| No peito | Semente âmbar, vinda da árvore | Brasa |

- As duas usam os mesmos blocos, estoque, transporte e regras de construção. Mudam o núcleo, o nascimento, alguns postos e as armas.
- A primeira a ficar pronta é a dos Gelmos. O povo do ferro vem depois que ela estiver completa.
- Referência visual do povo do ferro: `duas-faccoes.png`. O sapo dessa imagem foi substituído pelos Gelmos.
- Nome do povo do ferro a decidir. Evitar "Sociedade do Aço" e "Irmandade do Aço", parecidos com Fallout. Sugestão: Clã da Brasa.

## Árvore-mãe
- Fica no centro da colônia, no lugar do Coração de cristal, e é maior e mais larga que as árvores comuns.
- Uma semente âmbar brilha dentro do tronco. O brilho mostra a saúde da árvore.
- Os casulos crescem nas raízes: pequeno, maduro (dá para ver o Gelmo dentro) e aberto.
- Cresce em estágios, e cada estágio libera construções. Nada do que já existe fica bloqueado.

## O fungo
- Quer corromper tudo o que é vivo. Vem à noite, atrás do núcleo.
- Não rouba o núcleo: infecta. A árvore perde folhas e apodrece; a fornalha entope de micélio. O jogador tem tempo de reagir e curar.
- Pode avançar pelo chão. O jogador limpa ou queima.
- Os Ocos do jogo são provisórios, até entrarem os contaminados.
- Cor em prova: micélio cinza #A29E95 e olhos magenta #FF0F96, no lugar do roxo #7A5FA8.
- As três propostas de 29/12/2026 (Tomado, Chapelão e Fera) foram trocadas pelos contaminados, abaixo.

## Os contaminados
Seres tomados por fungo, que só querem contaminar tudo. Duas famílias com os mesmos cinco corpos: de pedra e de madeira (o desenvolvedor pretende usar as duas).
Cada corpo é uma pilha de rochas ou toras colada por micélio cinza #A29E95. Cogumelos e orelhas-de-pau cinza brotam das juntas, como detalhe. Só os olhos acendem, em magenta #FF0F96.
Postura curvada: braços compridos, corcunda, cabeça baixa e punhos no chão. A forma já nasce assim; o andar apoiado nos punhos fica para as animações.
Visual das duas famílias aprovado em 30/12/2026: `imagens/inimigos-fungo/`, feitas por `ferramentas/contaminados.py`. O Vulto, a Lasca, o Colosso e o Fundeiro já estão no jogo (o Fundeiro só pelo modo debug); a Matriz, ainda não. Ver `plano-contaminados.md`.
Descartados antes: bichos de pelo e couro, seres de pedra com cogumelos roxos e golens de fenda verde acesa.

| | O que é | Tamanho | O que faz | Contra um Gelmo sem armadura |
|---|---|---|---|---|
| 1. Lasca | caco que anda, quase só cabeça | 1 bloco | soca e arranha | um vence e sai com 50% da vida |
| 2. Vulto | corcunda de braço comprido | igual ao Gelmo | soca | um sozinho perde; dois vencem |
| 3. Colosso | um dos braços é um aríete | bem maior que o Gelmo | arremessa o Gelmo a 2 blocos de altura e 4 de distância | 600 de vida, 34 por golpe: 3 golpes derrubam um Gelmo sem armadura |
| 4. Fundeiro | apoia um braço e atira com o outro | pouco maior que o Gelmo | joga pedras ou nós de madeira contaminados, com bom dano | 120 de vida, 20 por pedrada: 5 derrubam um Gelmo sem armadura |
| 5. Matriz | corpo oco, cheio de poros | a mais larga | cria Lascas nos poros e as joga, em bola, nos muros e nos Gelmos | um vence no soco e sai com 35% a 45% da vida |

- Os poros da Matriz deixam o Gelmo perto dela lento e causando menos dano.
- A Matriz é ideia em estudo ("tava pensando em um 5º"); os quatro primeiros são o plano inicial.
- A decidir: se pedra e madeira só mudam a aparência ou também a resistência.
- Regras do desenvolvedor: a coluna "contra um Gelmo", o arremesso de 2 por 4 e os poros. Nomes são sugestão.
- Ponto de partida para os números, só de conta, sem teste: Gelmo com 100 de vida e golpe de 8 a cada 0,9 s; inimigos batem a cada 1,2 s.
  Lasca 80 de vida e golpe 7; Vulto 160 e 8; Matriz 120 e 4, com os poros tirando 25% do dano do Gelmo.

## O que muda no que já existe
- Coração de cristal -> árvore-mãe. Lasca do Coração -> semente. Forja que molda Gelmos -> casulo na raiz.
- Roubo do Coração -> infecção do núcleo. É a mudança de regra mais funda e precisa de plano próprio.
- Cristal do peito -> semente âmbar, com o mesmo papel: forte (bem), fraca (com fome), piscando (ferido).
- Uma facção é conteúdo de mod, em JSON, como blocos e postos: núcleo, nascimento, postos e armas de cada uma.
- Partidas salvas precisam de conversão.

## A decidir
1. Árvore-mãe: escolhida a Barriguda em 29/12/2026 (`imagens/arvore-barriguda.png`, `imagens/arvore-casulo.png`), com a mesma semente no peito do Gelmo (`imagens/gelmo-semente.png`). Já no jogo (`imagens/arvore-no-jogo.png`); o casulo também (`imagens/casulo-no-jogo-maduro.png`). Modelo em `ferramentas/arvore.py`; as 3 opções estão em `imagens/arvore-mae.png`.
2. Quanto tempo a infecção leva e como se cura.
3. Se o fungo se espalha pelo terreno já na primeira versão.
4. O que acontece com os condutores e as sentinelas, que usavam a energia do Coração.
5. Se o jogador enfrenta só o fungo ou também a outra facção.

## Ordem sugerida
1. Aprovar a árvore e o casulo por imagem.
2. Trocar o visual do Coração, sem mexer nas regras. **Feito.**
3. Nascimento pelo casulo. **Feito.** Plano e ritmo das invasões em `plano-casulo.md`.
4. Infecção no lugar do roubo.
5. Fungo no terreno.
6. Povo do ferro.
