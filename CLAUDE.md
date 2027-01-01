# Projeto: Pedravento (nome provisório), jogo de construção de castelos

Visual e números: `docs/visao.md`. Mecânicas, regras contra travamento e ordem de construção: `docs/mecanicas.md`.
Povo, história e inimigos: `docs/identidade-forja-de-cristal.md`. Facções, árvore-mãe e fungo (ideia em validação): `docs/faccoes-e-nucleo.md`.

Mistura de Castle Story (construir bloco a bloco e defender) com Timberborn
(gerenciar uma colônia e sua produção). O jogador comanda trabalhadores que mineram,
carregam e constroem um castelo num terreno contínuo, com vales e montanhas.
O mapa tem tamanho limitado; não é infinito.
Plano: lançamento gratuito, beta antes da versão final.

## Sobre o desenvolvedor
- Engenheiro de software web. Novo em desenvolvimento de jogos e em Godot.
- Responda em português do Brasil. Explique conceitos de jogos quando aparecerem.

## Stack
- Godot 4.8, edição .NET, com C# (.NET 10), renderizador "mobile"
- JSON para conteúdo. Lua (MoonSharp, a validar) para mods fica para depois da primeira meta
- Terreno de blocos próprio em C#, sem o plugin Voxel Tools
- Editor: VS Code. Sistema: Windows

## Arquitetura
- Simulação em C# puro, sem referência à Godot, testável com `dotnet test`.
- A Godot cuida só de visual, entrada, som e interface.
- O jogo base é o primeiro mod: conteúdo em `mods/base`, carregado pelo mesmo
  sistema que os mods da comunidade usam.
- Identificadores com prefixo do mod, como `base:pedra`.
- Mods não carregam DLLs. Lua roda com acesso restrito.
- A simulação avança em passos fixos (ticks), separados do FPS.
- O estado do mundo deve ser fácil de salvar; salvamentos usam ids de texto, não números.
- Nenhuma ordem some em silêncio: é executada, espera com motivo visível ou é cancelada pelo jogador.
- A função do Gelmo vem do equipamento, não de profissão fixa.
- Estabilidade: cálculo próprio de ligação dos blocos com o chão.
  A física da engine só entra em pedaços que estão caindo.
- Multiplayer fica fora da primeira versão, mas a simulação não deve impedi-lo.

## Desempenho
- Meta: 60 FPS em 1080p, mapa médio, 30 trabalhadores.
- PC de referência: notebook i7 de 11ª geração, Iris Xe, 8 GB de RAM.
- Terreno dividido em pedaços; atualizar só o que mudou.
- Cálculo de rotas distribuído entre quadros ou em segundo plano.
- Evitar alocações dentro do loop do jogo.

## Limites legais
- Não copiar código, modelos, texturas, sons, textos, nome ou personagens
  (Bricktrons) de Castle Story, nem os de Timberborn (castores, facções, prédios).
  Só a inspiração nas mecânicas.
- Registrar a origem e a licença de todo asset de terceiros.

## Primeira meta
1. Um terreno pequeno de blocos, com relevo e câmera.
2. 5 trabalhadores que mineram, carregam e constroem uma parede marcada.
3. Blocos sem apoio desabam.
4. Contador de FPS na tela.

Fora do escopo por enquanto: multiplayer, editor de mapas, Steam Workshop, mods em Lua,
e o que vier depois da etapa atual em `docs/mecanicas.md`.

## Regras de trabalho
- Uma tarefa pequena por vez. Mostrar o plano antes de criar sistemas novos.
- Compilar e rodar os testes antes de dizer que terminou.
- Avisar antes de editar arquivos `.tscn`, que podem estar abertos na Godot.
- Pedir confirmação antes de adicionar dependências.

## Padrão para construção nova
- Toda construção mostra o desenho azul sob o cursor (vermelho onde não pode) e enquanto está em obra, com o mesmo modelo do posto pronto, sem riscos.
- Malha única entra em `ModelosColonia.Posto`; peças à parte, só em `MontarPeca` (`godot/Colonia/VisualColonia.Modelos.cs`). Nunca monte o modelo em outro lugar.
- Posto sem modelo próprio usa o estrado do tamanho dele. Item que não é posto (porta, ponte, trilho, peça) tem prévia e obra próprias e segue a mesma cor, de `Silhueta`.
- Antes de dizer que terminou, ver na tela os três estados: cursor, obra e pronto.

