# Plano: mundo novo e minério raro

O **Três picos** está no jogo desde 31/12/2026, com as jazidas raras e o minério na superfície que ele pediu. Os outros dois mundos ficaram só no desenho. Fotos: `docs/imagens/mundos` (fora do Git).

## O problema
Todo jogo novo abre o mesmo mapa (semente 7), e nele há minério demais. Conta para 23 Gelmos, o limite da colônia, todos guerreiros de bronze, com o minério derretido na fundição:

| Minério | Blocos que o exército gasta | Blocos no mapa de hoje | Proposta |
|---|---|---|---|
| Cobre | 155 | 2733 (18 vezes) | 476 (3 vezes) |
| Ferro | 207 | 2772 (13 vezes) | 600 (3 vezes) |
| Estanho | 52 | 902 (17 vezes) | 140 (quase 3 vezes) |

Na fornalha, que rende metade, o mesmo exército gasta o dobro. A sobra cobre trilhos, portas, flechas e peças trocadas.

## Jazidas no lugar de veios soltos
Pouco minério espalhado vira sorte. Em jazidas grandes e longe, vira expedição: achar, abrir o túnel, levar trilho e proteger o caminho.

| Minério | Jazidas | Blocos em cada | Distância do começo | Fundura | Como se acha |
|---|---|---|---|---|---|
| Cobre | 14 | 34 | 34 a 95 blocos | 1 a 7 | aparece nos barrancos |
| Ferro | 10 | 60 | 62 a 150 | 4 a 14 | umas 3 aparecem; as outras, cavando na montanha |
| Estanho | 4 | 35 | mais de 92, só em montanha alta | 10 a 22 | nunca à vista; três rochas pequenas no chão em cima dela dão a pista |

## Minério na superfície (pedido dele)
Para fazer as bancadas e os primeiros equipamentos sem túnel, rochas soltas que se desgastam até quebrar:

| Rocha | Minérios | De cobre | De ferro |
|---|---|---|---|
| Grande | 50 | 5 | 3 |
| Média | 20 | 8 | 5 |
| Pequena | 10 | 13 | 5 |

São 540 minérios de cobre (54 barras na fornalha, uns 5 conjuntos) e 300 de ferro (30 barras, menos de 2). As jazidas têm mais 476 blocos de cobre, 600 de ferro e 140 de estanho, a 10 minérios cada.

Desde 01/01/2027: cobre e ferro afloram em manchas de 3 a 8 blocos nas paredes; o ferro só nasce em pedra e o cobre, mais raramente, também em terra. As rochas do chão vêm amontoadas ao pé dos barrancos (cobre: 3 montes; ferro: 2; pedra: 6 de 20), com poucas soltas; são 560 minérios de cobre e 360 de ferro.
As contas ficam em `GeradorMinerios.cs`.

## Três mundos
- **Três picos**: campo aberto, morro de cobre perto, ferro e estanho em três montanhas nos cantos, duas do outro lado do rio.
- **Desfiladeiro**: a colônia fica no fundo de um vale entre paredões, com gargantas que servem de entrada. O minério fica em cima dos planaltos.
- **Cratera**: um anel de montanhas em volta da colônia, aberto só no rio e numa passagem a leste. O mais fácil de defender; ferro e estanho ficam quase à mesma distância.

As jazidas dos três seguem a mesma regra. Os alfinetes das fotos não aparecem no jogo.

## Blocos soltos na pedra

Além das jazidas, há grupinhos de 1 a 3 blocos perdidos na pedra: 140 de cobre (de 1 a 9 blocos de fundo), 130 de ferro (de 3 a 14) e 24 de estanho (de 7 a 20, só nas montanhas, nunca à vista).
Cobre e ferro podem aparecer em paredões. As quantidades ficam em `GeradorMinerios.Espalhar`.
