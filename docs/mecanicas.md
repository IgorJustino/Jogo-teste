# Mecânicas de Pedravento

Decisão: a função do Gelmo vem do equipamento que ele usa, não de uma profissão fixa.

## Salvar e carregar

- F5 salva a partida em `user://salvamentos`, sempre num arquivo novo: nenhum salvamento manual é apagado sozinho.
- F6 abre a lista com nome, dia e data. Carregar abre a partida escolhida numa cena nova; Apagar pede confirmação.
- O jogo abre no menu inicial: Continuar (último salvamento), Novo mundo, Abrir partida salva, som, sombras e Sair.
- Esc guarda a ferramenta, fecha janelas e solta a seleção; sem nada disso, pausa e abre o menu. Sair por ele oferece salvar antes.
- Modo debug, ligado nesse menu: criar qualquer inimigo do catálogo ou um Gelmo onde clicar, construir na hora e sem material, e ir para o entardecer. F9 e F10 só valem com ele ligado. Ele não vai para o salvamento.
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
- Armazém (`base:deposito`, tecla P): o único, 2x2, por 2 toras. Guarda qualquer item, um tipo por vez, e toma a forma do que está dentro: toras entre estacas, caixa para material solto, pilhas para o resto. Vazio, é só o estrado e aceita outra coisa. É um caixote fechado: os Gelmos dão a volta e alcançam o que está nele por qualquer lado.
  Cabem 9 toras, 4 pedras, 100 de cascalho, minério, fibra ou flechas, e quatro pilhas dos outros itens (80 de fruta, legume ou outra colheita). Os Gelmos enchem o que já tem aquele item antes de ocupar um vazio. A caixa que chega a 100 cascalhos vira ali mesmo uma pilha de 4 pedras, sem ninguém talhar.
  Só não entram as lascas e o cristal do Coração e as colmeias (`foraDoArmazem`, em `itens.json`). Os guardadores antigos (estrado 4x4, armazém 4x4, depósito de madeira, estrado de barras, caixa de flechas e armeiro) continuam nas partidas salvas, mas saíram do menu (`antigo`, em `postos.json`).
  As pilhas mostram a quantidade, e cada camada de pedras, tábuas ou barras cruza a de baixo (só visual).
- A pedra talhada mede 2x1x1 em todo lugar: no muro, no chão, no estrado, no armazém e na mochila. Num lugar cabem 2 por camada, em 2 camadas.
- Tora é a antiga lenha: o id continua `base:lenha`, e ela ainda serve de combustível.
- Serraria 3x3 (F7): custa 4 toras e 1 pedra. 1 tora vira 4 tábuas em 6 s; para com 32 tábuas esperando. Toras de um lado, tábuas do outro, cavalete comprido no meio; quem serra fica na frente, fora das pilhas.
- O que um posto produziu vai para onde se guarda quando já dá uma viagem cheia: 8 tábuas.
- Lugar de posto que guarda cascalho, minério ou fibra tem uma caixa de 1,5 bloco de altura. Cabem 100, com 4 níveis de cheio à vista. Os Gelmos dão a volta nos lugares de guardar, e só passam por cima se não houver outro caminho.
- Terra não vira bloco, mas solta um pouco de cascalho (ver economia da pedra).

**C. Construção**
- Jogador desenha a planta; Gelmos trazem o material e montam de baixo para cima.
- Blocos: inteiro, duplo, escada, arco, coluna, tábua, viga.
  O formato fica em `mods/base/formas.json`, separado do material (`blocos.json`). Já se constroem: inteiro, duplo, escada, meio-arco, coluna, ameia (simples, dupla e de canto), parapeito e
  mão-francesa (tecla B, de novo para trocar; R gira).
  `cheias` é uma lista de faces para a peça toda, ou uma lista por célula, na ordem de `celulas`.
  Peça de várias células é uma coisa só: gira, entra e sai inteira, e cavar qualquer parte devolve todos os blocos.
  Se gasta mais de um bloco, eles chegam um por viagem e a peça aparece inteira no último; cancelar devolve os que já chegaram.
  Arrastar faz uma fileira. A escada arrastada no sentido da subida vira um lance, com blocos comuns preenchendo embaixo.
  Clicar na lateral de um muro põe a peça naquela altura, em balanço; a peça comprida encosta pela ponta que couber.
  Blocos embaixo só entram na obra quando a peça cairia sem eles.
  Se uma parte não couber, nada é marcado, e a prévia fica vermelha com o motivo.
  Escada de pedra: os Gelmos entram pela frente ou por trás, nunca de lado; iguais lado a lado formam uma escada larga.
  Quem está carregado sobe um bloco comum na metade da velocidade; na escada, na velocidade normal. O caminho leva isso em conta.
  Nos degraus não cabe item nem posto. Os Ocos passam por cima dela como por qualquer bloco.
  Meio-arco (1x1x2, 2 blocos): a curva fica na célula da frente, a de trás é maciça; o topo é plano e sustenta o que vai em cima.
  Dois, ponta com ponta, fecham um arco sobre um vão de 2. Bloco embaixo da ponta não sustenta a peça.
  Coluna (1 bloco por segmento): fuste octogonal de 0,73, com base e capitel de 0,2 só onde a pilha começa e termina.
  Ocupa a célula inteira para a passagem; só se apoia em cima e embaixo.
  Alto do muro: a frente (o lado de fora) fica no norte na rotação 0; ameia dupla e parapeito se estendem ao longo do muro, no x.
  Ameia (1 pedra; dupla também, 1): caixa até 0,6, beiral de 0,19 para fora e topo inclinado de 0,75 a 1,43 (a dupla em duas
  águas). As três chegam à mesma altura, 1,43. O que passa da célula é só desenho, e o beiral só aparece com a célula da frente vazia.
  Ninguém pisa nela, e nada vai em cima: a obra é recusada com "a ameia não aceita nada em cima".
  A de canto tem beiral para os dois lados de fora. A cobertura contra flechas fica para quando houver arqueiros.
  Escadas de canto (fora e dentro, 1 bloco): viram o lance na quina; sobe-se por dois lados e sai-se pelos mesmos dois.
  Escada em caracol (1 bloco): entra-se por um lado e sai-se em cima pelo lado a 90°.
  Ponta redonda e quina redonda (2 blocos, 2 de comprimento) e quarto de volta (1): fecham muros e torres.
  Bloco de toras (1x1x2, 2 toras): quatro toras, deitadas ou em pé (R passa pelos quatro lados e depois levanta); pisa-se e apoia-se como num bloco.
  Parede fina de madeira (3 tábuas, 2 de altura): fica na borda da célula, não dentro dela; R escolhe uma das quatro bordas.
  A primeira tábua monta a estrutura, que já fecha a passagem; as outras duas fecham a parede. Arrastar segue a linha da borda.
  Do outro lado e na mesma célula pode haver bloco, piso ou objeto; duas paredes na mesma borda e alturas não; objeto grande não se parte ao meio.
  Piso fino (1 tábua ou 1 bloco de pedra): placa no chão da célula, na altura do topo do bloco ao lado, e serve de andar de cima.
  Apoia-se em bloco embaixo ou ao lado, em parede embaixo, ou avança até 3 pisos além de um que esteja apoiado. A parede se apoia em bloco, piso ou outra parede.
  Sem apoio, cai e o material fica no chão. Bloco posto em cima de um piso suspenso não se apoia nele, e posto continua só no chão firme.
  Parede e piso saem com Ctrl + botão direito, na hora, e devolvem o material. Os inimigos derrubam a parede fina (dano não é salvo).
  Flechas e pedradas ainda atravessam a parede fina.
  Parapeito (2 blocos): parede de 1/3 rente à fachada até 0,45, e daí uma consola curva para dentro até o topo cheio.
  Ninguém pisa nele; o topo segura o que vai em cima.
  Mão-francesa (1 bloco): placa de 1/3 presa pelas costas num muro ou na rocha, com a ponta para fora; sem muro atrás,
  a obra é recusada com "a mão-francesa precisa de um muro atrás". O vão embaixo dela e da curva do arco não é preenchido.
