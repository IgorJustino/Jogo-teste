# Mecânicas de Pedravento

Decisão: a função do Gelmo vem do equipamento que ele usa, não de uma profissão fixa.

## O que o jogo precisa ter

**A. Ordens**
- Diretas: ir, pegar, largar, colocar, atacar, defender.
- De área: cavar, minerar, cortar, colher, plantar, pescar, construir.
- Prioridade: perigo > ordem direta > necessidade urgente > tarefa de área.

**B. Pedra e estoque**
- Cavar o chão ou minerar rocha externa gera cascalho.
- Estrado 2x2: 4 cascalhos viram 1 bloco de pedra posicionável.
- Terra não vira bloco, mas solta um pouco de cascalho (ver economia da pedra). Cada estrado aceita os itens que o jogador escolher.

**C. Construção**
- Jogador desenha a planta; Gelmos trazem o material e montam de baixo para cima.
- Blocos: inteiro, duplo, escada, arco, coluna, tábua, viga.
- Portas (a lenha é valor inicial). Gelmos passam sozinhos; os Ocos precisam derrubar.
  Trancada, nem os Gelmos passam: quem precisava dela mostra "porta trancada no caminho", e ninguém monta escada para pular o muro.
  Ficam no nível do chão; o muro desenhado por cima pula o vão e fecha a verga.
  - Madeira (1x2): 4 lenhas.
  - Com ferragens (1x2): 4 lenhas, 1 barra de ferro e 1 de cobre.
  - Portão reforçado (2x3): 4 lenhas e 4 barras de ferro.

**D. Produção (valores iniciais)**
- 3 fibras -> 1 corda (bancada)
- 2 minérios de cobre + 1 lenha -> 1 barra de cobre (fornalha, 15 s)
- 2 minérios de ferro + 1 lenha -> 1 barra de ferro (fornalha, 20 s)
- Depois: 1 barra de cobre + 1 cristal ciano -> 1 liga de cristal (fornalha; nome a decidir), para canhões, sentinelas e estágios do Coração
- 2 cristais + 1 barra -> 1 núcleo de cristal (oficina)

**E. Equipamento define a função**
- Uma bancada por função (decisão); os custos entram junto com os primeiros Ocos:
  - Armeiro: espada, escudo, armadura e capacete. Principalmente ferro.
  - Lanceiro: lança e roupa de fibra. Lenha, fibra e pouco metal.
  - Arqueiro: arco. Lenha e corda.
  - Besteiro: besta. Lenha, corda e ferro.
- Cavaleiro: espada + escudo, segura a linha.
- Lanceiro: lança e roupa de fibra, a defesa barata do começo.
- Arqueiro: arco, alcance 18, tiro rápido.
- Besteiro: besta, alcance 24, lento, fura armadura.
- Artilheiro: canhão de cristal com núcleo, dano em área, alcance 14.
- Armadilhas: estacas, rede e fosso com tampa. Rearmadas por Gelmos.

### Bancada do armeiro: espada e escudo

- Bancada do armeiro (3x2): 4 lenhas, 2 blocos de pedra e 1 barra de ferro. Marca-se com F2, como os outros postos.
- Espada: 2 barras de ferro + 1 lenha, 20 s. Golpe 16, no lugar `mao_d`.
- Escudo: 1 barra de ferro + 2 lenhas, 15 s. Evita 30% do dano recebido, no lugar `antebraco_e`.
- Cada peça ocupa uma pilha e uma carga de 1. Custos, tempos, golpe, defesa e lugar no corpo vêm dos JSONs do mod.
  O martelo habitual continua disponível para trabalhar e tem golpe 8; sua definição está em `itens.json`, sem receita ou entrega própria.
- Clicar na bancada abre o painel com o custo de cada peça, mais e menos, quantidades pendentes e a fila em ordem de produção.
  Mais acrescenta uma peça ao fim; menos cancela uma peça do último pedido pendente daquele tipo. Também se pode encomendar antes de a montagem acabar.
- A bancada só recebe material e trabalha para o primeiro pedido da fila. Guarda apenas os ingredientes da próxima peça, inclusive
  quando a carga normal da viagem seria maior. Sem pedido, não puxa barras nem lenha. Os demais postos continuam com produção contínua.
- Cancelar devolve ao chão o material entregue e larga a carga em trânsito, liberando as reservas. O tempo de trabalho parcial se perde,
  mas os ingredientes só são gastos quando a peça fica pronta. O próximo pedido assume a bancada; cancelar não afeta peças já produzidas.
