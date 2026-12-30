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
- Os Ocos viram armaduras antigas movidas pelo fungo. O modelo e o combate atuais continuam servindo.
- Cor: roxo frio #7A5FA8. Luz quente é aliada, roxo frio é ameaça.
- Propostas de inimigo em 29/12/2026, aguardando escolha e só em foto (`imagens/inimigo-fungo-frente.png`, `-costas` e `-noite`; modelo em `ferramentas/fungo.py`):
  Tomado (armadura velha vestida pelo fungo), Chapelão (cogumelo que anda) e Fera (javali infectado). Os três podem conviver, como tipos de uma mesma onda.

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