- Portas (as tábuas são valor inicial). Gelmos passam sozinhos; os Ocos precisam derrubar.
  Trancada, nem os Gelmos passam: quem precisava dela mostra "porta trancada no caminho", e ninguém monta escada para pular o muro.
  Ficam no nível do chão; o muro desenhado por cima pula o vão e fecha a verga.
  - Todas têm 2 de largura e 3 de altura, numa folha só, e ocupam só o vão, também em obra. A silhueta é a própria porta.
  - Madeira: 16 tábuas, sem nenhum ferro.
  - Com ferragens: 16 tábuas e 2 barras de ferro.
  - Portão reforçado: 16 tábuas e 4 barras de ferro.

**D. Produção (valores iniciais)**
- 15 fibras -> 1 corda (bancada)
- 20 fibras -> 1 tecido (bancada; ainda sem uso)
- 10 minérios de cobre + 1 tora -> 1 barra de cobre (forno de pedra, 15 s)
- 10 minérios de ferro + 1 tora -> 1 barra de ferro (forno de pedra, 20 s)
- Na fundição, a mesma quantidade rende 2 barras: cobre em 20 s, ferro em 26 s
- Depois: 1 barra de cobre + 1 cristal ciano -> 1 liga de cristal (fornalha; nome a decidir), para canhões, sentinelas e estágios do Coração
- 2 cristais + 1 barra -> 1 núcleo de cristal (oficina)

**E. Equipamento define a função**
- Uma bancada por função (decisão); os custos entram junto com os primeiros Ocos:
  - Armeiro: espada, escudo, armadura e capacete. Principalmente ferro.
  - Lanceiro: lança e roupa de fibra. Tora, fibra e pouco metal.
  - Arqueiro: arco. Tora e corda.
  - Besteiro: besta. Tora, corda e ferro.
- Cavaleiro: espada + escudo, segura a linha.
- Lanceiro: lança e roupa de fibra, a defesa barata do começo.
- Arqueiro: arco, alcance 18, tiro rápido.
- Besteiro: besta, alcance 24, lento, atravessa o primeiro Oco. "Fura armadura" espera um inimigo com armadura.
- Artilheiro: canhão de cristal com núcleo, dano em área, alcance 14.
- Armadilhas: estacas, rede e fosso com tampa. Rearmadas por Gelmos.

### Bancada do armeiro: espada, escudo, capacete e armadura

- Forja (`base:armeiro`, 3x2; antes era a bancada do armeiro): 4 toras, 1 bloco de pedra e 1 barra de cobre, para o primeiro conjunto não depender do ferro. Marca-se com F2, como os outros postos.
- A peça toma forma em cima da bigorna, com a silhueta do que falta. Ninguém pisa na forja; pronta, a peça vai para um armazém.
- Espadas, arcos, bestas, lanças, escudos e capacetes ficam num armazém, 4 por vez, um tipo em cada; quem veste tira uma peça só.

### Sentinela de cristal
- `base:sentinela`, 1x1 e quase 3 de altura: 4 toras. Fica no menu Defesa e precisa de espaço livre em cima.
- Atira sozinha a cada 1,5 s, 10 de dano, a até 14 blocos, só no que enxerga: bloco e porta tapam. Escolhe como o arqueiro: quem mexe no Coração, depois o mais perto, e ninguém que já vá cair.
- Gasta lascas de cristal: cabem 4, de qualquer cor, com 10 tiros cada. Os Gelmos trazem sozinhos, também para completar. Vazia, avisa "sem lascas de cristal".
- As lascas do tronco mostram a carga. Desmontada, devolve as que não foram usadas; derrubada, metade.
- A árvore-mãe sustenta 2, 4, 6 e 8, conforme o tamanho dela. As obras também contam.

### Arqueiro: arco, flecha de pedra, bancada e caixa
- Bancada do arqueiro (`base:bancada_arco`, 3x2): 4 toras, 4 tábuas e 2 cordas. Por encomenda: arco (1 tora e 2 cordas, 20 s). Também faz o chapéu de ferro (1 barra de ferro, 10 s) e o gibão (1 barra de ferro e 5 tecidos, 10 s), para o conjunto "Arqueiro" sair todo da mesma bancada.
- Flechas: 100 por armazém.
- Arco: alcance 18, um tiro a cada 2 s, dano da flecha (pedra: 16, medido em simulação). Cada bloco de altura acima do alvo soma 1 de alcance, até 6. Ocupa as duas mãos: vestir o arco tira espada e escudo, e vice-versa.
- A flecha de pedra não acaba (`semFim` em `itens.json`) e não se fabrica: com a aljava vazia o arqueiro atira com ela. As de cobre, ferro, liga e mel são um bônus gasto: a aljava leva 20 de um tipo, e ele vai buscá-las sozinho quando não há Ocos: é a única exceção ao "equipado só luta". Não vai a um monte com um Oco a 8 blocos.
- Alvo: quem mexe no Coração, depois o mais perto; ninguém atira em quem já vai cair com as flechas que estão no ar. Bloco e porta tapam a visão; a ameia encostada no arqueiro e a beira do piso dele, não: ele se debruça para acertar quem está ao pé do muro.
- Mandar um arqueiro a um lugar o deixa de guarda ali: atira só dali e volta para lá depois de se reabastecer. Sem lugar marcado, ele se aproxima até ver o alvo.
- Encostado num Oco, larga o tiro e bate com o martelo (golpe 8). Os inimigos perseguem quem atira, se houver caminho até ele.
- Avisos: "sem flechas", "flechas fora de alcance" e "sem visão do alvo".

### Bancada avançada, besta e flechas de metal
- Bancada avançada (`base:bancada_avancada`, 5x2): 16 tábuas, 4 cordas, 4 barras de ferro e 4 de cobre. Dois Gelmos trabalham ao mesmo tempo, cada um na sua fila: armas à esquerda, flechas à direita. Falta de material de um lado não para o outro.
- Por dentro são dois postos no mesmo canto: o principal e a "ala" (`base:bancada_avancada_flechas`), que não aparece no menu. Nascem, somem, ficam urgentes e se salvam juntos; a janela mostra as duas filas.
- Armas: besta (4 tábuas, 2 cordas e 2 barras de ferro, 30 s) e arco (o mesmo da bancada comum).
- Flechas, 15 s por leva (a de pedra, de 16 de dano, não se fabrica): cobre 22, ferro 32 (20 por leva) e liga 42 (40 por leva: 2 tábuas, 1 barra de ferro e 1 de cobre). Arco e besta usam as mesmas, e quem atira pega a mais forte que houver.
- Besta: alcance 24, um tiro a cada 4 s, 1,8 vez o dano da flecha. Atravessa o primeiro Oco e acerta com metade da força o que estiver em fila até 3 blocos atrás; muro no meio segura.
- A caixa guarda um tipo de flecha por vez. As de outro tipo pedem outra caixa ou ficam no chão.
- As receitas dos cinco conjuntos estão em `plano-receitas-soldados.md`; aqui, as do guerreiro de ferro.
- Espada: 4 barras de ferro + 2 tábuas, 25 s. Golpe 16, no lugar `mao_d`.
- Escudo: 4 barras de ferro + 8 tábuas, 25 s. Evita 30% do dano recebido, no lugar `antebraco_e`.
- Capacete: 4 barras de ferro, 25 s. Evita 10% do dano recebido, no lugar `cabeca`.
- Armadura: 6 barras de ferro, 35 s. Evita 25% do dano recebido e reduz a velocidade de andar em 10%, no lugar `peito`.
- Cada peça ocupa uma pilha e uma carga de 1. Custos, tempos, golpe, defesa, lentidão e lugar no corpo vêm dos JSONs do mod.
  O martelo habitual continua disponível para trabalhar e tem golpe 8; sua definição está em `itens.json`, sem receita ou entrega própria.