- Uma peça cabe na saída. Cheia, a bancada espera com "saída cheia"; sem ingredientes, mostra o item e a quantidade que faltam.
  Os avisos aparecem na bancada, no painel e na lista de problemas. Ao mudar o tipo produzido, a peça anterior fica no chão ao lado.
- Com Gelmos selecionados, botão direito na peça do chão ou da saída manda o mais perto buscá-la e vesti-la. Usa a reserva de item
  das outras tarefas; se já estiver reservada, a ordem espera com "item já em uso". Peça desaparecida e caminho impossível também
  deixam a ordem visível com motivo, para tentar de novo ou cancelar com X.
- Uma peça por lugar do corpo: vestir outra no mesmo lugar deixa a antiga no chão. F3 abre a lista de peças dos Gelmos selecionados;
  escolher uma manda tirá-la e largá-la. Equipamento vestido mantém sua identidade, sai dos itens soltos e não ocupa a carga.
- O golpe vem da arma equipada (o maior golpe, se um mod permitir armas em lugares diferentes); sem arma, usa o martelo.
  As frações de defesa de todos os lugares se somam, limitadas a 100%, e multiplicam o dano recebido por `1 − defesa`.
  Capacete e armadura ficam para outra etapa; o catálogo aceita outros nomes de lugar sem mudar a simulação.
- Equipado, o Gelmo continua cavando, produzindo e carregando. Desmaiar mantém as peças no corpo. Na luta, a espada acompanha
  o osso da mão e substitui o martelo; no trabalho, fica guardada junto ao quadril e o martelo trabalha como antes. O escudo acompanha o antebraço.

**F. Colônia**
- Necessidades: comida, sono, abrigo e ânimo (0 a 100).
- Abaixo de 25, trabalha 30% mais devagar e avisa o jogador.
- Comida: batata-geodo, selvagem ou plantada perto da água. Pesca fica para depois.
- Fome só deixa mais lento; ninguém morre. Comem na fogueira com mesa, ou no estoque.
- Gestão: profissões, turnos, prioridades e metas de estoque.

**G. Água**
- Cada coluna do mapa guarda leito, profundidade e vazão para as vizinhas, a 10 passos/s. Um vão por coluna: túneis valem,
  mas não há dois lençóis de água na mesma coluna.
- O rio entra por uma borda do mapa e sai pela outra. Cavar até o nível 6 leva a água por um canal; um muro a represa.
- Represada, a água sobe no máximo 1 bloco e só alaga as margens mais baixas; do outro lado, o rio baixa.
- Gelmos passam com água até a cintura e desviam da mais funda. Pego por ela, sai nadando até a margem; itens boiam até lá.
- Na obra dentro da água funda, a pedra é solta de cima e afunda até o lugar.
- A plantação precisa de água de verdade a até 6 blocos: canal serve, e se ele secar ela para de crescer.
- Ficam para depois: enchente, correnteza que empurra, comporta, roda d'água e o efeito nos inimigos.

## Apoio e desabamento

- Um bloco sobre outro bloco apoiado também está apoiado, em qualquer altura.
- Em balanço, avança até 3 blocos na horizontal além de uma coluna firme. Pendurado por cima não vale.
- Mais longe que isso, a obra espera com o motivo "sem apoio"; o que já existe e perde o apoio cai.
- Vale para o terreno também: um túnel largo demais desaba.
- O bloco que cai vira material no chão: o talhado volta inteiro, a pedra vira 4 cascalhos.
- Árvore ou rocha sobre o que caiu vira o material dela. Posto sem chão se desfaz e solta o conteúdo.
- Quem estava em cima cai junto. O tombo é só simbólico, nunca punitivo (decisão): de 3 blocos ou mais, ou com um
  bloco na cabeça, o Gelmo fica tonto por 2,5 s e continua o que fazia, sem perder nada.

## Prioridades de trabalho

- Ordem de escolha: ordem direta, urgente, prioridade do tipo de trabalho e, no empate, a mais perto.
- Tipos: construir, produzir, transportar, cavar, cortar, colher fibra, plantar, colher batata.
  Níveis: alta, normal, baixa, parado. Começa tudo em normal, menos construir e colher batata, em alta.
- Tarefa que não pode ser feita agora não segura as de prioridade menor.
- Urgente se marca sobre obras ou postos e vale até para um tipo parado. No posto, vale para o abastecimento.
- Mudar a prioridade não interrompe quem já começou.

## Batata-geodo e fome (valores iniciais, a ajustar)

