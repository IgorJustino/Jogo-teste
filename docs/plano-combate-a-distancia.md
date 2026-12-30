# Plano: combate à distância

Escrito em 30/12/2026. **Aprovado; as etapas 1 a 4 estão feitas desde 30/12/2026. Falta a 5, as roupas.** Os danos abaixo já são os medidos ("O que a simulação mostrou"). Falta da etapa 1 a encomenda que se repete sozinha ("manter 100 guardadas").
Os números são o ponto de partida. Saíram de contas feitas com os valores atuais do jogo e precisam ser simulados antes de valer.

## Em uma frase
O arqueiro sobe no muro e acerta o Oco enquanto ele anda ou quebra pedra; a besta alcança mais longe e atravessa dois Ocos em fila; os dois gastam flechas, que a colônia precisa fabricar entre uma onda e outra.

## Por que muda o jogo
- Hoje o Gelmo só bate encostado no Oco, e por isso quem luta sempre apanha.
- Um Oco leva 36 s para quebrar um bloco de pedra. Sem quem atire de cima, esse tempo não rende nada; com arqueiros, o muro passa a valer mais.
- A espada continua a mais forte de perto. Quem atira não deve substituir quem segura a passagem.

## As armas

| | Espada (hoje) | Arco | Besta |
|---|---|---|---|
| Alcance | Encostado | 18 blocos | 24 blocos |
| Tempo entre golpes | 0,9 s | 2 s | 4 s |
| Dano de cada um | 16 | O da flecha | 1,8 vez o da flecha |
| Dano por segundo, com flecha de ferro | 17,8 | 16 | 14,4, ou 21,6 com dois em fila |
| Gasto | Nada | 1 flecha por tiro | 1 flecha por tiro, metade do arco no mesmo tempo |
| Onde se faz | Forja | Bancada do arqueiro | Bancada avançada |
| Custo | 2 barras de ferro e 1 tora | 1 tora e 2 cordas | 4 tábuas, 2 cordas e 2 barras de ferro |

- **Arco:** barato, sai cedo e troca de alvo rápido. Melhor contra Ocos espalhados.
- **Besta:** o tiro atravessa o primeiro Oco e acerta com metade da força o que estiver logo atrás, até 3 blocos. Melhor numa passagem estreita, onde eles fazem fila.
- **"Fura armadura"**, que está em `mecanicas.md`, fica para quando houver inimigo com armadura. Hoje nenhum Oco tem defesa, e dar defesa a eles agora mudaria as ondas já testadas.

## As flechas
Quatro tipos, com os modelos já aprovados. Arco e besta usam as mesmas.

| Flecha | Dano | Rende | Material | Onde |
|---|---|---|---|---|
| Pedra | 16 | 20 | 1 tábua e 5 cascalhos | As duas bancadas |
| Cobre | 22 | 20 | 1 tábua e 1 barra de cobre | Avançada |
| Ferro, ponta preta | 32 | 20 | 1 tábua e 1 barra de ferro | Avançada |
| Liga de ferro e cobre | 42 | 40 | 2 tábuas, 1 barra de ferro e 1 de cobre | Avançada |

- Cada leva demora 15 s. A liga é feita ali mesmo, no cadinho do meio da bancada, sem virar uma barra nova.
- **Aljava:** leva 20 flechas de um tipo só. Vem junto com a arma, sem fabricar à parte.
- **Encher:** quem atira busca flechas sozinho quando não há Oco por perto, ou quando acabam. Pega o tipo mais forte que houver, e o jogador pode fixar um tipo.
- **Acabaram as flechas:** aparece "sem flechas" sobre ele. Se não houver nenhuma guardada, luta de perto com o golpe comum, 8.
- **Flecha atirada se perde.** Recolher do chão encheria o quadro de tarefas de pouco valor.
- **Guardar:** uma caixa de 1 bloco, com 100 flechas do mesmo tipo, no tamanho das caixas atuais.

### Quanto a colônia precisa fabricar
Contando que os atiradores tirem metade da vida da onda, e o resto fique com as espadas:

| Onda | Ocos e vida | Flecha | Quantas | Levas | Tempo de bancada |
|---|---|---|---|---|---|
| 4 | 4 de 330 | Pedra | 42 | 3 | 45 s |
| 8 | 8 de 600 | Pedra | 150 | 8 | 2 min |
| 16 | 12 de 850 | Ferro | 160 | 8 | 2 min |
| 25 | 16 de 950 | Liga | 181 | 5 | 1 min 15 s |
| 50 | 25 de 1050 | Liga | 313 | 8 | 2 min |
| 70 | 30 de 1050 | Liga | 375 | 10 | 2 min 30 s |

As ondas chegam a cada 12 min, então uma bancada dá conta, e o que aperta é o metal. Com besta, a conta de flechas cai quase pela metade.