- Clicar na bancada abre a janela, embaixo e no meio da tela: abas de metal (campo `aba` da receita), o que a peça da vez precisa e já tem, os conjuntos completos, os botões "Fazer" e a fila peça por peça. Ver "Fila e conjuntos". Também se pode encomendar antes de a montagem acabar.
- A bancada só recebe material e trabalha para o primeiro pedido da fila. Guarda apenas os ingredientes da próxima peça, inclusive
  quando a carga normal da viagem seria maior. As receitas usam as mesmas três entradas (`1`, `2` e `#3`), adaptadas aos ingredientes do pedido atual.
  Sem pedido, a forja e as bancadas de arco não puxam barras, tora nem fibra. Os demais postos produzem sem parar até receberem uma fila.
- Cancelar devolve ao chão o material entregue e larga a carga em trânsito, liberando as reservas. O tempo de trabalho parcial se perde,
  mas os ingredientes só são gastos quando a peça fica pronta. O próximo pedido assume a bancada; cancelar não afeta peças já produzidas.
- Uma peça cabe na saída. Cheia, a bancada espera com "saída cheia"; sem ingredientes, mostra o item e a quantidade que faltam.
  Os avisos aparecem na bancada, no painel e na lista de problemas. Ao mudar o tipo produzido, a peça anterior fica no chão ao lado.
- Com Gelmos selecionados, botão direito na peça do chão ou da saída manda o mais perto buscá-la e vesti-la. Usa a reserva de item
  das outras tarefas; se já estiver reservada, a ordem espera com "item já em uso". Peça desaparecida e caminho impossível também
  deixam a ordem visível com motivo, para tentar de novo ou cancelar com X.
- Uma peça por lugar do corpo: vestir outra no mesmo lugar deixa a antiga no chão. F3 abre a lista de peças dos Gelmos selecionados;
  escolher uma manda tirá-la e largá-la, e "tirar tudo" larga o conjunto inteiro de uma vez. Equipamento vestido mantém sua identidade, sai dos itens soltos e não ocupa a carga.
- O golpe vem da arma equipada (o maior golpe, se um mod permitir armas em lugares diferentes); sem arma, usa o martelo.
  As frações de defesa de todos os lugares se somam, limitadas a 100%, e multiplicam o dano recebido por `1 − defesa`.
  As quatro peças podem ser vestidas juntas: a espada dá golpe 16, e escudo, capacete e armadura somam 65% de defesa (cada golpe de 8 tira 2,8 de vida).
- `equipamento.lentidao` é opcional (padrão 0), uma fração finita de 0 a 1 validada no catálogo. Soma entre peças, limitada a 100%,
  e multiplica somente o deslocamento ao andar por `1 − lentidao`, inclusive ao subir escadas e perseguir na luta.
  Combina com o ritmo da fome; não muda intervalo dos golpes, nado nem queda. Tirar a peça restaura a velocidade imediatamente.
  A passada animada usa a velocidade realmente percorrida, acompanhando essa redução.
- No teste de duelo em terreno plano, um Gelmo sozinho com o conjunto completo vence um Vulto com **83,2 de vida** (6 golpes recebidos de 2,8).
- Equipado, o Gelmo só luta. Com qualquer peça de combate no corpo ele não cava, constrói, produz, planta nem carrega; ainda anda, come,
  descansa e troca de peça. As tarefas do quadro ficam livres para os colegas; se todos estiverem equipados, a lista de problemas avisa.
  Mandá-lo pegar algo deixa a ordem esperando com "equipado só luta: tire o equipamento (F3)". Parado, aparece "de guarda".
  Tirar a última peça o devolve ao trabalho. `equipamento.ferramenta: true` marca o que não impede o trabalho, como o martelo.
  Isso vale também para devolver o Coração à árvore-mãe: alguém precisa estar sem equipamento.
- Desmaiar mantém as peças no corpo. Na luta, a espada acompanha o osso da mão e substitui o martelo; fora dela, fica guardada
  junto ao quadril. O escudo acompanha o antebraço.
  Capacete e armadura acompanham os ossos `cabeca` e `peito`. São cinco soldados, gerados por `ferramentas/soldados.py` (ver `plano-guerreiro.md`).
  Como a armadura cobre o cristal, a pedra do peito passa a mostrar fome, tontura e ferimento. No chão, o capacete fica em pé e as outras peças deitadas.
- Alcance do golpe: espada, 1 bloco; lança, 2 blocos, segurada com as duas mãos. A 2 blocos ela dá dois críticos, na entrada e na saída do inimigo; encostada, é fraca (`plano-guerreiro.md`). Nenhum golpe atravessa muro ou porta.
- Carga: pedra, toras e tábuas vão amarradas num shoiko, a armação de madeira japonesa; todo o resto vai num cesto de bambu. O que é solto enche o cesto em
  3 fases (pouco, médio e cheio), e a caixa em 4. Item sem recheio (corda, barra, equipamento) aparece com o próprio modelo, na boca do cesto.
- Molde dos recheios: material solto novo não precisa de modelo. Em `itens.json`, `"recheio": { "peca", "cores", "caixa", "brilho" }` escolhe a peça
  (`Pedra`, `Folha`, `Cristal` ou `Redondo`, para batatas e frutas) e de 1 a 5 cores. `caixa: false` deixa o item fora do caixote; `brilho` faz a peça acender.
  Peça nova é uma função em `ferramentas/recheios.py`.
- Detalhe pela distância da câmera: até 30 blocos, modelo completo e animação em todo quadro; de 30 a 80, modelo leve e pose a cada 0,05 s; acima de 80,
  uma malha única de 600 triângulos, sem esqueleto, que só balança. É malha, e não imagem 2D, para continuar certa vista de cima.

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
- A mão-francesa passa o apoio do muro a que está presa sem somar balanço: o bloco em cima dela fica à mesma distância
  do muro, e o balanço vai de 3 para 4 a partir dali. Presa num bloco já em balanço a 2, o de cima fica a 2.
  Por convenção, contam como cheias o baixo do parapeito e a cima da mão-francesa, que encostam só em parte
  (`soNoApoio`: valem para o apoio, mas não escondem a face do vizinho no desenho).
- Pedra construída que perde o último bloco de baixo cai, mesmo presa nos vizinhos (decisão de 31/12/2026). Enfileirada, cai junto com a que estava
  embaixo; sobreposta, encaixada sobre duas, só cai quando as duas se vão. A coluna inteira acima segue a mesma conta.
  O que já nasceu em balanço (varanda, piso, arco) segue os 3 blocos acima, e a mão-francesa fica presa ao muro. O terreno não mudou, mas cavar o chão debaixo de um muro o derruba.