- Batata selvagem: cerca de 70 pés no mapa, a até 6 blocos da água. Rende 2 batatas em 3 s e rebrota em 8 min.
  Cada colheita é uma ordem do jogador.
- Batata plantada: terra livre a até 6 blocos da água. Gasta 1 batata por pé, uma vez só; cada pé rende 3 a cada 8 min.
  Uma batata por Gelmo fica guardada: abaixo disso o plantio espera e mostra o motivo.
  A colônia colhe a plantação sozinha até ter 10 batatas por Gelmo; depois elas esperam no pé. A selvagem é sempre manual.
- Saciedade de 0 a 100, cai 6 por minuto. Uma batata devolve 60: cada Gelmo come 1 a cada 10 min.
- Em 40 ou menos, o Gelmo termina a tarefa atual e vai comer a batata livre mais próxima (3 s). Ordem direta vem antes.
- Abaixo de 25 fica com fome: anda e trabalha 30% mais devagar, avisa, e o cristal do peito enfraquece. Zero não mata.
- Sem comida ou sem caminho até ela, volta ao trabalho, mostra o motivo e procura de novo a cada 10 s.
- A partida começa com 8 batatas.
- Fogueira com mesa (3x4): custa 8 cascalhos e 3 lenhas. Seis assentos e lugar para 16 batatas, que a colônia abastece sozinha.
  Quem pega a batata a até 30 blocos dela vai comer sentado, e a refeição rende 25% a mais.
  Sem mesa perto, sem assento livre ou sem caminho, come onde está.

## Coração, camas e nascimento (valores iniciais, a ajustar)

- O Coração já está no mapa no começo, com uma lasca. Solta outra a cada 4 min e guarda até 2.
  Não se desmonta nem se cava embaixo dele; se o chão ceder, ele se assenta no lugar firme mais próximo.
- Cama (1x2): 2 lenhas e 3 fibras. Conta quantos Gelmos cabem na colônia e serve para os feridos se recuperarem; ninguém dorme ainda.
- Forja (3x2): 4 blocos de pedra e 2 barras de cobre. Com 4 batatas, 4 cascalhos e 1 lasca, um Gelmo molda outro em 20 s.
- Só nasce alguém com cama livre e se sobrar ao menos 1 batata para cada um, já contando o novo.
  Enquanto não dá, a forja mostra o motivo, não recebe material, e a batata que está nela pode ser comida.

## O primeiro Oco (valores iniciais, a ajustar)

- Por enquanto só vem quando chamado (F9). Entra pela borda norte ou sul, anda a 2 blocos/s e tem 250 de vida.
- Contorna obstáculos quando compensa; senão derruba, a 10 de dano/s: porta de madeira 100, com ferragens 250, portão 600,
  bloco talhado 360 cada, posto 150. Do que ele derruba, metade do material se perde. O dano fica; para consertar, desmonte e refaça.
- Água funda o detém. Sem caminho por 60 s, a névoa se desfaz. Água rasa o atrasa pela metade.
- Leva 4 s para arrancar o Coração e foge a 1,3 bloco/s, sem revidar. Se sair do mapa com ele, a partida acaba.
  Derrotado, larga o cristal; os Gelmos o devolvem à caldeira sozinhos, com urgência. Vazia, ela não solta lascas.
- Gelmos a até 12 blocos largam o trabalho e lutam com o martelo (8 a cada 0,9 s). Se ele estiver arrancando ou levando
  o Coração, o alarme chega a 40 blocos. Ordem direta do jogador vem antes da luta; botão direito no Oco manda atacar.
- Gelmo tem 100 de vida; o Oco tira 10 a cada 1,2 s. Em zero, desmaia por 15 s e vai para uma cama livre, onde se recupera
  em 40 s. Sem cama, descansa no chão e volta com 60 de vida. Ninguém morre.
- Com martelo, um Gelmo sozinho perde e três vencem. Sozinho com espada ainda perde; com espada e escudo vence.

## Economia da pedra

- 1 bloco talhado = 4 cascalhos. Um Gelmo talha no estrado em 4 s.
- O Gelmo carrega 4 cascalhos; com cesto, 8 (o cesto depende dos equipamentos, etapa 6).
- Cavar 1 bloco de pedra do chão: 4 cascalhos (rende 1 para 1).
- Rocha externa: 6 cascalhos por bloco de volume (rende mais, mas acaba).
  Por enquanto, volume = escala da rocha no mapa.
