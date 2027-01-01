# Salvamento, formato 1

Inventário feito antes da implementação. Constantes e regras vêm dos catálogos; não são estado da partida.

| Estado percorrido | Decisão |
| --- | --- |
| Colonia: `_tick`, `_proximoId`, Gelmos, itens, tarefas em ordem, `_haConcluidas` | Salvar estado e referências por texto; `_haConcluidas` reconstruído dos estados das tarefas. |
| Colonia.Itens/Fome/Equipamento: catálogos, `_haFome`, `_haBloco`, índice do chão | Reconstruir. Salvar também itens vestidos e itens esgotados ainda referenciados por ordens. |
| Setores: `Molde` (buraco ou túnel) | Salvar o desenho junto do setor, opcional para partidas antigas. Trecho e fatia de cada ordem (`Tarefa.Ramo`, `Fatia`) saem do molde ao abrir. |
| Colonia.Obras: plantas, obras, `_sobraDaQueda`, `_usoDaEscada` | Salvar plantas, sobras fracionárias e escadas com último uso; reconstruir índice de obras a partir das tarefas. Camadas decorrem dos destinos. |
| Colonia.Plantio: `_mudas` (plantada, etapa, escala final), `_cultivos`, `_aCrescer`, `_sementes` | Salvar mudas; cultivos derivados da espécie, listas e cache reconstruídos. |
| Colonia.Producao/Encomendas/Portas: postos e filas | Salvar identidade, tipo, canto, giro, montagem, receita pelo resultado/ação, tranca, dano, cristal, geração, crescimento do casulo, urgência e encomendas em ordem. Entradas, saídas, assentos, montagem, falta, impedimento e em uso são derivados. `_lugares`, `_comTarefa`, `_aCaminho` reconstruídos. |
| Colonia.Pontes: pontes prontas e planos nos postos | Salvar pontas, células, cordas e identidade; reconstruir passagem. |
| Colonia.Prioridades | Salvar cada categoria e prioridade pelo nome; pausa decorre delas e da urgência. |
| Colonia.Nascimento: `_semChao`, `_nascimentos` | Salvar postos fixos sem chão; nascimentos são consumidos no mesmo tick, antes do retrato. |
| Colonia.Ocos/Combate/Invasoes: Ocos, danos, `_ocosQueVieram`, fim, calendário, onda, último dia | Salvar. `_portas` e `_barreiras` são buffers reconstruídos. |
| Colonia.Quedas: quedas (bloco, posição, velocidade, tombo) | Salvar separadamente do mapa: o bloco já saiu do mundo. Apoio, soltos ainda no mapa e `_aSoltar` reconstruídos. |
| Gelmo: id, nome, célula, posição, carga, equipamentos, tarefa, motivos, nado, queda, vida, inimigo, desmaio, ferido, luta ordenada, golpe, prazos de desmaio/luta/descanso/refeição/tontura, velocidade/início da queda, saciedade, trabalho | Salvar. Posição anterior igual à atual ao carregar. Alvo da luta, comidas/posições recusadas, caminho, rota, passo, busca, conferência, candidatas, tentativa de escada e socorro reconstruídos. |
| Item | Salvar id, tipo, quantidade, célula, carregador, vestido e participação na lista de soltos. |
| Tarefa | Salvar id, tipo, destino, assento, item, lugar do corpo, dono, automática, estado, motivo, executor, posto, descrição, categoria, urgência, espécie, último/próximo teste. Validade das reservas reconstruída. |
| Oco | Salvar id, saída, célula, posição, vida, cristal, origem da onda, tempo de golpe/arranque e perdido, próxima busca. Escolta, golpe visual, arrancando, sem caminho, busca/pesquisa, rota/passo/alvo, espera e desvio reconstruídos. |
| Calendario/Onda | Salvar deslocamento e tick da colônia; noite, quantidade, entradas/bordas, entraram, próximo tick, cancelada e motivo. Demais propriedades derivadas. |
| Pecas | Salvar id, forma, material, âncora, rotação e espelho. As células são recalculadas e precisam bater com os blocos do mapa. Partidas antigas, sem este campo, continuam abrindo. |
| Mundo | Salvar dimensões e todos os blocos; cópia bruta no retrato, tabela de nomes e sequências repetidas na gravação. `_alterados` e eventos reconstruídos. |
| Agua | Salvar nível, ativa, leito, teto, profundidades, vazões X/Z, piso mínimo (histerese), nascente/foz e faixa X. Não deriváveis só do terreno atual. `_parte`, mudanças e versão visual reconstruídos. |
| Reservas/Navegacao | Reconstruir donos, buffers, obstáculos e passagens a partir de tarefas, plantas adultas, postos, escadas e pontes. |
| Visual | Câmera opcional; todos os nós e eventos são criados numa cena nova. |

O retrato é feito entre ticks, na thread da simulação. A escrita recebe só cópias e pode rodar em segundo plano. A leitura limita o JSON descomprimido a 64 MiB, valida e monta uma colônia independente; não recebe a partida atual. Tipos JSON são fixos, com código de serialização gerado pelo .NET, sem escolha de tipos pelo arquivo. Conteúdo usa nomes; números locais na compactação dos blocos referem-se exclusivamente à tabela de nomes do próprio arquivo, nunca à ordem do catálogo.

Versão 5: a forja virou casulo. Ao abrir uma partida da versão 4 ou anterior, a forja pronta vira casulo no mesmo lugar e as 2 pedras e 2 barras de cobre dela vão para o chão; a obra de forja vira obra de casulo e solta o que recebeu; quem montava ou moldava recomeça.