- Mais longe que isso, a obra espera com o motivo "sem apoio"; o que já existe e perde o apoio cai.
- Vale para o terreno também: um túnel largo demais desaba.
- O bloco que cai vira material no chão: a peça talhada volta inteira (1 pedra), a rocha vira 12,5 cascalhos em média.
- Árvore ou rocha sobre o que caiu vira o material dela. Posto sem chão é destruído: solta o que guardava e devolve só
  metade do que custou, arredondada para baixo, como no que os inimigos derrubam. Lanternas e vasos voltam inteiros, a semente do casulo nunca se perde, e a árvore-mãe se assenta de novo.
- Inimigo que perde o chão cai com o mesmo peso dos Gelmos e leva 10 de dano por bloco, a partir de 2. Cada cubo que cai em cima dele tira 15. São números meus, em `Colonia.Quedas.cs`.
- Gelmo que estava em cima cai junto. O tombo é só simbólico, nunca punitivo (decisão): de 3 blocos ou mais, ou com um
  bloco na cabeça, o Gelmo fica tonto por 2,5 s e continua o que fazia, sem perder nada.

## Prioridades de trabalho

- Tudo que se marca entra num setor de obra, escavação, mineração, derrubada, colheita ou plantação. Vai para o setor ativo; sem nenhum, o jogo cria um.
- Níveis: interrompida, baixa, neutra, alta e muito alta. A obra segue o setor, a não ser que receba uma prioridade só dela.
- Ordem de escolha: ordem direta, prioridade e, no empate, a mais perto. O que não pode ser feito agora não segura o resto.
- Só "muito alta" tira um Gelmo do que ia fazer, e nunca quem já está com a mão na massa, carrega algo, cumpre ordem direta ou é de outro setor.
- Gelmo designado trabalha no setor dele e termina antes o que começou. Sem serviço possível ali, ajuda os outros, se a opção estiver ligada.
- Quem está equipado para lutar não é designado.
- Produzir, carregar e colher comida madura não têm setor: a prioridade fica na janela Colônia.
- Marcos: cinco estrelas em `mods/base/marcos.json`. Os objetivos são exemplos.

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
- Fogueira com mesa (3x4): custa 25 cascalhos e 3 toras. Seis assentos e lugar para 16 batatas, que a colônia abastece sozinha.
  Quem pega a batata a até 30 blocos dela vai comer sentado, e a refeição rende 25% a mais.
  Sem mesa perto, sem assento livre ou sem caminho, come onde está.

## Frutas, horta, cogumelos e jardim (valores iniciais, a ajustar)

- Tudo fica em `plantas.json`. Flores, colmeias, mel, cristais, lanternas e vasos: `plano-colmeias-lanternas-vasos.md`.
- Horta: cenoura, beterraba, repolho, tomate e trigo, em terra arada a até 6 blocos da água. Gasta 1 do próprio vegetal por pé e rebrota em 8 min, como a batata. O mapa nasce com 12 pés de cada.
- Cogumelos: vermelho, bege e azul. Só crescem à sombra (perto de uma árvore ou sob um teto) ou no vaso médio.
- Frutíferas: macieira, mangueira, laranjeira, pessegueiro, limoeiro e goiabeira, 5 de cada no mapa. Uma muda cresce em 12 min; carregada, rende 5 frutas em 4 s e volta a dar em 8 min. Cortada, rende 2 toras.
- Saciedade: batata 60, repolho 50, cenoura, beterraba, favo e a maioria das frutas 40, tomate 35, cogumelos 30, limão e trigo 25. Fazer pão e outras receitas fica para depois.
- A comida plantada e a das frutíferas perto da colônia são colhidas sozinhas, dentro do mesmo limite de 10 por Gelmo.
- Na interface: Plantar mostra todas as espécies; Colher tem "comida" e "cristais"; o grupo Jardim tem colmeia, lanternas (R pendura no teto) e vasos.
  Clicar numa colmeia mostra abelhas, favos e flores; o botão direito no chão a leva para lá.

## Coração, camas e nascimento (valores iniciais, a ajustar)

- A partida começa com 3 Gelmos e a árvore-mãe, que guarda o Coração. Ela já tem uma semente; solta outra a cada 12 min e guarda até 2.
  Não se desmonta nem se cava embaixo dele; se o chão ceder, ele se assenta no lugar firme mais próximo.
- Cama (1x2): 8 tábuas e 15 fibras. Conta quantos Gelmos cabem na colônia e serve para os feridos se recuperarem; ninguém dorme ainda.
- Casulo (3x2): 2 toras e 20 fibras, a até 8 blocos livres da árvore-mãe. Com 4 batatas, 12 cascalhos e 1 semente, um Gelmo planta em 5 s;
  o novo cresce sozinho por 4 min e o casulo abre. Os tempos e a distância ficam em `mods/base/postos.json` (`segundos`, `cresce`, `perto`).
- Sem cama na hora de abrir, espera fechado. Sem o Coração na árvore, para e depois continua de onde estava.
  Desmontado, devolve o custo e o que foi plantado; derrubado, devolve metade, mas nunca menos de 1 de cada, então a semente volta.
- Só nasce alguém abaixo do limite da árvore-mãe, com cama livre e se sobrar ao menos 1 batata para cada um, já contando o novo e quem está crescendo.
  Enquanto não dá, o casulo mostra o motivo, não recebe material, e a batata que está nele pode ser comida.

## O primeiro Oco (valores iniciais, a ajustar)

- A partida começa no início do dia 1. O calendário deriva dos ticks. O ciclo tem 12 minutos: 6 de dia, 2 de entardecer e 4 de noite.
  O primeiro dia tem 13 minutos de luz e o segundo, 7 (`primeirosDias`), para o começo ser mais calmo.
  O relógio no alto mostra o dia, a fase e o tempo até o próximo ataque. A luz passa suavemente do dia conhecido para o laranja e o azul da noite;
  enquanto não há tochas, a iluminação ambiente permite jogar. O Environment é duplicado antes de mudar; o sol varia só um grau, sem chegar perto do horizonte.
- Toda noite tem ataque: aos 15 minutos, aos 28 e depois a cada 12. Vem 1 inimigo na 1ª onda, 5 na 4ª, 12 na 8ª, 22 na 16ª, 32 na 25ª, 48 na 50ª e 60 da 70ª em diante, perto de metade Lascas a partir da 6ª;
  o Colosso vem junto, no lugar de um Vulto: 1 da 10ª em diante, 2 da 25ª e 3 da 50ª (aprovado em 30/12/2026);
  o Fundeiro entra na 6ª e a Matriz na 12ª, com 1 de cada (decisão de 31/12/2026), também no lugar de Vultos. Crescem aos poucos: Fundeiros, 2 da 12ª, 3 da 25ª, 5 na 50ª e 6 na 70ª; Matrizes, 2 na 25ª, 3 na 50ª e 4 na 70ª.
  As Lascas que a Matriz arremessa vêm além desses números, mas contam no limite de 30 vivos e precisam cair para a onda estar vencida;
  entre esses pontos, a quantidade sobe aos poucos. Entram um a cada 15 segundos, contando do início da noite; nas ondas com mais de 8, o intervalo encolhe
  para todos entrarem até a metade da noite. Até a 3ª onda usam um lado; da 4ª em diante, dois.