- Cavar terra: 1 cascalho a cada 4 blocos, em média.
- Cascalhos caídos juntos viram um monte só, de até 8.

## Madeira, fibra e ferro (valores iniciais, a ajustar)

- Pinheiro: 4 lenhas, 5 s. Carvalho: 6 lenhas, 7 s. Variam com o tamanho.
- Plantar árvore não pede semente: o jogador marca a área, em grama ou terra, e os Gelmos plantam (3 s por árvore).
  Pinheiro cresce em 10 min, a 3 blocos de outra árvore; carvalho em 15 min, a 5 blocos.
  A muda não barra o caminho nem pode ser cortada; sob um teto, ela espera para crescer.
- Arbusto: 3 fibras. Tufo de capim: 1 fibra.
- Cobre: veios comuns e rasos, metade à vista nos paredões, em verde. 2 minérios por bloco.
- Ferro: mais fundo, só um veio em cada quatro à vista. 2 minérios por bloco.
- Bancada: custa 3 lenhas. 3 fibras viram 1 corda em 8 s.
- Fornalha: custa 4 blocos de pedra e 2 lenhas. 2 minérios e 1 lenha viram 1 barra: cobre em 15 s, ferro em 20 s.
  O jogador escolhe o metal com um clique na fornalha; trocar devolve ao chão o material que não serve mais.
- Carga por viagem: 2 lenhas ou barras; 4 fibras, cordas ou minérios.
- Desmontar um posto devolve o custo inteiro.

## Ponte de corda

- Liga dois pontos de chão firme, em qualquer direção, com até 32 blocos. Subida de no máximo 1 a cada 3 blocos.
- Custa 1 corda a cada 4 blocos, entregue na ponta que a colônia alcança. Montagem: 0,6 s por bloco.
- Precisa de caminho livre: sem terreno, árvore ou água na altura dela.
- Se uma ponta perde o chão, ou um bloco corta o caminho, a ponte cai e devolve as cordas.

## Postos

Estrado, bancada, bancada do armeiro, fornalha, fogueira, cama, forja, portas e Coração são o mesmo sistema ("posto"), descrito em `mods/base/postos.json`.
Os demais números ficam em `blocos.json`, `itens.json` e `plantas.json`.
`sobEncomenda: true` ativa a fila do jogador; ausente, conserva a produção contínua. Equipamentos usam
`equipamento: { "lugar": "mao_d", "golpe": 16, "defesa": 0 }` em `itens.json`; defesa é uma fração de 0 a 1.

## Problema nº 1: trabalhador que trava ou ignora ordem

**Regra:** nenhuma ordem some em silêncio. Ela é executada, fica em espera com motivo visível,
ou é cancelada pelo jogador.

1. Quadro central de tarefas. Estados: livre, reservada, em execução, bloqueada, concluída.
2. Antes de aceitar: checar caminho, material, ferramenta e espaço.
3. Reserva de item, destino e posição de trabalho, com validade de 10 s renovada enquanto houver
   progresso. Dois Gelmos não disputam o mesmo item.
4. Terreno mudou: recalcular só os caminhos que passam pelo trecho alterado.
5. Sem progresso por 3 s: novo caminho. 6 s: outra posição de trabalho.
   10 s: soltar as reservas, devolver a tarefa e pegar outra.
6. Tarefa bloqueada é testada de novo quando o motivo muda, ou a cada 15 s.
7. Ordem direta responde em até 0,2 s, com som e marcador no chão.
8. Ícone sobre a cabeça + texto: "sem caminho", "falta corda", "estrado cheio", "sem ferramenta".
   Clicar leva a câmera ao problema.
9. Construção: recusar passo que prenda o Gelmo ou isole o resto da obra.
   Se ficar preso, ele cria uma escada provisória.

**Teste de aceitação:** 50 Gelmos, 500 tarefas, terreno mudando. Nenhum parado mais de 10 s sem
motivo visível; nenhuma reserva órfã.

**Diferencial:** uma colônia que obedece e se explica, onde a água que alimenta o povo também
defende o castelo.

## Ordem de construção
1. Terreno, 5 Gelmos e as ordens ir, pegar e largar.
2. Cavar, estrado e construir, já com o teste de travamento.
3. Bancada, fornalha e corda.
4. Batata-geodo selvagem, fome e comer no estoque; fogueira com mesa; Coração, camas e nascimento na forja;
   plantação. Detalhes em `identidade-forja-de-cristal.md`.
5. Água dinâmica.
6. Equipamentos, armadilhas e invasões, com o roubo do Coração.
