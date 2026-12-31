# Plano: armaduras dos guerreiros e lanceiros, e contaminação por poros

Pedido de 31/12/2026. Os três guerreiros e os dois lanceiros foram aprovados em 31/12/2026 e estão no jogo, no lugar do conjunto do cavaleiro.
As receitas dos cinco estão no jogo (`plano-receitas-soldados.md`); o modo debug também os cria prontos.

## Modelos
| Nível | Espada | Capacete | Peito | Escudo | De longe |
|---|---|---|---|---|---|
| 1. Cobre | curta, cabo de madeira | aberto, rosto à mostra | malha simples de cobre sobre couro | redondo, de madeira, com detalhes de cobre | laranja, escudo redondo |
| 2. Ferro | reta, guarda em cruz | fechado, com fenda | placa e saiote de lâminas | medieval, em ponta, verde com a semente | claro, elmo quase reto em cima |
| 3. Ferro com bronze | lâmina escura de fio dourado | fechado, com crista | placa escura, braçadeiras e botas | maior, escuro, com a semente âmbar | preto e dourado, crista alta |

### Lanceiros
| Soldado | Arma (mão direita) | Cabeça | Corpo | Braço esquerdo | Dano |
|---|---|---|---|---|---|
| Lanceiro | lança de madeira com ponta de ferro | chapéu de ferro, rosto à mostra | gibão de linho com manto de malha | livre | 10 encostado, 20 a 2 blocos |
| Lanceiro de ferro com bronze | lança escura, ponta de fio dourado | elmo de aba, com grade e ponta | a mesma armadura do nível 3 | escudo grande, quase da altura dele | 13 encostado, 26 a 2 blocos |

- O âmbar do ferro com bronze brilha à noite na viseira, na arma, no peito e no escudo.
- Em todos, a pedra âmbar do peito continua mostrando fome e ferimento.

## No jogo
- Alcance do golpe, contado da beirada do corpo do inimigo: espada 1 bloco, lança 2. A lança não atravessa muro nem porta. É o campo `alcance` do equipamento em `itens.json`.
- Lança, regra dele de 31/12/2026: a 2 blocos o golpe é crítico (o dobro) e vem em dupla, um quando o inimigo entra ali e outro quando sai. Encostado, é fraca:
  a de ferro fica entre o martelo (8) e a espada de cobre (12), e a de bronze passa um pouco a de cobre. Código em `Colonia.Lanca.cs`.
  - A dupla cabe no meio segundo que o Vulto leva para cruzar um bloco. Depois dela há 1,8 s de descanso: contra um inimigo parado a 2 blocos, ela dá menos dano por segundo que a espada de ferro.
  - Quem vem na direção dele é esperado em guarda, com a lança recuada. Quem passa longe, ele vai esperar mais à frente no caminho.
  - Contra um Vulto (160 de vida), do primeiro golpe até cair: cobre 14 golpes, lanceiro 14, ferro 10, lanceiro de bronze 11, guerreiro de bronze 8.
- Defesa somada: cobre 41%, ferro 65%, guerreiro de bronze 80%, lanceiro 26%, lanceiro de bronze 87% (aguenta uma vez e meia o guerreiro de bronze).
- A lança ataca com as duas mãos (`estocar`), com o escudo grande de pé à frente; andando, vai em pé na mão direita. A espada vai na cintura e sai da bainha contra um inimigo (`andar_espada`, `golpear`).
- Desenho cheio: `ferramentas/guerreiro.py`. Modelo leve e movimentos: `ferramentas/soldados.py`, que gera `soldados.glb` e `soldados_animacoes.glb`; quem os abre é `ModelosSoldado.cs`.
- Conjuntos prontos do modo debug: `Colonia.Soldados`, em `Colonia.Debug.cs`.
- Dano, defesa e lentidão dos itens novos são provisórios.
- Ícones: `ferramentas/icones_soldados.py`, tirados dos próprios modelos.

## Ideia do desenvolvedor, ainda em aberto
- Bronze do jogo: ferro + cobre + estanho, na fundição. É o melhor metal e o material do nível 3.
- Os poros do fungo dos inimigos dão dano extra e contaminam o Gelmo.
- Efeitos da contaminação: lentidão, armadura mais fraca, tristeza e vida que volta mais devagar.
- O bronze reduz a contaminação e os efeitos.

## A definir com ele
- O que é a tristeza no jogo: ela não existe hoje.
- Como se cura, quanto dura e se passa de um Gelmo para outro.
