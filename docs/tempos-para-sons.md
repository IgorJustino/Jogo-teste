# Tempos das ações, para sincronizar os sons

Valores lidos do código em 29/12/2026. Nada foi alterado no jogo. "Não definido" quer dizer que não existe no código.
As contagens de batidas foram calculadas a partir das constantes e dos quadros da animação, não cronometradas numa partida.

## Como o jogo conta o tempo

- A simulação anda em passos fixos (ticks) de **0,05 s**, 20 por segundo. A animação roda à parte, a cada quadro da tela.
- **A simulação não conta golpes ao trabalhar.** Ela conta segundos; quando a duração acaba, o resultado sai de uma vez. As batidas são só da animação e se repetem até lá.
- Animação `talhar`: ciclo de **0,90 s** (27 quadros a 30 por segundo). O contato é no **quadro 17, aos 0,567 s**. Preparação: 0 a 0,367 s; pausa no alto: até 0,467 s; descida: até 0,567 s; parada no contato: até 0,633 s; volta: até 0,90 s.
- Batidas aos 0,57 / 1,47 / 2,37 / 3,27 / 4,17 s, e assim por diante. Se o Gelmo acabou de chegar andando, some cerca de 0,12 s a todas.
- **A última batida não coincide com a conclusão.** Ela vem de 0 a 0,9 s antes. Exemplo: na pedra, a última batida é aos 2,37 s e o bloco some aos 3,05 s. Por isso, a conclusão precisa de som próprio, no evento dela.
- **O que muda a velocidade do trabalho:** só a fome. O ritmo cai para 0,7: a duração e o intervalo ficam 1,43 vez maiores (0,90 vira 1,29 s) e o número de batidas quase não muda. Ferramenta, equipamento e personagem não mudam nada. O material muda a duração.
- **Interrupção:** o progresso **volta a zero** se o Gelmo larga a tarefa, precisa de outro caminho, entra em luta, desmaia ou recebe outra ordem. Só é **mantido** na tontura (2,5 s parado) e ao salvar e carregar. O material já entregue na obra ou no posto não se perde.

## Mineração

Não existe picareta: a ferramenta de todo trabalho é o martelo. Animação: `talhar`.

| Bloco | Duração | Batidas | Última batida | Rende |
|---|---|---|---|---|
| Terra ou grama | 1,25 s | 1 | 0,57 s | 0,75 cascalho (3 a cada 4 blocos) |
| Neve | 0,80 s | 1 | 0,57 s | nada |
| Pedra | 3,05 s | 3 | 2,37 s | 12,5 cascalhos (12 ou 13) |
| Pedra com cobre | 3,55 s | 4 | 3,27 s | 10 minérios de cobre |
| Pedra com ferro | 4,05 s | 4 | 3,27 s | 10 minérios de ferro |
| Pedra talhada (desmontar) | 3,05 s | 3 | 2,37 s | 1 bloco de pedra |
| Rocha solta, no tamanho 1 | 3,05 s | 3 | 2,37 s | 18 ou 19 cascalhos |
| Rocha solta, no tamanho 2 | 6,00 s | 6 a 7 | 5,07 s ou mais | 37 ou 38 cascalhos |

- O bloco não racha aos poucos: some inteiro no fim. O recurso aparece no chão nesse mesmo instante.
- Recolher é **outra tarefa**, feita depois por qualquer Gelmo livre: **0,40 s** para pegar e **0,40 s** para largar. O item entra nas mãos no fim dos 0,40 s. Não há animação nem evento para pegar e largar.
- Carga por viagem: 25 cascalhos ou 20 minérios.

## Madeira

| Ação | Duração | Batidas | Intervalo |
|---|---|---|---|
| Cortar pinheiro, tamanho 1 | 5,00 s | 5 | 0,90 s |
| Cortar carvalho, tamanho 1 | 7,00 s | 7 a 8 | 0,90 s |
| Serrar 1 tora em 4 tábuas | 6,00 s | 6 idas e voltas | 1,00 s |
| Colocar 1 bloco ou peça | 1,00 s | 1, aos 0,57 s | – |

- **Cortar:** a duração multiplica pelo tamanho da árvore. Pinheiro do mapa: 4,4 a 5,6 s; carvalho do mapa: 6,4 a 7,6 s; árvores plantadas: de 0,9 a 1,1 do tamanho 1. Não há machado; aparece o martelo.
- **Queda da árvore: não definida.** Ela some no instante em que o corte termina e as toras aparecem no chão. Não há tombo, duração de queda nem impacto.
- **Recolher:** 0,40 s para pegar, como nos minérios. Carga: 2 toras ou 8 tábuas.
- **Serrar:** animação própria, `serrar`, de 3,0 s com 3 serradas. Cada uma tem 0,46 s de ida (força) e 0,54 s de volta. O evento toca **no começo de cada ida**: 0, 1, 2, 3, 4 e 5 s. As tábuas saem aos 6,0 s.
- **Construções de madeira:** não há etapas visíveis por martelada. O material é levado antes e o posto fica pronto de uma vez, no fim da montagem:

| Montagem | Duração | Batidas |
|---|---|---|
| Cama | 4,05 s | 4 |
| Bancada, depósito de madeira, porta de madeira | 5,00 s | 5 |
| Armazém | 6,00 s | 6 a 7 |
| Porta com ferragens | 7,00 s | 7 a 8 |
| Serraria, fornalha, armeiro, fogueira | 8,00 s | 9 |
| Portão reforçado, casulo | 10,00 s | 11 |
| Ponte | 0,6 s por bloco de comprimento | conforme a duração |

Bloco, escada, arco, ameia e coluna aparecem no fim de 1,00 s, no evento de bloco colocado.

## Forja e fabricação

| Receita | Posto | Duração | Batidas |
|---|---|---|---|
| Barra de cobre | fornalha | 15,00 s | 16 a 17 |
| Barra de ferro | fornalha | 20,05 s | 22 |
| Espada | armeiro | 20,05 s | 22 |
| Escudo ou capacete | armeiro | 15,00 s | 16 a 17 |
| Armadura | armeiro | 30,05 s | 33 |
| Corda | bancada | 8,00 s | 9 |

- Intervalo de 0,90 s em todas; animação `talhar`.
- Aquecer, martelar, resfriar e recolher: **não definidos** como etapas. É uma ação contínua, até a fundição é martelada.
- Entre cobre e ferro muda só a duração.
- O item fica pronto no fim da duração e aparece na saída do posto. Não há evento próprio para isso.

## Agricultura

- **Arar: não definido.** Planta-se direto na terra ou na grama.
- **Plantar árvore ou batata:** 3,05 s, 3 movimentos (0,57 / 1,47 / 2,37 s), animação `talhar` sem martelo. A batata exige antes pegar a semente (0,40 s) e levá-la. A árvore não gasta item.
- **Crescimento:** 5 tamanhos. Pinheiro 600 s, carvalho 900 s, batata 480 s.
- **Plantar a semente no casulo:** 5,00 s e 5 movimentos; o Gelmo nasce 240 s depois.

| Colher | Duração | Movimentos | Rende |
|---|---|---|---|
| Tufo de capim | 1,00 s | 1 | 5 fibras |
| Arbusto | 2,05 s | 2 | 15 fibras |
| Batata | 3,05 s | 3 | 2 (selvagem) ou 3 (plantada) |

Valores no tamanho 1: a duração e o que rende acompanham o tamanho da planta. A planta sai do chão só no fim; não há momento separado de cortar ou arrancar. Recolher é outra tarefa, de 0,40 s.

## Combate

| Quem | Intervalo | Contato na animação | Dano |
|---|---|---|---|
| Gelmo com martelo ou sem arma | 0,90 s | 0,567 s | 8 |
| Gelmo com espada | 0,90 s | 0,567 s | 16 |
| Oco | 1,25 s (constante de 1,2 s) | fim do ciclo: ergue 0,9 s, desce 0,3 s | de 10 a 40, conforme a onda; 12 em obras |

- **Picareta, arco, besta, flechas e virotes: não definidos.** Nenhuma arma de longe existe, então não há puxada, catraca, recarga nem projétil.
- A espada usa a mesma animação do trabalho (`talhar`): prepara até 0,467 s, desce até 0,567 s, recupera até 0,90 s.
- **No golpe do Gelmo, a animação e o dano não estão sincronizados.** O dano é contado pela simulação, que começa a armar o golpe já na corrida; a animação começa quando ele encosta. O som de luta toca no dano, e pode soar até cerca de 0,7 s antes de a arma descer. No Oco, os dois combinam bem.
- **Erro e bloqueio: não definidos.** Quem está ao lado sempre acerta. O escudo e a armadura só diminuem o dano; não há aparo.
- **Criatura de pedra: não definida.** O evento de golpe informa só o lugar, não quem bateu, com o quê nem no quê. É o mesmo para Gelmo, Oco, porta e muro.

## Movimento

