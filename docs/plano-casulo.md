# Plano: nascimento pelo casulo

Escrito e aprovado em 29/12/2026. **Já no jogo**, com os números da tabela "Ritmo combinado".
Onde o texto abaixo diz 120 s de crescimento ou semente a cada 4 min, valem os dessa tabela.
A ideia maior está em `faccoes-e-nucleo.md`.

## Ritmo combinado (29/12/2026)

| | Valor | Situação |
|---|---|---|
| Gelmos no começo | 3 | No jogo |
| Semente da árvore | 1 a cada 12 min | No jogo |
| Plantar e crescer | 5 s e 4 min | No jogo |
| Invasões | A 1ª aos 15 min, a 2ª 13 min depois, as outras a cada 12 min | No jogo |
| Limite de Gelmos | 10; depois da onda 8, 15; da 16, 20; da 50, 23. A árvore cresce junto | No jogo |
| Ocos por onda | 1 na 1ª, 8 na 8ª, 12 na 16ª, 16 na 25ª, 25 na 50ª, 30 na 70ª | No jogo |
| Vitória | Sobreviver a 25 invasões; 50 e 70 são desafio | No jogo |

A onda 25 chega com cerca de 5 h de jogo, a 50 com 10 h e a 70 com 14 h.

**Dificuldade medida em 29/12/2026**, em simulação, em 3 mapas, com a vida e o golpe por onda. O "muro" é um anel de pedra de 3 de altura com uma passagem:

| Onda | Gelmos | Só martelo, sem castelo | Com muro e parte com espada e armadura |
|---|---|---|---|
| 2 | 3 | vencem, até 2 desmaios | |
| 5 | 6 | vencem, 3 desmaios | |
| 8 | 10 | os 10 desmaiam; perdem em 1 mapa | 4 armados: vencem, o Coração não sai |
| 16 | 15 | perdem em 2 de 3 mapas | 8 armados: vencem, o Coração não sai |
| 25 | 20 | perdem nos 3 mapas | 12 armados: vencem |
| 50 | 20 | | 16 armados: vencem, o Coração não sai |
| 70 | 23 | | 20 armados: perdem em 2 de 3; os 23 armados: vencem |

Em noites seguidas a partir da 8, em 2 mapas, 10 Gelmos só com martelo perdem na onda 9.

FPS na onda 70, com 16 a 18 Ocos na tela e 23 Gelmos: 95 a 101 (1080p, AMD Radeon integrada); a simulação gasta 0,6 ms por tick.

## Em uma frase
O Gelmo deixa de ser moldado na forja: os Gelmos plantam uma semente num casulo perto da árvore-mãe, ele cresce sozinho e abre.

## Como fica

| | Forja (hoje) | Casulo |
|---|---|---|
| Onde | Qualquer lugar plano | Até 8 blocos da árvore-mãe |
| Tamanho | 3x2 | 3x2, igual |
| Custo | 2 pedras e 2 barras de cobre | 2 toras e 20 fibras |
| Montagem | 10 s | 10 s |
| Para nascer um | 4 batatas, 12 cascalhos e 1 lasca | O mesmo (a lasca passa a se chamar semente) |
| Trabalho do Gelmo | 20 s | 5 s, para plantar |
| Espera | Nenhuma | 120 s crescendo sozinho |
| Condição | Cama livre e comida sobrando | A mesma |

- A receita fica igual para não mexer no equilíbrio da comida e da pedra. O cascalho vira o gorro e as pedras do peito.
- Tudo continua no JSON: custo, receita, tempo de crescimento e distância.
- Os ids `base:coracao`, `base:lasca_coracao` e `base:cristal_coracao` não mudam agora, só os nomes na tela. Trocá-los fica para a etapa da infecção, que mexe no roubo.

## O ciclo
1. **Vazio:** um broto fechado. Recebe batata, cascalho e semente. Se falta cama ou comida, mostra o motivo e não recebe nada, como a forja faz.
2. **Plantio, 5 s:** um Gelmo junta tudo. O material é gasto no fim.
3. **Pequeno, 0 a 60 s:** cresce sozinho. O texto mostra quanto falta.
4. **Maduro, 60 a 120 s:** dá para ver o Gelmo dormindo.
5. **Aberto:** o Gelmo sai, com saciedade 70, como hoje. A flor fica aberta por 10 s (só visual) e volta a broto.

Ritmo: a árvore continua soltando 1 semente a cada 4 min e guardando até 2. Um ciclo leva 125 s, fora o transporte,
então um casulo dá conta das sementes. A colônia cresce no mesmo ritmo de hoje; cada Gelmo só demora cerca de 2 min a mais para aparecer.

## O que pode dar errado, e o que acontece

