# Mecânicas de Pedravento

Decisão: a função do Gelmo vem do equipamento que ele usa, não de uma profissão fixa.

## Salvar e carregar

- F5 salva a partida em `user://salvamentos`, sempre num arquivo novo: nenhum salvamento manual é apagado sozinho.
- F6 abre a lista com nome, dia e data. Carregar abre a partida escolhida numa cena nova; Apagar pede confirmação.
  A simulação espera enquanto a lista está aberta. Arquivo inválido mostra o erro e conserva a partida atual.
- Cada amanhecer gera um salvamento automático; ficam os três últimos, além dos manuais. O aviso confirma: "Partida salva".
- O retrato acontece entre ticks. Compactação e disco ficam em segundo plano, e fechar a janela espera a gravação terminar.
- Na tela de fim, "Carregar o último salvamento" aparece quando há um disponível. A câmera também é restaurada.
- Formato, inventário de estado, API e conferências: `docs/salvamento.md`.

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
  O formato fica em `mods/base/formas.json`, separado do material (`blocos.json`). Já se constroem: inteiro, duplo, escada, meio-arco e coluna (tecla B, de novo para trocar; R gira).
  `cheias` é uma lista de faces para a peça toda, ou uma lista por célula, na ordem de `celulas`.
  Peça de várias células é uma coisa só: gira, entra e sai inteira, e cavar qualquer parte devolve todos os blocos.
  Se gasta mais de um bloco, eles chegam um por viagem e a peça aparece inteira no último; cancelar devolve os que já chegaram.
  Arrastar faz uma fileira. A escada arrastada no sentido da subida vira um lance, com blocos comuns preenchendo embaixo.
  Se uma parte não couber, nada é marcado, e a prévia fica vermelha com o motivo.
  Escada de pedra: os Gelmos entram pela frente ou por trás, nunca de lado; iguais lado a lado formam uma escada larga.
  Quem está carregado sobe um bloco comum na metade da velocidade; na escada, na velocidade normal. O caminho leva isso em conta.
  Nos degraus não cabe item nem posto. Os Ocos passam por cima dela como por qualquer bloco.
  Meio-arco (1x1x2, 2 blocos): a curva fica na célula da frente, a de trás é maciça; o topo é plano e sustenta o que vai em cima.
  Dois, ponta com ponta, fecham um arco sobre um vão de 2. Bloco embaixo da ponta não sustenta a peça.
  Coluna (1 bloco por segmento): fuste octogonal de 0,73, com base e capitel de 0,2 só onde a pilha começa e termina.
  Ocupa a célula inteira para a passagem; só se apoia em cima e embaixo.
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

### Bancada do armeiro: espada, escudo, capacete e armadura

- Bancada do armeiro (3x2): 4 lenhas, 2 blocos de pedra e 1 barra de ferro. Marca-se com F2, como os outros postos.
- Espada: 2 barras de ferro + 1 lenha, 20 s. Golpe 16, no lugar `mao_d`.
- Escudo: 1 barra de ferro + 2 lenhas, 15 s. Evita 30% do dano recebido, no lugar `antebraco_e`.
- Capacete: 1 barra de ferro + 1 barra de cobre, 15 s. Evita 10% do dano recebido, no lugar `cabeca`.
- Armadura: 3 barras de ferro + 2 fibras, 30 s. Evita 25% do dano recebido e reduz a velocidade de andar em 10%, no lugar `peito`.
- Cada peça ocupa uma pilha e uma carga de 1. Custos, tempos, golpe, defesa, lentidão e lugar no corpo vêm dos JSONs do mod.
  O martelo habitual continua disponível para trabalhar e tem golpe 8; sua definição está em `itens.json`, sem receita ou entrega própria.
- Clicar na bancada abre o painel com o custo, tempo e efeitos de cada peça (golpe, defesa e lentidão), mais e menos, quantidades pendentes e a fila em ordem de produção.
  O fundo é quase opaco; as quatro peças ficam juntas num painel do tamanho do conteúdo, posicionado dentro da tela mesmo ao clicar perto da borda. A fila tem rolagem própria.
  Mais acrescenta uma peça ao fim; menos cancela uma peça do último pedido pendente daquele tipo. Também se pode encomendar antes de a montagem acabar.
- A bancada só recebe material e trabalha para o primeiro pedido da fila. Guarda apenas os ingredientes da próxima peça, inclusive
  quando a carga normal da viagem seria maior. As quatro receitas usam as mesmas duas entradas (`1` e `2`), adaptadas aos ingredientes do pedido atual.
  Sem pedido, não puxa barras, lenha nem fibra. Os demais postos continuam com produção contínua.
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
  As quatro peças podem ser vestidas juntas: a espada dá golpe 16, e escudo, capacete e armadura somam 65% de defesa (cada golpe de 10 tira 3,5 de vida).
- `equipamento.lentidao` é opcional (padrão 0), uma fração finita de 0 a 1 validada no catálogo. Soma entre peças, limitada a 100%,
  e multiplica somente o deslocamento ao andar por `1 − lentidao`, inclusive ao carregar, subir escadas e perseguir na luta.
  Combina com o ritmo da fome; não muda trabalho, intervalo dos golpes, nado nem queda. Tirar a peça restaura a velocidade imediatamente.
  A passada animada usa a velocidade realmente percorrida, acompanhando essa redução.