## Pastas e comandos
- `src/Simulacao`: regras do jogo, em `Terreno`, `Conteudo` (catálogos dos mods), `Salvamento` e `Colonia`.
  `Colonia` se divide em `Caminhos`, `Construcao`, `Producao` e `Defesa`; o namespace é sempre `Simulacao.Colonia`.
  O mapa sai de `GeradorTerreno` (relevo), `GeradorMinerios` (jazidas e minério solto) e `GeradorPlantas`. Planos em `docs/plano-mundo.md` e `docs/plano-sentinelas.md`.
- `tests/Simulacao.Testes`: testes. `mods/base`: conteúdo do jogo base. `ferramentas`: geradores de texturas e do Gelmo.
- `godot`: visual. `Cenario` (terreno, água, plantas, peças), `Colonia` (Gelmos e Ocos), `Interface` (controles,
  câmera e painéis), `Shaders` e `modelos`. A cena `Principal.tscn` e `Principal.cs` ficam na raiz.
  A interface é montada por código: `Estilo` (cores, molduras, ícones), `PainelTopo`, `BarraDeOrdens`, `JanelaBancada`, `PainelSetores` (aba da direita), `FichaDaObra` (clique na silhueta) e `PainelMundo` (nome do mundo, Colônia, Estoque, Marcos e Invasões). As peças comuns ficam em `PecasDaInterface.cs`.
  Setores e prioridades: `Colonia.Setores.cs` e `Colonia.Prioridades.cs`; marcos: `Colonia.Marcos.cs` e `mods/base/marcos.json`. Plano em `docs/plano-setores.md`. Pausa e velocidade usam
  `Engine.TimeScale`: o que deve andar com o jogo pausado usa `Relogio.Real` no lugar do `delta`.
  O menu inicial e o do Esc são o `MenuDoJogo` (ações em `Principal.Menu.cs`), por cima da mesma cena: `_comecarNoMenu` decide se ela abre no menu ou no mapa.
  O modo debug (`PainelDebug`, ligado no Esc) cria inimigos e Gelmos no clique e constrói na hora; as regras ficam em `Colonia.Debug.cs`. Inimigo novo no catálogo já ganha botão.
  `FerramentaBuraco` marca o buraco com escada de terra (regras em `Colonia.Buracos.cs`; a ordem por camadas, em `Colonia.Camadas.cs`); `FerramentaTunel`, os túneis puxados de 4 em 4 (regras em `Colonia.Tuneis.cs`). Os dois desenhos são `Molde.cs`, guardados no `Setor`, e o traço comum é o `Tracado`. `Cenario/Corte.cs` é a visão por camadas (Ctrl + roda): visual novo no mapa precisa se esconder com `Corte.Esconde`.
  `Controles.Selecao.cs` é o retângulo de seleção e o que se faz com o escolhido; `AreaFina`, a folha fina das áreas no chão. As silhuetas são o próprio modelo: pedra em `VisualPecas`, porta em `VisualPorta`.
  Parede e piso finos não entram na grade de blocos: ficam nas bordas em `Terreno/Finas.cs`, com as regras em `Colonia.Finas.cs`, o desenho em `MalhaPedaco.Novas.cs` e o visual em `Cenario/VisualFinas.cs`.
  `BalaoDoItem` mostra nome e carga dos selecionados. As ordens diretas (parar, soltar, atacar perto) estão em `Colonia.Ordens.cs`.
  `MenuRadial` é a roda de ordens do botão direito segurado, uma para ferramentas e outra para os Gelmos escolhidos; `LinhaDoCaminho`, a linha do Gelmo selecionado até o objetivo.
  O armazém único é o posto `base:deposito`, com o lugar `*tudo`; posto com `antigo` só existe para partidas salvas (ver `docs/salvamento.md`, versão 11). O Gelmo que sobrou com o item na mão está em `Colonia.MaosCheias.cs`.
  Quedas: o apoio de lado e o das vigas ficam em `Estabilidade.cs`, e o desenho das vigas em planos, em `Colonia.Vigas.cs`; a pedra que perde a de baixo, o tombo dos inimigos e as pedras na cabeça, em `Colonia.Quedas.cs`.
  Posturas e mover atacando ficam em `Colonia.Posturas.cs`; aplainar, em `Colonia.Aplainar.cs`; mover, copiar e repetir obra marcada, em `Colonia.Projetos.cs` e `Controles.Projeto.cs`.
  Mover um script exige levar o `.uid` junto e corrigir o caminho na cena ou no `GD.Load`.