- A vida e o golpe de cada inimigo são fixos (`mods/base/inimigos.json`): Vulto 160 e 8, Lasca 80 e 7, Colosso 600 e 34. A dificuldade vem da quantidade e dos tipos novos (decisão de 30/12/2026).
  Nas ondas com mais de 8, eles vêm em bandos de 6 (`grupo`), um por segundo, com uma pausa entre os bandos. No máximo 30 da onda ficam vivos ao mesmo tempo
  (`vivosAoMesmoTempo`): os outros entram conforme esses caem, e o aviso diz quantos faltam. O aviso da tarde mostra quantos vêm de cada tipo.
  O golpe em muros e portas é o mesmo para todos.
- Uma onda está vencida quando todos os Ocos dela entraram e caíram, ou quando amanhece; se um Oco ainda foge com o Coração, ela espera o desfecho.
  O F10 pula a noite e também conta a onda: é só para teste.
- A árvore-mãe sustenta 10 Gelmos; depois da onda 8, 15; da 16, 20; da 50, 23 (`limitesDeGelmos`). Ela cresce de tamanho junto. No limite, o casulo não recebe semente e diz qual onda falta.
  Quem já nasceu nunca é tirado, mesmo numa partida antiga acima do limite.
- Vencer a onda 25 é a vitória; 50 e 70 são desafio (`metas`). A tela de vitória para o tempo, e o jogador escolhe continuar ou recomeçar.
  Os tempos e a progressão estão em `mods/base/invasoes.json`, carregados e validados pelo catálogo.
- Sessenta segundos antes, o aviso informa a quantidade e os lados. Norte é z menor, sul z maior, oeste x menor e leste x maior.
  Primeiro valem as bordas de onde se chega a pé à árvore-mãe; atrás do rio, só com uma ponte ou se faltar lado.
  A escolha é determinista por ataque, entre bordas com chão livre e água rasa, com o lado anunciado mantido até a entrada.
  Clicar no aviso mostra a entrada; em ataques por dois lados, cliques sucessivos alternam as bordas.
  Se não há bordas suficientes, a onda espera com o motivo visível até o amanhecer. Se o ponto anunciado estiver tampado ou ocupado,
  entram pelo lugar livre mais perto na mesma borda; só a borda inteira fechada os faz esperar. Quem se atrasa não entra junto com o seguinte: o intervalo entre chegadas sempre vale. O que não entrar até o amanhecer é cancelado.
- No amanhecer, os Ocos da onda sem o cristal se desfazem em névoa e as entradas pendentes são canceladas.
  O portador continua fugindo até cair ou sair do mapa. F9 continua chamando um Oco de teste pela borda norte ou sul, de dia ou à noite,
  e esse Oco não se desfaz no amanhecer. Todos andam a 2 blocos/s.
- F10 pula para o próximo início de entardecer. Só desloca o calendário; não avança fome, crescimento, tarefas, água ou golpes.
  Cruzar um amanhecer com esse pulo aplica o mesmo cancelamento e a mesma névoa. Apenas `InicioDeJogo` liga o calendário;
  uma colônia criada diretamente continua sem ataques automáticos.
- Inteligência (regras do desenvolvedor, 31/12/2026; `Colonia.Caca.cs` e `Colonia.Ocos.cs`), igual para todos os tipos:
  - Ao entrar, calcula o caminho mais curto até a árvore-mãe. Sobe degraus de 1 bloco.
  - Gelmo ou sentinela à vista, a até 14 blocos, vem primeiro: ele larga o que faz, até a árvore-mãe, e ataca o mais perto. Muro e porta tapam a visão.
    Só persegue por onde dá para andar; quem está em cima do muro é ignorado por 10 s. Desiste de quem fica 4 s fora da vista ou a mais de 18 blocos.
    Gelmo caído ou se recuperando é deixado em paz. O Fundeiro atira pedras também na sentinela.
  - Sem ninguém à vista, destrói as estruturas de valor a até 3,5 blocos dele: onde se produz, se dorme ou se come, e o que guarda algum item.
    Enfeite, trilho, estrado vazio e colmeia natural, não.
  - Caminho fechado: vai à porta. Com duas portas reforçadas seguidas (ferragens ou portão), procura o ponto em que o muro tem uma camada só; se o muro tiver duas em toda parte, volta à porta.
    Duas portas de madeira ainda contam como o lado fraco. A escolha vem dos custos `CustoDaPorta`, `CustoDaPortaReforcada` e `CustoDoMuro`, em blocos andados.
  - Se um muro novo aparece na frente, ou outro inimigo abre uma passagem, ele refaz o caminho.
  - Terra e rocha do terreno só são cavadas quando não existe outro caminho: preso num buraco, ou com barranco em toda a volta.
- Matriz (31/12/2026, `Colonia.Ninhada.cs`): 120 de vida, 6 por golpe a cada 1,6 s, corpo largo.
  - Arremessa uma Lasca enrolada a até 12 blocos, uma a cada 10 s, com no máximo 3 vivas por Matriz. A bola tira 7 de quem acerta, e a Lasca se abre em 0,9 s onde cair.
    Alvos: Gelmo à vista, depois sentinela, depois a porta ou o muro que fecha o caminho dela, que perde 36. Entre um arremesso e outro ela continua andando ou batendo.
  - Esporos: a até 3,5 blocos dela o Gelmo anda 40% mais devagar e causa 25% menos dano. Duas Matrizes não somam.
  - Sem contar as Lascas, um Gelmo de martelo a vence e sai com uns 40% da vida. Os números ficam em `inimigos.json` (`pedrada` com `cria`, e `poros`).
- Do que está no caminho, derruba a 10 de dano/s: porta de madeira 100, com ferragens 250, portão 600,
  bloco talhado 360 cada, posto 150. Do que ele derruba, metade do material se perde. O dano fica; para consertar, desmonte e refaça.
- Água funda o detém. Sem caminho por 60 s, a névoa se desfaz. Água rasa o atrasa pela metade.
- Leva 4 s para arrancar o Coração e foge a 1,3 bloco/s, sem revidar. Se sair do mapa com ele, a partida acaba.
  Derrotado, larga o cristal; os Gelmos o devolvem à árvore-mãe sozinhos, com urgência. Vazia, ela não solta sementes, e os casulos param de crescer.
- Um só Oco pode carregar o cristal, mesmo se dois terminarem de arrancar no mesmo tick. Os demais escoltam o portador,
  procuram lugares diferentes ao redor dele e enfrentam Gelmos a até 4 blocos dele ou que os ataquem.
  Se ele cai, voltam a buscar o cristal no chão. Reservam o próximo passo entre si e cedem passagem, inclusive na volta pela porta;
  a busca reutiliza seus buffers quando o alvo muda.
- Gelmos a até 12 blocos largam o trabalho e lutam com o martelo (8 a cada 0,9 s). Se ele estiver arrancando ou levando
  o Coração, o alarme chega a 40 blocos. Ordem direta do jogador vem antes da luta; botão direito no Oco manda atacar.
- Gelmo tem 100 de vida; o Vulto tira 8 e a Lasca 7 a cada 1,2 s; o Colosso, 34 a cada 1,7 s. Em zero, desmaia por 15 s e vai para uma cama livre, onde se recupera
  em 40 s. Sem cama, descansa no chão e volta com 60 de vida. Ninguém morre.