Versão 6: o calendário mudou. Quem já enfrentou n ondas acorda no começo do dia da onda n+1; um ataque em andamento continua com os mesmos Ocos. Por isso o deslocamento do calendário pode ser negativo. Cada Oco guarda a vida cheia e o golpe dele; os de partidas antigas ficam com 250 e 10. As ondas vencidas são salvas; sem elas, valem as noites de ataque que já passaram.

Versão 7: a bancada mudou por dentro, no mesmo 2x2. As cordas que estavam guardadas na frente à direita vão para o chão ao lado, porque ali agora fica quem trabalha; quem trançava recomeça no lugar novo, sem perder fibra; a obra de bancada recebe de novo a madeira que já tinha.

Sem mudar a versão, o Gelmo ganhou três campos opcionais (`flechas`, `tipoDeFlecha` e `guarda`, o lugar marcado) e a partida ganhou `flechas`, as que estão no ar. Salvamento sem eles abre com a aljava vazia. A flecha no ar guarda também `atravessa`, da besta; sem ele, vale 0.

A bancada avançada é salva como dois postos no mesmo canto, cada um com a sua fila. Ao abrir, o jogo os junta de novo.

Sem mudar a versão, a partida ganhou campos opcionais: nome do mundo, setores (tipo, nome, prioridade, se ajudam, qual é o ativo), o setor de cada Gelmo, tarefa e obra, a prioridade própria da obra e os marcos cumpridos. Salvamento sem eles abre com um setor criado para cada tipo de serviço marcado.

Versão 8: o forno de pedra passou a guardar tudo dentro do corpo, no mesmo 2x2, e existem a fundição e o estrado de barras. Ao abrir uma partida da versão 7 ou anterior, o minério, as toras e as barras do forno vão para o chão ao lado, e quem fundia recomeça, sem perder minério nem tora. A bancada do armeiro virou a forja, no mesmo 3x2 e com o mesmo id (`base:armeiro`): a fila de encomendas continua, e quem forjava recomeça a peça.

Versão 10: a forja e a fundição ganharam um terceiro lugar de material, e a obra da forja pede cobre em vez de ferro. Ao abrir uma partida da versão 9 ou anterior, o que estava num lugar que não serve mais vai para o chão ao lado, e quem trabalhava nelas recomeça a peça.

Versão 11: as portas passaram a 2x2 e a serraria a 3x3. As de partidas da versão 10 ou anterior continuam do tamanho que tinham, com os tipos `_v10` do catálogo (`antigo`), para não abrir buraco no muro nem invadir o que está ao lado; as novas já saem no tamanho novo. Os guardadores antigos também continuam.

API: `Partidas.Capturar(colonia, data, mods, nome, camera?)` → `RetratoPartida`; `Gravar(Stream)` ou `Gravar()` → bytes; `Partidas.Carregar(Stream/byte[], catalogos, modsDisponiveis)` → `PartidaCarregada`; `LerCabecalho(Stream)` para a lista. Fluxos continuam abertos. `Colonia.Mundo` e `Colonia.Plantas` permitem reconstruir o visual. Capturar exige catálogos e deve ocorrer entre ticks; gravação não consulta mais o estado vivo. `Carregar` lança `FormatException` em português.

A Godot escreve temporário exclusivo, força o conteúdo ao disco e usa `File.Replace` (ou `File.Move` no primeiro arquivo). Só limpa os automáticos antigos depois do sucesso. Fechar e recomeçar aguardam as gravações pendentes. Não há garantia contra encerramento forçado do processo pelo sistema. Eventos dos visuais são desligados na saída da cena.

Particularidades existentes: `base:flor_amarela` e `base:flor_rosa` são decorações do gerador, fora do catálogo coletável; esses dois nomes são reconhecidos explicitamente. Receitas não têm id próprio: usa-se o resultado ou a ação dentro do posto; receitas com a mesma chave são recusadas como ambíguas. Mudanças nas regras dos mods com os mesmos ids não têm migração automática nesta versão.

Campos opcionais, sem mudar a versão: `SoAceita` no posto (o que o armazém aceita) e `Recolher` no item (monte mandado recolher). Partidas sem eles abrem com o armazém aceitando tudo e nada marcado.

## Campo opcional: giro do posto

Sem mudar a versão: `Giro` no posto, de 0 a 3 quartos de volta. Partidas sem ele abrem com o posto sem giro. Porta e lanterna continuam em `Girado`.

## Campos opcionais: fila de produção e conjuntos

Sem mudar a versão: no posto, `SoFila` (bancada ou fornalha que passou a fazer só a fila) e `Repetir`; no pedido, `Conjunto` (nome) e `Lote` (separa dois pedidos do mesmo conjunto). Partidas sem eles abrem com a produção contínua de antes.

## Campo opcional: paredes e pisos finos

Sem mudar a versão: a partida ganhou `finas`, no mesmo formato de `pecas`, com as paredes, as estruturas e os pisos de pé. Eles não estão na grade de blocos; a rotação da parede diz a borda. A obra deles é uma tarefa de construir comum. Partidas sem o campo abrem sem nenhum.

## Campos opcionais: posturas e material cavado

Sem mudar a versão: no item, `Fica` (deixado no chão de propósito); na tarefa, `Deixar`; no Gelmo, `Postura`, `Avancando` e `Voltar`. Partidas sem eles abrem com o padrão.