## Como o tiro funciona
1. **Escolher o alvo:** primeiro quem está com o Coração ou arrancando, depois o mais perto. O jogador pode mandar atacar um Oco, como hoje.
2. **Ver o alvo:** uma linha reta do olho do Gelmo ao peito do Oco. Bloco, muro e porta fechada tapam; árvore, planta e outro Gelmo, não. A ameia encostada em quem atira não tapa: ele atira por cima dela.
3. **Atirar:** a flecha voa a 24 blocos/s em curva leve. Se o alvo estava à vista no disparo, acerta. Sem sorte nem erro, dá para prever o resultado.
4. **Altura ajuda:** cada bloco acima do alvo soma 1 ao alcance, até 6. Do alto de um muro de 4, o arco chega a 22.
5. **O alvo caiu com a flecha no ar:** ela se perde.

## Onde o atirador fica
- **Mandar para um lugar é mandar guardar:** o atirador fica onde o jogador o pôs, com "de guarda", e só atira no que alcança dali. Não desce do muro para perseguir.
- **Sem lugar marcado**, anda até ter o alvo à vista e para a cerca de 12 blocos.
- **O Oco não persegue quem atira.** Continua indo para a árvore-mãe, como hoje. Se passar encostado, ele bate, e o atirador larga o tiro e se defende com golpe 8.
- Equipado só luta, como já vale para a espada. Buscar flecha entra na mesma exceção de comer e descansar.

## As bancadas

| | Do arqueiro | Avançada |
|---|---|---|
| Tamanho | 3x2 | 5x2 |
| Gelmos ao mesmo tempo | 1 | 2 |
| Custo | 4 toras, 4 tábuas e 2 cordas | 16 tábuas, 4 cordas, 4 barras de ferro e 4 de cobre |
| Faz | Arco e flecha de pedra | Arco, besta e as quatro flechas |

- As duas trabalham por encomenda, como a forja, com a silhueta do item enquanto é feito.
- **Avançada:** duas filas, uma para armas (lado esquerdo) e outra para flechas (lado direito), cada uma com o seu Gelmo. É a parte mais nova do código, porque hoje cada oficina tem um trabalhador só.
- **Repor sozinha:** nas flechas, o jogador escolhe "manter 100 guardadas" em vez de encomendar leva por leva.
- **Armeiro:** arcos e bestas prontos precisam de lugar. Proponho que o gancho da espada aceite também arco ou besta, sem misturar no mesmo armeiro.

## O que pode dar errado, e o que acontece

| Situação | Regra |
|---|---|
| Nenhum lugar com o alvo à vista | Espera com "sem visão do alvo" e tenta de novo em 5 s |
| Flechas no fim no meio da onda | Vai buscar, e o lugar no muro continua dele |
| A caixa de flechas fica do lado de fora | Não sai com Oco por perto; mostra "flechas fora de alcance" |
| O muro cai com o atirador em cima | Cai junto, com a regra de queda atual, e segue lutando |
| Muitos atirando no mesmo Oco | Cada um conta as flechas que já estão no ar e, se bastam, mira no seguinte |
| Salvar com flecha no ar | O dano dela é aplicado ao salvar |

## Salvamentos
Acrescenta a aljava (tipo e quantidade) e o lugar de guarda de cada Gelmo, e as duas filas da bancada avançada. Partidas antigas abrem sem conversão, porque nada que existe hoje muda de forma.

## Etapas
Cada uma termina jogável, com testes e fotos.
1. **Arco no jogo:** tiro, visão, aljava, flecha de pedra, caixa de flechas, bancada do arqueiro, pose e animação de atirar.
2. **Medir as ondas:** repetir a simulação de `plano-casulo.md` nas ondas 4, 8, 16, 25, 50 e 70, em 3 mapas, com e sem arqueiros, e acertar os números.
3. **Bancada avançada:** dois Gelmos, duas filas e as flechas de cobre, ferro e liga.
4. **Besta:** arma, tiro que atravessa e a pose aprovada.
5. **Roupas de arqueiro e besteiro:** chapéu e armadura de fibra, já aprovados. É onde o tecido ganha uso.

## Como saber que está bom
- Onda 8 com muro, 4 com espada e 4 com arco: o Coração não sai, com menos desmaios que os 8 só com espada.
- Os mesmos 8, todos com arco e ninguém segurando a passagem: devem sofrer. Se vencerem fácil, o arco está forte demais.
- Sem muro, o arco ajuda pouco.
- Onda 70, com 23 Gelmos e as flechas voando, a 60 FPS ou mais.

### O que a simulação mostrou (30/12/2026)
**Não vale como equilíbrio.** Os Ocos são provisórios: os inimigos definitivos (fungo) não existem, e vida, defesa e dano ainda não foram decididos. As tabelas só mostram que o tiro, as flechas e a besta funcionam e comparam as armas entre si contra o mesmo alvo. Todos os números de combate são provisórios e serão refeitos com os inimigos.

12 partidas por linha: 6 mapas, com a passagem do muro ao sul e a leste. Anel de pedra de 3 de altura, passagem de 3 blocos, ninguém dando ordens durante a luta. "Espada" é o conjunto completo do cavaleiro.