- No teste de duelo em terreno plano, um Gelmo sozinho com o conjunto completo vence um Oco com **61,50 de vida** (11 golpes recebidos de 3,5),
  em vez dos aproximadamente 58 estimados. Os valores de vida, golpe, defesa e intervalo não foram alterados para ajustar o resultado.
- Equipado, o Gelmo continua cavando, produzindo e carregando. Desmaiar mantém as peças no corpo. Na luta, a espada acompanha
  o osso da mão e substitui o martelo; no trabalho, fica guardada junto ao quadril e o martelo trabalha como antes. O escudo acompanha o antebraço.
  Capacete e armadura acompanham os ossos `cabeca` e `peito`. São desenhos originais por código: calota facetada com friso de cobre cobrindo a casca de pedra,
  sem pala sobre os olhos, e colete com abertura frontal para o cristal e a barba de gelatina. No chão, o capacete fica em pé e a armadura deitada, com a mesma abertura.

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
- Nas peças, o apoio só passa por faces cheias dos dois lados (`cheias` em `formas.json`); cubos e terreno fecham todas.
  A escada se apoia por baixo e pelas costas, mas não segura nada em cima nem dos lados.
- Passar o apoio pela face da ponta de um meio-arco custa 2, encostada em outro meio-arco ou num bloco comum.
  Com dois pilares o arco fica de pé; tirando um, a célula maciça do outro lado fica a 4 e cai.
- Pendência: desconto de balanço do arco (saída B) a decidir; ideia: o que fica em cima de um arco completo conta
  como apoiado a 0, para permitir pontes e aquedutos com arcos em série.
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

- A partida começa no início do dia 1. O calendário deriva dos ticks: 13 minutos de dia, 2 de entardecer e 5 de noite.
  O relógio no alto mostra o dia, a fase e o tempo até o próximo ataque. A luz passa suavemente do dia conhecido para o laranja e o azul da noite;
  enquanto não há tochas, a iluminação ambiente permite jogar. O Environment é duplicado antes de mudar; o sol varia só um grau, sem chegar perto do horizonte.
- Os ataques vêm nas noites 3, 5, 7, 9 e assim por diante: 1, 2, 3, 4 Ocos, mais um por ataque até o limite de 8.
  O primeiro começa aos 55 minutos. Entram um a cada 15 segundos, contando do início da noite; nas noites 3 e 5 usam um lado, da 7 em diante usam dois.
  Os tempos e a progressão estão em `mods/base/invasoes.json`, carregados e validados pelo catálogo.
- Sessenta segundos antes, o aviso informa a quantidade e os lados. Norte é z menor, sul z maior, oeste x menor e leste x maior.
  A escolha é determinista por ataque, entre bordas com chão livre e água rasa, com o lado anunciado mantido até a entrada.
  Clicar no aviso mostra a entrada; em ataques por dois lados, cliques sucessivos alternam as bordas.
  Se não há bordas suficientes, a onda espera com o motivo visível até o amanhecer. Se o ponto anunciado estiver tampado ou ocupado,
  entram pelo lugar livre mais perto na mesma borda; só a borda inteira fechada os faz esperar. Sempre há pelo menos 15 segundos entre chegadas; o que não entrar até o amanhecer é cancelado.
- No amanhecer, os Ocos da onda sem o cristal se desfazem em névoa e as entradas pendentes são canceladas.
  O portador continua fugindo até cair ou sair do mapa. F9 continua chamando um Oco de teste pela borda norte ou sul, de dia ou à noite,
  e esse Oco não se desfaz no amanhecer. Todos andam a 2 blocos/s e têm 250 de vida.
- F10 pula para o próximo início de entardecer. Só desloca o calendário; não avança fome, crescimento, tarefas, água ou golpes.
  Cruzar um amanhecer com esse pulo aplica o mesmo cancelamento e a mesma névoa. Apenas `InicioDeJogo` liga o calendário;
  uma colônia criada diretamente continua sem ataques automáticos.
- Contorna obstáculos quando compensa; senão derruba, a 10 de dano/s: porta de madeira 100, com ferragens 250, portão 600,
  bloco talhado 360 cada, posto 150. Do que ele derruba, metade do material se perde. O dano fica; para consertar, desmonte e refaça.
- Água funda o detém. Sem caminho por 60 s, a névoa se desfaz. Água rasa o atrasa pela metade.
- Leva 4 s para arrancar o Coração e foge a 1,3 bloco/s, sem revidar. Se sair do mapa com ele, a partida acaba.
  Derrotado, larga o cristal; os Gelmos o devolvem à caldeira sozinhos, com urgência. Vazia, ela não solta lascas.
- Um só Oco pode carregar o cristal, mesmo se dois terminarem de arrancar no mesmo tick. Os demais escoltam o portador,
  procuram lugares diferentes ao redor dele e enfrentam Gelmos a até 4 blocos dele ou que os ataquem.
  Se ele cai, voltam a buscar o cristal no chão. Reservam o próximo passo entre si e cedem passagem, inclusive na volta pela porta;
  a busca reutiliza seus buffers quando o alvo muda.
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
