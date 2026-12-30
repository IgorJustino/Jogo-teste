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

## Pastas e comandos
- `src/Simulacao`: regras do jogo, em `Terreno`, `Conteudo` (catálogos dos mods), `Salvamento` e `Colonia`.
  `Colonia` se divide em `Caminhos`, `Construcao`, `Producao` e `Defesa`; o namespace é sempre `Simulacao.Colonia`.
- `tests/Simulacao.Testes`: testes. `mods/base`: conteúdo do jogo base. `ferramentas`: geradores de texturas e do Gelmo.
- `godot`: visual. `Cenario` (terreno, água, plantas, peças), `Colonia` (Gelmos e Ocos), `Interface` (controles,
  câmera e painéis), `Shaders` e `modelos`. A cena `Principal.tscn` e `Principal.cs` ficam na raiz.
  A interface é montada por código: `Estilo` (cores, molduras, ícones), `PainelTopo`, `BarraDeOrdens` e `JanelaBancada`. Pausa e velocidade usam
  `Engine.TimeScale`: o que deve andar com o jogo pausado usa `Relogio.Real` no lugar do `delta`.
  Mover um script exige levar o `.uid` junto e corrigir o caminho na cena ou no `GD.Load`.
- Compilar: `dotnet build Jogo.sln`. Testar: `dotnet test tests/Simulacao.Testes`.
- Texturas do mod base: `dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas`.
- Sons do mod base: `dotnet run ferramentas/GerarSons.cs -- mods/base/sons`. Quem os toca é `godot/Som/Sons.cs`.
- Modelo do Gelmo (Blender 5.3): `blender --background --factory-startup --python ferramentas/gelmo.py -- godot/modelos/gelmo.glb docs/imagens/gelmo-animacoes.png`.
- Conjunto do cavaleiro: `blender --background --factory-startup --python ferramentas/cavaleiro.py -- godot/modelos/cavaleiro.glb`.
- Arco, besta, aljava e flechas: o mesmo comando, com `ferramentas/arqueiro.py` e `godot/modelos/arqueiro.glb`. A corda é do jogo (`ModelosArqueiro.cs`); os momentos de "atirar" e "besta" se repetem entre `gelmo.py`, `ArcoNaMao` e `BestaNaMao`.
- Shoiko (com os lugares de pedra, toras, tábuas e barras) e cesto: o mesmo comando, com `ferramentas/mochilas.py` e `godot/modelos/shoiko.glb`; depois, com `godot/modelos/cesto.glb`.
- Molde dos recheios (caixa, cesto e montes): o mesmo comando, com `ferramentas/recheios.py` e `godot/modelos/recheios.glb`.
- Estrado, caixas, pedras e toras: o mesmo comando, com `ferramentas/armazem.py` e `godot/modelos/armazem.glb`.
- Serraria, serra, tábuas e estacas: o mesmo comando, com `ferramentas/madeira.py` e `godot/modelos/madeira.glb`.
- Bancada de corda e tecido: o mesmo comando, com `ferramentas/corda.py` e `godot/modelos/bancada.glb`. Fotos e vídeo: `-- pasta [corda|tecido|lado|estados|giro|medidas|video-corda|video-tecido]`.
  A manivela do jogo segue a animação `manivela` do Gelmo: as medidas `MANIVELA_*` ficam em `gelmo.py`, e a correia de `VisualBancada.cs` repete as de `corda.py`.
- Barras, forno de pedra e fundição: o mesmo comando, com `ferramentas/fornos_leves.py` e `-- modelo barra|pedra|pedra-dupla|fundicao godot/modelos/barra|forno|forno_duplo|fundicao.glb`.
  Forja, armeiro e bancadas de tiro saem do mesmo gerador, com o desenho de `oficina.py`: `-- modelo forja|armeiro|bancada_de_arco|bancada_avancada saida.glb`.
  Depois de gerar um modelo, `godot --headless --path godot --import` o atualiza para quem roda sem abrir o editor.
  Passa o desenho cheio para a versão leve, em 1 a 2 minutos por modelo; `LEVE_RAPIDO=1` faz uma prévia em 40 s, e `-- conferir modelo.glb foto.png` a fotografa. As medidas das pilhas se repetem em `VisualForno.cs`.
- Árvore-mãe e semente: o mesmo comando, com `ferramentas/arvore.py` e `godot/modelos/arvore.glb`; o casulo, com `godot/modelos/casulo.glb`.
- Ícones da interface: `blender --background --factory-startup --python ferramentas/icones.py -- mods/base/interface/icones [nome,nome]`. O nome do arquivo vem do id:
  item `tabua.png`, forma `forma_duplo.png`, posto `posto_serraria.png`. A maquete aprovada é `docs/interface/index.html`.
- Rodar: compilar e depois `godot --path godot`.
