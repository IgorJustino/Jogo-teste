# Identidade: Forja de Cristal

Direção aprovada em 28/12/2026. Todos os nomes são provisórios e a disponibilidade deles não foi checada.

## Em uma frase
Um povo de gelatina reacende uma forja antiga e precisa manter o Coração de cristal vivo
enquanto a noite tenta levá-lo embora.

## História
Havia uma civilização de forjas movidas a Corações de cristal. Um dia eles se apagaram, e os
ferreiros sumiram, deixando as armaduras. Séculos depois, a gelatina das cavernas encontra um
Coração ainda morno e ganha forma em volta de lascas dele: surgem os primeiros Gelmos, que aprendem o
ofício vestindo o que os antigos deixaram. Desde então, cada novo Gelmo é moldado na forja.

Mistério para revelar aos poucos: os inimigos são as armaduras dos antigos ferreiros.

## Os Gelmos
- 1,5 bloco de altura, 0,9 de largura com os braços. Largos, baixos, pernas curtas, mãos grandes.
- Corpo de gelatina firme, laranja e opaca. Não são humanos.
- Vestem uma caldeira de metal cinza, da cintura ao pescoço, com um furo de cada lado por onde saem
  os braços. O cristal arde numa janela redonda na frente, e nas costas sai o cano.
- Detalhes em cinza: gorro de pedra, punhos e ponta dos pés.
- Barba grande e sobrancelhas verdes, que balançam. A barba nunca cobre o cristal.
- Mão de luva: os dedos são uma peça só, e apenas o polegar é separado para abrir e fechar.
- A cor dos punhos e a ferramenta mostram a função. Espada ou escudo: guarda; martelo: construtor. Sem isso,
  vale o último ofício: cortar, cavar ou construir. Cinza para quem produz, planta, colhe ou ainda não trabalhou.
- O cristal da janela mostra o estado: brilho forte (bem), fraco (com fome ou cansado),
  piscando (ferido).
- Jeito: teimosos, orgulhosos do trabalho, um pouco desastrados. Ao tropeçar, achatam e voltam.

## O Coração
- Cristal grande preso numa caldeira de bronze e pedra, no centro da colônia.
- Cede uma lasca para cada Gelmo novo, mas não o cria: o nascimento acontece na forja.
- Distribui energia por condutores.
- Cresce em estágios, e cada estágio libera construções novas. Nada do que já existe fica bloqueado.
- Os Ocos não o quebram: arrancam da caldeira e o carregam embora. Dá para persegui-los e trazê-lo de volta.
  A partida só acaba se saírem do mapa com ele.

## Nascimento
Os Gelmos levam batata-geodo, pedra e uma lasca do Coração até a forja e moldam o novo. Precisa haver
batata sobrando e cama livre. Não chegam viajantes.

## Batata-geodo
Tubérculo com casca de pedra e miolo cristalino. Cresce em terra úmida e brilha quando madura.
No começo é colhida de uma planta selvagem própria, perto da água; os arbustos continuam dando só fibra.
Uma mesma batata tem quatro usos, e o jogador escolhe:

| Uso | Ganho |
|---|---|
| Plantar | Mais batatas depois |
| Comer | Gelmos trabalhando no ritmo normal |
| Levar à forja | Um Gelmo novo, com pedra e uma lasca do Coração |
| Queimar na caldeira | Energia para sentinelas e oficinas |

## Fome
Os Gelmos comem batata-geodo, pouco. Com fome, trabalham 30% mais devagar, avisam o jogador e o
cristal do peito enfraquece. Não morrem de fome. Entra na etapa de fome e plantação de `mecanicas.md`.

Cada Gelmo novo é mais uma boca: crescer a colônia custa batatas agora e todos os dias.

Cada um come quando precisa, na fogueira com mesa. Sem mesa ou sem caminho, come no estoque.

## Água
Continua como diferencial: a mesma água irriga as batatas e enche o fosso que defende o castelo.