- Com martelo, um Gelmo sozinho perde e três vencem. Sozinho com espada vence um Vulto e sai com uns 45% da vida; com escudo, sai melhor.

## Economia da pedra

- 1 item de pedra = 1 pedra de 2x1x1, a peça padrão. O cubo de 1x1x1 também custa 1.
- 100 cascalhos = 4 pedras, quando a caixa enche. Cada pedra vale 25.
- O Gelmo carrega 25 cascalhos, um cesto cheio.
- Cavar 1 bloco de rocha do chão: 12,5 cascalhos em média. Duas células cavadas rendem uma pedra, que cobre duas células de muro.
- Rocha externa: 18,75 cascalhos por bloco de volume (rende mais, mas acaba).
  Por enquanto, volume = escala da rocha no mapa.
- Cavar terra: 3 cascalhos a cada 4 blocos, em média.
- Buraco (tecla C ou o botão da pá): arraste a área, puxe as bordas para o tamanho e a bolinha do meio para a profundidade (R e F também). Até 40 de lado e 24 de fundo.
  Junto vem uma escada de terra pela borda. "Mudar escada" (T) a leva para o próximo lado em que ela cabe, e só ao confirmar (Enter) os blocos são marcados.
  O bloco marcado como degrau vira escada de terra quando o Gelmo o quebra. Se nenhum lado comporta a escada, a tela avisa, e os Gelmos usam a escada provisória.
  Cava-se uma camada de cada vez: a de baixo só começa quando a de cima acaba. Vale para tudo que se manda cavar e se encosta; buracos separados descem cada um no seu ritmo.
  Um bloco sem caminho, parado ou debaixo de uma árvore não segura a camada (`Colonia.Camadas.cs`).
  Plantas em cima do buraco são marcadas para sair, e o toco da árvore cortada sai sem outra ordem.
- Túnel (C de novo ou o botão da mina): um clique põe o molde, de 3 ou 5 de largura, 3 de altura e 2 de fundo, sempre reto. O piso fica na altura do chão da frente. A silhueta é branca, e amarela só na parte que entra na terra.
  As bolinhas esticam sempre de 4 em 4: a da ponta segue em frente, e as da lateral, que correm junto com o cursor, abrem ramais. T alterna descer, reto e subir; F volta um; Enter confirma.
  As rampas são escadas de terra de um lado ao outro do corredor. A altura é sempre 3, até onde um Gelmo alcança do chão. A frente avança fatia por fatia, não por camadas.
  Num cruzamento em que o teto cairia, ficam colunas de rocha segurando (`Escorar`, em `Colonia.Tuneis.cs`).
- Moldes: cada buraco e cada túnel é um setor próprio, com Gelmos, prioridade e andamento, e guarda o desenho (`Molde.cs`). Ele não some quando tudo foi cavado: "Expandir" na aba, ou um clique nele com a ferramenta na mão, traz as alças de volta.
  Ao crescer, o que o jogador construiu lá dentro fica, e a escada do buraco continua a mesma, só mais comprida. "Tirar" apaga só o molde, não a escavação.
- Selecionar Gelmos é no botão direito: clique num deles (Shift soma) ou arraste um retângulo. O esquerdo solta a seleção. Sem Gelmo escolhido, segurar o esquerdo abre um retângulo que pega obras marcadas e construções. Com obras escolhidas, o painel oferece desmarcar (Delete também). As áreas de cavar, cortar e colher são uma folha fina no chão.
- Pedra em cima de pedra marcada: a silhueta é a pedra de verdade, e o cursor para nas obras marcadas, então dá para empilhar sem esperar a de baixo.
- Ordens diretas: ao selecionar um Gelmo aparece em cima dele o nome e, se carrega algo, o item e a quantidade (`BalaoDoItem.cs`). Com Gelmos escolhidos, o botão direito no chão manda ir; num armazém ou monte, pegar; num inimigo, atacar. Bancadas e obras continuam abrindo. O clique esquerdo ou Esc solta a seleção.
  O que foi pego por ordem fica na mão até outra ordem. Com Gelmos escolhidos, clicar no ícone de um serviço no mapa (túnel, cavar, minerar, cortar, colher, plantar, obra) os designa para aquele setor. O botão esquerdo também escolhe Gelmos, no clique ou no retângulo, e no vazio os solta. O bloco, a rocha ou o toco apontado com Ctrl para tirar ganha caixa vermelha e ícone de lixeira; num bloco com rocha, toco ou árvore em cima, o que sai é isso, e a terra fica. Ctrl + botão direito apaga o projeto debaixo do mouse (obra, marca ou posto por construir); puxando, apaga todos da área; onde não há projeto, o clique marca o bloco para tirar. As janelas se movem puxando a faixa do título. A bolsa leva 20 de cascalho, minério ou fibra, e só vai guardar quando enche ou não há mais do mesmo por perto. Com o item na mão, o botão direito numa obra, bancada, forja, armazém ou bloco marcado entrega ali o que falta; o resto continua com ele. Mandar ir a um lugar ou parar não faz largar a carga, mesmo no meio de um serviço: ele a segura. Só o transporte pedido pelo jogador e a comida são deixados no chão. Quem foi mandado a um lugar espera ali 8 segundos por outra ordem e volta à atividade.
  Derrubada e colheita têm crachá com − e + em cima do que foi marcado: com Gelmos designados, só eles fazem; sem nenhum, qualquer livre ajuda. Segurando o botão direito, a roda é dos Gelmos e vale para o lugar apertado: ir até ali, entrar no setor da obra apontada (ou sair dele), atacar, pegar ou vestir o item, largar ali, voltar ao trabalho, tirar a arma e ficar parado; o que não serve no lugar fica apagado (`Colonia.Ordens.cs`). Sem Gelmo escolhido, a roda é de ferramentas. Parado não pega serviço nem passeia, mas come, descansa e se defende.
- Bolsa: o que o Gelmo colhe, minera ou cava entra direto no cesto ou no shoiko dele, e ele segue para o próximo do mesmo tipo, a até 16 blocos, até encher a carga. Aí leva ao armazém. Serviço mais urgente ou fome fazem ele levar antes. Árvore derrubada continua no chão, em toras; o que não couber também.
- Mãos cheias: se a tarefa acabou antes de o Gelmo chegar, ele pensa 3 s, procura por perto outra que use o que está levando e, se não houver, guarda o item e segue (`Colonia.MaosCheias.cs`).
- O mundo tem 32 camadas abaixo do vale.
- Picareta (botão próprio, ou C pela terceira vez): a área arrastada marca as rochas, a pedra e os minérios à mostra, sem tocar na terra nem nas construções. R aumenta a profundidade e aí cava tudo.
- Ctrl + clique direito marca um bloco só, do terreno ou de uma construção, com qualquer ferramenta na mão; de novo, desmarca. Largar a carga passou para Shift + direito.
- Visão por camadas (Ctrl + roda): esconde o que está acima da altura escolhida, para ver túneis, cavernas e o interior das casas. Home mostra tudo.
  A terra cortada aparece escura e não revela minério. É só visual: a simulação não muda.
- Cascalhos caídos juntos viram um monte só, de até 100.

## Madeira, fibra e ferro (valores iniciais, a ajustar)