| Situação | Regra |
|---|---|
| Falta cama ou comida antes de plantar | Não planta; mostra o motivo |
| Cama desfeita com o casulo crescendo | Ele amadurece e espera fechado: "falta cama livre". Abre quando houver uma |
| Comida acaba com o casulo crescendo | Continua. O material já foi gasto |
| Vários casulos ao mesmo tempo | Cada um crescendo já reserva uma cama e uma porção de comida |
| Um Oco rouba o Coração | O crescimento pausa: "a árvore está sem semente". Continua de onde parou quando ela volta |
| O jogador desmonta o casulo crescendo | Volta tudo: o custo e o material plantado |
| Um Oco derruba o casulo crescendo | Volta metade do custo, das batatas e do cascalho. A semente volta sempre |
| O chão cede embaixo | Desmonta e volta tudo, como qualquer posto |
| A árvore muda de lugar porque o chão cedeu | O casulo continua valendo, mesmo longe |
| Marcar longe da árvore | Não deixa, e diz por quê |

Nenhum Gelmo morre dentro do casulo: a regra "ninguém morre" continua.

## Salvamentos
A versão passa de 4 para 5. As versões 1 a 4 continuam abrindo.

- **Forja pronta:** vira casulo no mesmo lugar, mesmo longe da árvore. As 2 pedras e as 2 barras de cobre aparecem no chão ao lado.
- **Material já na forja:** fica no casulo e vale para o próximo Gelmo.
- **Gelmo sendo moldado:** o trabalho é desmarcado e recomeça como plantio. Nada foi gasto ainda, então nada se perde.
- **Forja em obra:** vira obra de casulo. O que já tinha sido entregue fica no chão, livre para outro uso.
- **Lascas e cristal:** não mudam; só aparecem com o nome novo.
- **Campo novo por posto:** segundos já crescidos, vazio quando nada foi plantado.

## O que muda no código
- **Conteúdo:** `postos.json` troca `base:forja` por `base:casulo`. A receita que faz nascer ganha `cresce` (segundos), e o posto ganha `perto` (posto e distância). Um mod sem `cresce` funciona como a forja de hoje.
- **Simulação:** `Posto` guarda quanto cresceu; `Colonia.Nascimento` faz crescer e abrir; `Retirar` devolve o que foi plantado; `CriarPosto` confere a distância. Três motivos novos: crescendo, árvore sem semente e longe da árvore.
- **Salvamento:** `DadosPartida`, `Partidas` e a conversão, pelo mesmo caminho usado na versão 4. Atualizar `salvamento.md`.
- **Visual:** versão leve do casulo, de até 3 mil triângulos por estágio, mais 1,5 mil do Gelmo que dorme no maduro. Uma raiz curta sai da base na direção da árvore e mergulha no chão, para não depender do relevo. A tecla I continua; mudam os textos, a luz e o som, que hoje é de bater metal.

## Testes
- O ciclo completo: planta, cresce, abre, e não abre antes dos 120 s.
- Cada linha da tabela "O que pode dar errado".
- Dois casulos não disputam a mesma cama.
- Salvar e carregar no meio do crescimento continua do mesmo segundo.
- Partida antiga com forja pronta, em obra, abastecida e moldando, conferindo que nenhum material some.
- Os testes atuais da forja passam a valer para o casulo.

## Ordem
1. Versão leve do casulo no Blender, com fotos para aprovar: `imagens/casulo-estagios.png`, `imagens/casulo-costas.png` e `imagens/casulo-comparar.png`.
2. Regras, conversão e testes, junto com o visual. Separados, o jogo ficaria com regra nova e desenho velho.
3. FPS com 3 casulos e 30 Gelmos: a 15 blocos, de 86 para 79; a 45, de 95 para 92 (1080p, AMD Radeon integrada). Falta medir na Iris Xe.

Tudo feito. Fotos no jogo: `imagens/casulo-no-jogo-plantando.png`, `casulo-no-jogo-maduro.png` e `casulo-no-jogo-conjunto.png`.

## Escolhas que valem conferir
1. **Sem cobre.** Hoje a forja obriga a fundir cobre antes do primeiro nascimento. Com madeira e fibra isso acaba, e o cobre fica só para capacete e porta com ferragens. O freio que sobra é a cama: com 5 Gelmos, o primeiro nascimento pede 6 camas, ou 48 tábuas e 90 fibras. Se ficar fácil demais, 1 barra de cobre volta ao custo.
2. **120 s.** É tempo de ver o casulo crescer sem atrasar a colônia. Acima de uns 200 s, um casulo só não acompanharia as sementes.
3. **8 blocos.** Obriga a guardar espaço em volta da árvore e deixa os casulos dentro da área que o castelo já protege.

## Fora deste plano
Infecção no lugar do roubo, fungo no terreno, estágios da árvore e o povo do ferro.