## Energia e sentinelas
No começo, o Coração energiza tudo num raio fixo ao redor dele, sem canos. Mais tarde,
condutores de cobre levam a energia para fora do raio. Aí o traçado importa, porque os inimigos
podem cortá-lo.
- Lanterna: ilumina e afasta os inimigos fracos.
- Fonte: cura quem está perto.
- Vigia: dispara luz.
- Fole: acelera as oficinas.

## Combate
Não há magia: tudo é cristal e máquina. O equipamento define a função.
- Cavaleiro: espada e escudo, segura a linha.
- Arqueiro: arco, alcance 18, tiro rápido.
- Besteiro: besta, alcance 24, lento, fura armadura.
- Artilheiro (substitui o mago): canhão de cristal, dano em área, alcance 14.

## Inimigos: os Ocos
Armaduras vazias movidas por névoa, que querem um cristal para preencher o peito. Vêm à noite,
atrás do Coração e, pelo caminho, dos Gelmos.
- Catador: rápido, rouba batatas.
- Marreta: lento, derruba muros.
- Sifão: se prende aos condutores e drena energia.

Quem é ferido desmaia e é levado para a cama; o prejuízo fica no castelo e no Coração.

## Visual
- Gelmos: laranja #E07C36, barba verde #5F8040, cristal âmbar #FF9A2E.
- Coração e energia: ciano #7FE3FF.
- Metal: bronze #A8733D, cobre #C9764A.
- Detalhes dos Gelmos: pedra #96979B e #85868C, chapa da caldeira #7B7F87, aros #4F535B. Cinza claro, para não lembrar o ferro dos Ocos.
- Pedra #85878A, madeira escura #4B3424.
- Ocos: ferro escuro #3B3F4A, névoa roxa #7A5FA8.

Regra de leitura: luz quente é aliada, roxo frio é ameaça.

### Texturas: "pintado à mão com volume"
Tudo é gerado por `ferramentas/GerarTexturas.cs`; nada vem de outro jogo.
- **Pedra talhada:** alvenaria de meio bloco de altura, junta desencontrada, quinas lascadas e marcas de
  cinzel num ângulo próprio de cada pedra. Por cima, uma laje por bloco.
- **Assinatura:** os Gelmos talham com cristal, e às vezes uma lasca fica presa na junta. É um fio ciano
  à vista de dia e aceso à noite, com um halo que cresce com a escuridão: de longe, no escuro, dá para saber que aquele muro é deles.
- **Minério:** a pedra comum com até dois aglomerados de pepitas por bloco, fora do centro; cerca de 15% das faces não
  mostram nenhum. Ferro laranja; cobre com pátina verde.
- **Pedra natural e minérios:** duas versões (`nome.png` e `nome_2.png`) com a mesma borda, sorteadas a cada 4x4 blocos.
- Na imagem, transparente quer dizer luz própria.
- **Quinas quadradas.** O terreno é sempre reto: escolha do desenvolvedor. Nos blocos construídos o chanfro
  existe, mas vem desligado; `"chanfro": 0.05` em `blocos.json` liga (máximo 0.2).
- **Rachaduras:** crescem com o dano que o bloco levou dos Ocos, do primeiro golpe até quase cair.

## O que muda no projeto atual
- Cristais viram o centro do jogo. Em `mecanicas.md`, o mago vira artilheiro e o "núcleo mágico"
  vira "núcleo de cristal" (2 cristais + 1 barra, na oficina), usado no canhão.
- O ferro e as barras passam a ter papel maior, por causa da forja.
- Pesca fica de fora por enquanto. A primeira comida é a batata-geodo selvagem; a plantação vem depois.
- Gelatina, cristal e bronze são exceção à regra de "sem brilho e sem metal" de `visao.md`.

## A decidir
1. Nome do jogo. Opções: Coração de Forja, Brasaveio, Geodo.