- Carvalho (a árvore média): 2 toras. Pinheiro (a grande): 3 toras. Toda tora tem 2 blocos de comprimento, como a pedra, em todo lugar.
- Toda árvore de corte tem 180 de vida, e cada golpe do machado tira 60: cai no terceiro. Um golpe dura 1 s e conta aos 0,42 s. 20 s sem golpe, e ela recupera 60 a cada 2 s.
- Ela cai para o lado oposto ao de quem a cortou e deixa um toco, que impede cavar, construir e plantar ali até ser arrancado (2 s, com a ordem de cortar ou de cavar). Desabamento e Oco levam o toco junto.
- O monte de toras fica no meio da queda, se houver chão livre, e ninguém o recolhe nos primeiros 4 s. A queda é só desenho: a árvore tomba até 25°, vira toras, e a física da Godot cuida delas até pararem.
- Só em foto, à espera de aprovação e de regra: macieira, mangueira, laranjeira, pessegueiro, limoeiro, goiabeira, beterraba, cenoura, repolho, tomate, trigo e três cogumelos.
- Um degrau de um bloco é vencido com um pulo, para cima ou para baixo. Escada e rampa se sobem andando.
- Plantar árvore não pede semente: o jogador marca a área, em grama ou terra, e os Gelmos plantam (3 s por árvore).
  Pinheiro cresce em 15 min, a 3 blocos de outra árvore; carvalho em 10 min, a 5 blocos.
  A muda não barra o caminho nem pode ser cortada; sob um teto, ela espera para crescer.
- Arbusto: 15 fibras. Tufo de capim: 5 fibras.
  O capim nasce em moitas de vários tufos e os arbustos têm três aparências, que rendem o mesmo. Há dos dois na área inicial, a partir de 11 blocos da árvore-mãe.
  Os dois se plantam em terra livre, longe da água também, e gastam 1 fibra. O capim plantado cresce em 240 s e o arbusto em 600 s; colhidos, crescem de novo.
  Quem manda colher é o jogador. O que nasceu sozinho no mapa não volta depois de colhido.
- Rochas de cobre e ferro no campo, em três tamanhos: grande 50 minérios, média 20 e pequena 10. A cada 10 a rocha solta o minério e encolhe, até quebrar; uma ordem só basta, e a rocha largada no meio guarda o desgaste.
  Cobre: 5 grandes, 8 médias e 13 pequenas; ferro: 3, 5 e 5, todas do lado da colônia no rio. Dá para a forja e os primeiros soldados.
  Cada tamanho é um tipo em `plantas.json` (`base:rocha_cobre_50`), e `depois` diz no que ele encolhe. O desenho é de `ModelosPlantas.cs`.
- Cobre: 14 jazidas de 34 blocos, a 34 a 95 blocos do começo, quase todas à vista nos barrancos, em verde.
- Ferro: 10 jazidas de 60 blocos, só nas montanhas, a 62 a 150 blocos. Três aparecem nos paredões; as outras pedem túnel.
- Estanho: 4 jazidas de 35 blocos, fundas e só nas montanhas altas. Nunca à vista: três rochas pequenas de estanho no chão, em cima de cada uma, dão a pista. O bloco enterrado, de qualquer minério, rende 10.
- Desde 01/01/2027: cobre e ferro afloram em manchas de 3 a 8 blocos nas paredes; o ferro só nasce em pedra e o cobre, mais raramente, também em terra. As rochas do chão vêm amontoadas ao pé dos barrancos (cobre: 3 montes; ferro: 2; pedra: 6 de 20), com poucas soltas; são 560 minérios de cobre e 360 de ferro.
- Bancada de corda e tecido (2x2): custa 3 toras. 15 fibras viram 1 corda em 8 s; 20 fibras viram 1 tecido em 12 s. O jogador escolhe qual.
  Atrás fica a máquina, na frente à esquerda as folhas e à direita quem gira a manivela. A peça pronta fica na máquina, e a próxima só começa quando alguém a tira.
  Ela vai para quem precisa ou, sem ninguém pedindo, para um monte ao lado. Com 8 no monte a bancada para com "saída cheia".
- Forno de pedra (`base:fornalha`, 2x2): custa 2 pedras e 2 toras. 10 minérios e 1 tora viram 1 barra: cobre em 15 s, ferro em 20 s.
  Guarda tudo dentro do corpo: 40 minérios, 4 toras e 4 barras na mesa. Dois fornos encostados, lado a lado, aparecem como um só de 4x2; cada metade continua com o próprio trabalho.
- Fundição (`base:fundicao`, 5x3): custa 4 pedras, 16 tábuas, 4 barras de cobre e 4 de ferro. 10 minérios e 1 tora viram 2 barras: cobre e estanho em 20 s, ferro em 26 s.
  Só ela faz o bronze: 4 barras de ferro + 3 de cobre + 1 de estanho = 4 de bronze, em 20 s, sem tora. Para a liga, guarda no máximo duas levas de cada barra.
  Guarda 150 minérios no estoque de metal, 4 toras atrás, 18 barras na frente (3 pilhas de 6) e 24 no abrigo (3 pilhas de 8). Com a frente quase cheia, um Gelmo passa as barras para o abrigo; com tudo cheio, ela para e mostra o motivo.
- Quem funde fica diante da boca; se a frente estiver tapada, trabalha pelo lado. O contorno das barras que faltam aparece enquanto o forno trabalha.
- Barras: 32 por armazém, 8 por camada, no máximo 4 camadas.
- No `postos.json`, um lugar que começa com `#` fica dentro do corpo: ninguém pisa, e quem está ao lado põe ou tira. `#1` e `#2` são ingredientes, `#>` é a saída e `#>>` é o abrigo. `cabe` diz quanto cada um guarda.
  O jogador escolhe o metal com um clique na fornalha; trocar devolve ao chão o material que não serve mais.
- Carga por viagem: 2 toras; 4 barras; 4 cordas; 20 de cascalho, fibra, minério ou colheita.
- Desmontar um posto devolve o custo inteiro.

## Trilho
Etapas 1 e 2 de `plano-trilho.md`. O túnel ainda não existe.
- A forja faz 4 trilhos com 1 tábua e 1 barra, de ferro ou de cobre (10 s). Cada bloco de trilho gasta 1.
- Marca-se arrastando, no grupo Trilhos da barra. O traçado acompanha o chão e, fora de linha, faz uma curva só, do lado em que der certo.
- Sobe ou desce 1 bloco por vez, com trilho reto antes e depois da subida. Se não dá, a prévia fica vermelha e diz o motivo.
- A forma vem dos vizinhos (`Colonia.FormaEm`): com um trilho 1 bloco acima, a peça de baixo se inclina; com dois lados opostos é reta; com dois lados vizinhos, curva. Ainda não há cruzamento.
- A obra é dividida em trechos de até 4 blocos. Com poucos trilhos, os Gelmos completam um trecho antes de abastecer outro; os urgentes vêm primeiro. Marcado ou pronto, o lugar não aceita bloco, planta nem posto; os Gelmos andam por cima.
- Desmontar, também arrastando, devolve o trilho. Se o chão some, ele se solta e devolve o item.