- Compilar: `dotnet build Jogo.sln`. Testar: `dotnet test tests/Simulacao.Testes`.
- Texturas do mod base: `dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas`.
  O chão é desenhado em quadradinhos de 1/12 de bloco. `nome_2.png` é outra versão de `nome.png`; com três ou mais, `terreno.gdshader` recorta pedaços de 2x2 blocos, sorteia, gira e espelha.
  Se o jogo ou o editor estiver aberto, gere numa pasta à parte e copie depois.
- Sons do mod base: `dotnet run ferramentas/GerarSons.cs -- mods/base/sons`. Quem os toca é `godot/Som/Sons.cs`.
- Modelo do Gelmo (Blender 5.3): `PEDRAVENTO_GELMO_ETAPA=base blender --background --factory-startup --python ferramentas/gelmo_aparencias.py -- godot/modelos` gera `gelmo.glb` sem barba, bigode nem flores, que o jogo prende à parte. Rodar `gelmo.py` direto para lá poria pelos em dobro.
  A forma vem de `ferramentas/gelmo_bloco.py`; `gelmo.py` faz a versão leve, as animações e as ferramentas de pedra. Os momentos do pulo (`SAIU`, `POUSOU`) se repetem em `Pulo.cs`. "levantar" vai de deitado (0) a sentado (0,5) e em pé (1), e quem escolhe o ponto é `Gelmo.Levantada`; o passeio dos ociosos fica em `Colonia.Passeio.cs`. "pegar" dura o mesmo que `Colonia.DuracaoDoManuseio`; "martelar", "martelar_baixo" e "martelar_alto" seguem a altura da obra; "escalar" toca na escada (para descer, de trás para a frente), e o muro em que ela encosta e a saída pelo alto ficam em `Escalada.cs`.
