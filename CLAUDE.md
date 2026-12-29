# Projeto: Pedravento (nome provisório), jogo de construção de castelos

Visual e números: `docs/visao.md`. Mecânicas, regras contra travamento e ordem de construção: `docs/mecanicas.md`.
Povo, história e inimigos: `docs/identidade-forja-de-cristal.md`.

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
  Mover um script exige levar o `.uid` junto e corrigir o caminho na cena ou no `GD.Load`.
- Compilar: `dotnet build Jogo.sln`. Testar: `dotnet test tests/Simulacao.Testes`.
- Texturas do mod base: `dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas`.
- Modelo do Gelmo (Blender 5.3): `blender --background --factory-startup --python ferramentas/gelmo.py -- godot/modelos/gelmo.glb docs/imagens/gelmo-animacoes.png`.
- Rodar: compilar e depois `godot --path godot`.