| Onda | Grupo | Flecha | Derrotas | Coração saiu | Desmaios |
|---|---|---|---|---|---|
| 8 | 8 espadas, 2 martelos | | 0 | 2 | 1,6 |
| 8 | 4 espadas, 4 arcos, 2 martelos | Pedra 10 (antes) | 0 | 3 | 3,8 |
| 8 | 4 espadas, 4 arcos, 2 martelos | Pedra 16 | 0 | 2 | 2,4 |
| 8 | O mesmo, sem muro | Pedra 16 | 0 | 9 | 2,3 |
| 8 | 8 arcos, 2 martelos | Pedra 16 | 5 | 12 | 4,6 |
| 16 | 8 espadas, 7 martelos | | 0 | 0 | 6,2 |
| 16 | 8 espadas, 7 arcos | Ferro 32 | 0 | 0 | 2,5 |
| 25 | 20 espadas | | 0 | 10 | 7,7 |
| 25 | 12 espadas, 8 arcos | Pedra 16 | 3 | 12 | 12,2 |
| 25 | 12 espadas, 8 arcos | Liga 42 | 0 | 0 | 4,6 |
| 50 | 20 espadas | | 6 | 7 | 6,9 |
| 50 | 12 espadas, 8 arcos | Liga 42 | 4 | 8 | 17,2 |
| 70 | 23 espadas | | 7 | 12 | 8,2 |
| 70 | 15 espadas, 8 arcos | Liga 42 | 6 | 10 | 22,0 |

- **Não cumprido:** na onda 8, o grupo misto desmaia mais que 8 cavaleiros completos, mesmo com dano 26. Quem segura a passagem apanha por dois. Em troca, 4 arcos custam 4 toras e 8 cordas.
- Com dano 18 ou mais, 8 arcos sozinhos passam a vencer sempre a onda 8. Por isso a pedra parou em 16.
- O arqueiro no muro via pouco de quem estava ao pé dele. Agora ele se debruça na beira.
- As ondas 50 e 70 derrotam metade das partidas com qualquer grupo. A medição de `plano-casulo.md` era mais branda; rever quando os inimigos definitivos existirem.

Com a besta e as flechas de metal, no mesmo cenário:

| Onda | Grupo | Flecha | Derrotas | Coração saiu | Desmaios | Tiros |
|---|---|---|---|---|---|---|
| 8 | 4 espadas, 4 bestas, 2 martelos | Pedra 16 | 0 | 2 | 2,8 | 50 |
| 16 | 8 espadas, 7 bestas | Ferro 32 | 0 | 0 | 2,4 | 90 |
| 25 | 12 espadas, 8 arcos | Liga 42 | 0 | 0 | 4,6 | 188 |
| 25 | 12 espadas, 8 bestas | Liga 42 | 0 | 6 | 4,0 | 118 |
| 25 | 12 espadas, 4 arcos e 4 bestas | Liga 42 | 0 | 1 | 5,3 | 154 |
| 50 | 12 espadas, 8 bestas | Liga 42 | 0 | 6 | 8,3 | 189 |
| 50 | 12 espadas, 4 arcos e 4 bestas | Liga 42 | 0 | 7 | 10,1 | 264 |
| 70 | 15 espadas, 8 bestas | Liga 42 | 1 | 3 | 7,9 | 208 |
| 70 | 15 espadas, 4 arcos e 4 bestas | Liga 42 | 4 | 10 | 16,3 | 260 |

- Contra os Ocos provisórios, a besta segura melhor as ondas 50 e 70: com ela, as derrotas caem de 4 e 6 para 0 e 1. Os números dela ficaram como estavam no plano.
- Na onda 25 o arco protege melhor o Coração, porque troca de alvo mais rápido. Nenhuma das duas torna a outra inútil.
- FPS na onda 70 com 8 bestas atirando: 77, e 52 nos piores quadros.
- FPS na onda 70, 1080p, AMD Radeon integrada, versão de desenvolvimento: 60 com 8 arcos e 62 sem nenhum; nos piores quadros, 37 e 39. Falta medir na Iris Xe.

## Fora deste plano
Canhão, sentinelas, inimigo que atira, cobertura contra flechas, flecha de fogo, acertar aliados e os inimigos de fungo.

## Para você decidir
A recomendação vem primeiro; o texto acima já a segue.
1. **Flechas:** gastar e fabricar, ou infinitas? Gastar dá sentido às bancadas e aos quatro metais; infinitas dão menos trabalho ao jogador.
2. **Quem atira busca a própria flecha**, ou um Gelmo sem equipamento leva até ele? Buscar é mais simples; levar deixa o muro sempre cheio, mas tira alguém do trabalho.
3. **O Oco ignora quem atira**, ou alguns vão atrás dele? Ignorar mantém o jogo em torno do Coração; perseguir fica melhor com os inimigos de fungo.