### Carrinho e estações
- Duas estações de 4x2, postas ao lado do trilho: a de carga já vem com o carrinho (8 tábuas e 3 barras de ferro); a de descarga custa 4 tábuas e 1 barra. Cada uma tem uma caixa de cascalho e uma de minério, que aceita ferro, cobre ou estanho.
- A linha é a dos trilhos ligados uns aos outros. O carrinho para perto do meio de cada estação, nunca numa subida, e precisa de 1 bloco livre além de cada parada, para quem empurra. Um carrinho por linha.
- Os Gelmos levam cascalho e minério para a estação de carga, como para um armazém. O carrinho leva 200, misturados. Parte cheio, ou com o que tiver depois de 15 s sem ninguém trazendo mais.
- Empurrar é trabalho de transporte: qualquer Gelmo livre assume, a 1,8 bloco/s, e outro continua de onde o carrinho ficou.
- Descarrega sozinho, 40 por segundo: primeiro nos armazéns a até 3 blocos da estação de descarga, depois nas caixas dela. Vazio, um Gelmo o leva de volta.
- Parado, mostra o motivo em cima dele e na lista de problemas. Clicar na estação de carga diz quanto há no carrinho.
- Sem o trilho embaixo, ou com a estação desmontada, a carga cai no chão e nada se perde. A viagem entra no salvamento.
- Regras em `Colonia.Carrinhos.cs`, visual em `VisualCarrinhos.cs`. Em `postos.json`, `carrinho` é a capacidade e `descarga` marca onde ele se esvazia.

## Ponte de corda

- Liga dois pontos de chão firme, em qualquer direção, com até 32 blocos. Subida de no máximo 1 a cada 3 blocos.
- Custa 1 corda a cada 4 blocos, entregue na ponta que a colônia alcança. Montagem: 0,6 s por bloco.
- Precisa de caminho livre: sem terreno, árvore ou água na altura dela.
- No visual, o tabuleiro balança de leve e afunda sob quem atravessa (`VisualPontes.cs` e `ponte.gdshader`); a simulação não muda.
- Se uma ponta perde o chão, ou um bloco corta o caminho, a ponte cai e devolve as cordas.

## Postos

Estrado, bancada, forja, armeiro, fornalha, fogueira, cama, casulo, portas e árvore-mãe são o mesmo sistema ("posto"), descrito em `mods/base/postos.json`.
Os demais números ficam em `blocos.json`, `itens.json` e `plantas.json`.
`sobEncomenda: true` ativa a fila do jogador; ausente, conserva a produção contínua. Equipamentos usam
`equipamento: { "lugar": "mao_d", "golpe": 16, "defesa": 0 }` em `itens.json`; defesa é uma fração de 0 a 1.

## Fila e conjuntos

Vale para todo posto de um trabalhador que tenha mais de uma receita de item, ou `sobEncomenda`: bancada, fornalha, forja e bancadas de arco.

- Em "Fazer", o clique soma 1 e o botão direito tira 1. O número no canto é quanto está pedido.
- A fila mostra uma peça por quadro, na ordem em que sai; clicar num quadro tira aquela peça. "Limpar" esvazia. "Repetir" manda o que saiu de volta para o fim da fila.
- Conjuntos (campo `conjuntos` em `postos.json`): um clique põe todas as peças na fila, marcadas com o nome do conjunto. Forja: guerreiro de cobre, e guerreiro e lanceiro de ferro e de bronze. Bancada do arqueiro: arqueiro (arco, chapéu de ferro e gibão). A bancada avançada não tem conjunto.
- Bancada e fornalha sem pedido continuam produzindo sem parar (quadro "∞" na fila). Com o primeiro pedido, passam a fazer só a fila. "Limpar" e depois "Repetir" volta à produção sem parar.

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
1. Terreno, 5 Gelmos (hoje 3) e as ordens ir, pegar e largar.
2. Cavar, estrado e construir, já com o teste de travamento.
3. Bancada, fornalha e corda.
4. Batata-geodo selvagem, fome e comer no estoque; fogueira com mesa; Coração, camas e nascimento (na forja; hoje no casulo);
   plantação. Detalhes em `identidade-forja-de-cristal.md`.
5. Água dinâmica.
6. Equipamentos, armadilhas e invasões, com o roubo do Coração.

## Armazém e limpeza

- Clicando num armazém pronto abre um cartão com o item guardado, a quantidade, quanto cabe e o que ele aceita. O botão "Escolher item" abre a lista: qualquer um, nada ou um item só. O que já não pode ficar nele é levado para outro lugar; sem outro, espera ali, e a ficha mostra quantos montes esperam.
- Bancadas e demais postos giram para os quatro lados: R avança um quarto de volta, ou aperte o botão esquerdo, arraste para onde a frente deve olhar e solte. A porta continua só com as duas direções do muro, e a lanterna, em pé ou pendurada. Na obra não aparece o material já entregue: só a silhueta.
- Limpar (Z, ou a roda do botão direito): o que está solto na área, ou só um tipo, vai na frente para o armazém (prioridade alta) e ganha uma caixa amarela (nas toras soltas, uma em volta de cada tora). Sem armazém que o receba, fica marcado até haver um. Ctrl + direito desmarca.

## Reparo

- Reparar (botão do martelo com o sinal de mais, ou a roda do botão direito): arraste sobre muros, peças, portas e postos danificados. Cada um ganha uma caixa verde, e um Gelmo martela até o estrago sumir, de 1 a 7 s conforme o dano. Não gasta material. Se o alvo cair, a marca some. Ctrl + direito desmarca.

## Viga

Atravessa um vão em linha reta, de um apoio ao outro. Existe de pedra (gasta bloco de pedra) e de madeira (gasta tábua): 1 a cada 2 de vão, arredondando para cima. Vão de até 10; o número fica em `mods/base/formas.json` (`"viga": 10`).

- Aponta-se a lateral de uma parede: a viga se estica até o primeiro bloco do outro lado. Arrastando ao longo da parede, sai uma viga para cada fileira, cada uma com o seu comprimento. Azul as que cabem, vermelho as outras.
- Cada ponta precisa de um bloco firme à frente ou embaixo (parede, coluna, terreno), feito ou marcado. Uma viga não se apoia em outra. Para vãos maiores, ponha uma coluna ou parede no meio e use duas.
- Com as duas pontas apoiadas, a viga inteira conta como apoiada no chão: o que fica em cima está firme, e o piso ainda avança 3 blocos a partir dela.
- Se uma ponta perde o apoio, a viga cai inteira, com o que ela segurava.
- Visual: laje fina em cima, que fecha o piso, viga estreita por baixo e um apoio em cada ponta (escora na madeira, dois degraus na pedra), com talhes pintados. O apoio é só desenho e some quando há algo embaixo da ponta.

## Guardar ou não o que foi cavado

Na ferramenta de cavar, buraco ou túnel há o botão "Guardar o que cavar". Com "não", o material fica no chão e só é recolhido pela limpeza (Z).

## Posturas e mover atacando

Na roda do Gelmo: **agressivo** vai atrás de quem vê; **defensivo** revida de perto (4 blocos), não se afasta mais de 7 e volta para o lugar; **não atirar** segura o arco. **Mover atacando** vai até o ponto lutando com quem aparecer. Atrás de um inimigo, e sem carga, o Gelmo corre (3,5 blocos/s).

## Aplainar

Arraste uma área: a altura do primeiro clique é a que vale. O que está acima é cavado (até 12) e os buracos são preenchidos com bloco de pedra (até 8). Construções ficam como estão.

## Mover, copiar e repetir obra marcada

Selecione obras ainda não construídas: **Mover**, **Copiar** (Ctrl+C e Ctrl+V) ou **Repetir** (estende o trecho até o cursor; R repete para cima). Mover é tudo ou nada; copiar e repetir pulam o que não cabe. Postos em obra não entram.

## O que vai nas mãos

Uma ou duas barras vão nas mãos, se não houver arma ou escudo. Pedra, tábua e tronco vão sempre na mochila.