- Cabelos, barbas e bigodes dos Gelmos: o mesmo comando, com `ferramentas/gelmo_aparencias.py` e `godot/modelos`; os desenhos de origem (e o das expressões, ainda fora do jogo) estão em `ferramentas/aparencias`. A cor vai nos vértices. Quem escolhe e prende as peças é `BonecoGelmo.Aparencia.cs`; o capacete esconde o cabelo.
- Árvores do mapa (média, pinheiro e seis frutíferas, com e sem frutas, 3 níveis de detalhe), toco e toras: o mesmo comando, com `ferramentas/arvores.py` e `godot/modelos/arvores.glb godot/modelos/toras.glb`. Fotos, também das frutíferas: `-- foto saida.png macieira,mangueira`. A regra do corte fica em `Colonia.Corte.cs`. A queda e as toras soltas ficam em `TorasSoltas.cs`.
- Jardim do jogo (flores, horta, cogumelos, cristais, colmeias, mel, lanternas e vasos): o mesmo comando, com `ferramentas/jardim.py` e `godot/modelos/jardim.glb`. Junta os desenhos de `horta.py`, `colmeia.py`, `mel.py` e `decoracao.py`; quem os abre é `ModelosJardim.cs`.
- Capim e arbustos que dão fibra: o mesmo comando, com `ferramentas/mato.py` e `godot/modelos/mato.glb`. O desenho de cada arbusto vem de `ModelosJardim.Desenho`; as espigas do capim, de `folha.gdshader`. Sem sombra e sem vento, para não pesar.
- Ícones do jardim, tirados dos próprios modelos: o mesmo comando, com `ferramentas/icones_jardim.py` e `mods/base/interface/icones [parte/total | nome,nome]`.
- Terra arada: o mesmo comando, com `ferramentas/horta.py` e `godot/modelos/horta.glb`. Fotos das hortaliças e dos cogumelos: `-- foto saida.png`; das frutas de perto, com `frutas` no fim; da beterraba e da cenoura, com `raizes`.
- Fotos das colmeias, abelhas e flores: o mesmo comando, com `ferramentas/colmeia.py` e `-- foto saida.png natural|transporte|flores`.
- Fotos das lanternas e dos vasos: o mesmo comando, com `ferramentas/decoracao.py` e `-- foto saida.png lanternas|vasos`.
- Trilhos: o mesmo comando, com `ferramentas/trilho.py` e `-- modelo godot/modelos/trilho.glb`. Regras em `Colonia.Trilhos.cs`, visual em `VisualTrilhos.cs`. Carrinho e peças das estações: `-- carrinho godot/modelos/carrinho.glb`; regras em `Colonia.Carrinhos.cs`, visual em `VisualCarrinhos.cs`, que repete as medidas dos eixos. Fotos: `-- foto saida.png [subida]` ou `-- video saida.mp4`; pedem o Gelmo com a animação "empurrar". Plano em `docs/plano-trilho.md`.
- Fotos dos favos, potes, flecha de mel e plantas de cristal: o mesmo comando, com `ferramentas/mel.py` e `-- foto saida.png mel|cristal|cores|frutos`.
- Soldados do jogo (três guerreiros e dois lanceiros), modelo leve e movimentos: `blender --background --factory-startup --python ferramentas/soldados.py -- pecas godot/modelos/soldados.glb` (1,5 minuto; `previa` no fim faz em 30 s) e `-- animacoes godot/modelos/soldados_animacoes.glb`. Fotos dos movimentos: `-- poses pasta estocar golpear`. `ACERTA` e `RECUO` se repetem em `BonecoGelmo.cs`; quem abre os modelos é `ModelosSoldado.cs`, pela `forma` do item. Alcance e crítico da lança: `alcance` e `critico` em `itens.json`; a luta dela, em `Colonia.Lanca.cs`, que também diz à animação `estocar` em que ponto estar (`Gelmo.Movimento`).
- Desenho cheio e fotos desses soldados: o mesmo comando, com `ferramentas/guerreiro.py` e `-- docs/imagens/guerreiro [previa] [espadas|lancas] [fila|costas|perto|todos|longe|noite]`. Plano em `docs/plano-guerreiro.md`.
- Arco, besta, aljava e flechas: o mesmo comando, com `ferramentas/arqueiro.py` e `godot/modelos/arqueiro.glb`. A corda é do jogo (`ModelosArqueiro.cs`); os momentos de "atirar" e "besta" se repetem entre `gelmo.py`, `ArcoNaMao` e `BestaNaMao`.
- Shoiko (com os lugares de pedra, toras, tábuas e barras) e cesto: o mesmo comando, com `ferramentas/mochilas.py` e `godot/modelos/shoiko.glb`; depois, com `godot/modelos/cesto.glb`.
- Molde dos recheios (caixa, cesto e montes): o mesmo comando, com `ferramentas/recheios.py` e `godot/modelos/recheios.glb`.
- Caixote de feira do armazém com comida: o mesmo comando, com `ferramentas/caixote_feira.py` e `godot/modelos/caixote_feira.glb`. Quem enche os quatro é `ModelosJardim.Caixotes`.
- Estrado, caixas, pedras e toras: o mesmo comando, com `ferramentas/armazem.py` e `godot/modelos/armazem.glb`.
- Serraria, serra, tábuas e estacas: o mesmo comando, com `ferramentas/madeira.py` e `godot/modelos/madeira.glb`.
- Bancada de corda e tecido: o mesmo comando, com `ferramentas/corda.py` e `godot/modelos/bancada.glb`. Fotos e vídeo: `-- pasta [corda|tecido|lado|estados|giro|medidas|video-corda|video-tecido]`.
  A manivela do jogo segue a animação `manivela` do Gelmo: as medidas `MANIVELA_*` ficam em `gelmo.py`, e a correia de `VisualBancada.cs` repete as de `corda.py`.