| Quem | Velocidade | Um pé toca a cada |
|---|---|---|
| Gelmo andando | 2,5 blocos/s | 0,25 s |
| Gelmo com carga | 1,8 bloco/s | 0,28 s |
| Oco | 2,0 blocos/s | 0,45 s |
| Oco com o cristal | 1,3 bloco/s | 0,69 s |

- **Correr: não definido.** Na luta ele anda na mesma velocidade.
- O Gelmo toca o pé direito no início do ciclo (0%) e o esquerdo na metade (50%). Ciclos: `andar` 0,50 s, `andar_mochila` 0,56 s.
- O ritmo dos passos acompanha a velocidade: fome (0,7), armadura (0,9) e subir um degrau carregado (0,5) os espaçam. Nadar: 1,2 bloco/s.
- **Material do chão no passo: não definido**, mas o bloco sob os pés pode ser consultado, como já se faz ao cavar.
- **Evento de pisada: não existe.** Dá para criar no mesmo lugar em que se detecta a batida, sem mudar tempos.

## Quedas

- Um bloco sem apoio acelera a 14 blocos/s². Tempo até o chão: 1 bloco 0,40 s; 2 blocos 0,55 s; 3 blocos 0,65 s; 5 blocos 0,85 s; 10 blocos 1,20 s. O som toca no impacto real.

## Interface e avisos

| Momento | Som hoje |
|---|---|
| Ordem dada no mapa, porta trancada, troca de volume | `confirmar` |
| Clique em botão de menu ou painel | nenhum |
| Construção de posto terminada | `posto_pronto`, com até 0,25 s de atraso |
| Tarefa concluída | nenhum, e não há evento |
| Entardecer e amanhecer | `entardecer`, `amanhecer` |
| Invasão | `alerta`, 60 s antes da noite do ataque |
| Oco começa a arrancar o cristal | `alerta` |
| Oco entra no mapa durante a onda | nenhum |
| Árvore-mãe cresce, meta cumprida ou Gelmo nasce | `nascer` |
| Derrota | `derrota` |

**Agrupar é necessário.** Para o código, pegar, largar, andar e cada bloco cavado também são tarefas: avisar todas seria um som sem parar. Hoje só há dois limites: o mesmo som do mundo não repete em menos de 55 ms, e no máximo 24 sons do mundo tocam juntos. Sugestão, ainda não feita: avisar só quando terminar uma ordem do jogador inteira (a área marcada, a construção ou a encomenda) e juntar o que acabar em até 2 s num aviso só.

## Onde disparar cada som

### Já existe

| Evento | Quando dispara | Arquivos que toca hoje |
|---|---|---|
| `VisualColonia.GelmoBateu` | contato da batida, ou início de cada ida da serra | `cavar_terra`, `bater_pedra`, `bater_madeira`, `bater_metal`, `serrar`, `colher` |
| `Colonia.Golpeou` | instante do dano na luta | `golpe` |
| `Mundo.BlocoMudou` | bloco removido ou colocado | `desmoronar`, `colocar_bloco` |
| `Colonia.BlocoCaiu` | bloco em queda bate no chão | `desmoronar` |
| `Colonia.PlantaRemovida` | árvore, rocha ou planta sai do mapa | `arvore_cai`, `desmoronar`, `colher` |
| `Colonia.PlantaCriada` | muda plantada ou que mudou de tamanho | nenhum |
| `Colonia.OcoCaiu` | Oco derrotado ou desfeito | `oco_cai` |
| `Colonia.GelmoNasceu` | nascimento | `nascer` |
| Consulta a cada 0,25 s em `Sons.cs` | fase do dia, onda, posto pronto, meta, derrota | os avisos da tabela acima |

Tudo passa por `godot/Som/Sons.cs`. O evento da batida sai de `godot/Colonia/BonecoGelmo.cs`.

### Falta criar

Pisada (com o material do chão); pegar e largar item; item fabricado; ordem concluída; clique de botão; Gelmo ferido ou desmaiado; golpe com quem bateu, a arma e o alvo; queda da árvore, que precisa antes de uma animação.

## Regras para os arquivos

- Um arquivo por **contato**, não uma gravação com várias batidas: o jogo repete, sorteia entre até 9 versões (`nome.wav`, `nome_2.wav` ...) e varia o tom em 7%.
- O impacto deve estar no começo do arquivo, sem silêncio antes.
- Batidas se repetem a cada 0,90 s: o corpo do som deve caber em cerca de 0,6 s, e a cauda pode passar disso.
- Cada serrada deve ter perto de 1,0 s: 0,46 s de ida mais forte e 0,54 s de volta.
- Pisadas: até cerca de 0,2 s.
- Formato lido hoje: WAV. Os arquivos ficam em `mods/base/sons`.