- Barras, forno de pedra e fundição: o mesmo comando, com `ferramentas/fornos_leves.py` e `-- modelo barra|pedra|pedra-dupla|fundicao godot/modelos/barra|forno|forno_duplo|fundicao.glb`.
  Forja, armeiro e bancadas de tiro saem do mesmo gerador, com o desenho de `oficina.py`: `-- modelo forja|armeiro|bancada_de_arco|bancada_avancada saida.glb`.
  Depois de gerar um modelo, `godot --headless --path godot --import` o atualiza para quem roda sem abrir o editor.
  Passa o desenho cheio para a versão leve, em 1 a 2 minutos por modelo; `LEVE_RAPIDO=1` faz uma prévia em 40 s, e `-- conferir modelo.glb foto.png` a fotografa. As medidas das pilhas se repetem em `VisualForno.cs`.
- Portas: o mesmo comando, com `ferramentas/portas.py` e `godot/modelos/portas.glb`; os três ícones: `-- mods/base/interface/icones`; foto: `-- saida.png`. Quem as abre é `VisualPorta.cs`.
- Árvore-mãe e semente: o mesmo comando, com `ferramentas/arvore.py` e `godot/modelos/arvore.glb`; o casulo, com `godot/modelos/casulo.glb`.
- Fotos dos inimigos contaminados (proposta, fora do jogo): o mesmo comando, com `ferramentas/contaminados.py` e `-- docs/imagens/inimigos-fungo lasca|vulto|fundeiro|colosso|matriz|pedra|madeira [previa]`.
- Inimigos leves, com esqueleto e animações: o mesmo comando, com `ferramentas/inimigos.py` e `-- modelo vulto|lasca|colosso|fundeiro|matriz arquivo.blend [previa]`; depois `-- poses arquivo.blend pasta [animação]`, `-- foto arquivo.blend saida.png`, `-- video arquivo.blend saida.mp4` ou `-- jogo arquivo.blend godot/modelos/vulto.glb`. Um Blender por vez. O arquivo do Vulto é `docs/imagens/inimigos-fungo/vulto.blend`. `VisualOco.cs` repete `ANDAR`, `ACERTA` e `ARREMESSA`. O arremesso do Colosso fica em `Colonia.Arremesso.cs`; a pedrada do Fundeiro, em `Colonia.Pedradas.cs`, e a pedra no ar, em `PedrasNoAr.cs`; as Lascas e os esporos da Matriz, em `Colonia.Ninhada.cs`. Os tempos de "atirar" (`SOLTA`) se repetem em `inimigos.json`.
- Inteligência dos inimigos: em quem batem, `Colonia.Caca.cs`; por onde vão e o que derrubam, `Colonia.Ocos.cs` e `BuscaDoOco.cs`. Regras em `docs/mecanicas.md`, testes em `InteligenciaTestes.cs`.
- Sentinela de cristal: o mesmo comando, com `ferramentas/sentinela.py` e `godot/modelos/sentinela.glb`; fotos: `-- docs/imagens/sentinela estados|perto [previa]`. Regras em `Colonia.Sentinelas.cs`, visual em `VisualSentinela.cs`.
- Ícones da interface: `blender --background --factory-startup --python ferramentas/icones.py -- mods/base/interface/icones [nome,nome]`. O nome do arquivo vem do id:
  item `tabua.png`, forma `forma_duplo.png`, posto `posto_serraria.png`. As maquetes aprovadas são `docs/interface/index.html` e `setores.html`. O ícone `obras.png` sai de `docs/interface/obras.svg`, com `ferramentas/icone_obras.gd`.
- Ícones das armas, escudos, capacetes e armaduras, tirados de `soldados.glb`: o mesmo comando, com `ferramentas/icones_soldados.py` e `mods/base/interface/icones [nome,nome]`. Receitas dos conjuntos e do bronze: `docs/plano-receitas-soldados.md`.
- Rodar: compilar e depois `godot --path godot`.
