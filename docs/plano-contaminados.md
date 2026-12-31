# Plano: levar os contaminados ao jogo

Visual das duas famílias (pedra e madeira) aprovado em 30/12/2026. As regras de cada um estão em `faccoes-e-nucleo.md`.
Estado: etapa 1 feita em 30/12/2026. O Vulto está no jogo no lugar da armadura do Oco (`VisualOco.cs`), em pedra e madeira, com as regras de combate de antes. Etapa 2 feita no mesmo dia: os tipos ficam em `mods/base/inimigos.json`, `outros` em `invasoes.json` diz quantos de cada onda são Lascas, e o salvamento guarda o tipo. A vida e o golpe são fixos por tipo (Vulto 160 e 8, Lasca 80 e 7), e as ondas crescem em quantidade, até 60 por noite e 30 vivos ao mesmo tempo. Ideia aceita para depois: sentinelas de cristal (em `numeros-de-combate.md`), com foto antes. No código a classe ainda se chama `Oco`.
Etapa 3 feita no mesmo dia: o Colosso está no jogo, e vem nas ondas no lugar de um Vulto: 1 da 10ª em diante, 2 da 25ª e 3 da 50ª. Tem 600 de vida e 34 por golpe, a cada 1,7 s; um golpe sim, outro não, arremessa. As regras do arremesso e do alcance ficam em `Colonia.Arremesso.cs`. Fotos em `imagens/inimigos-fungo/colosso-arremesso.png`.
Ele prefere caminhos com folga dos lados; no aperto passa assim mesmo, e o corpo encosta nas paredes.

## Animação: uma vez por corpo, e não por família
Pedra e madeira usam o mesmo esqueleto, com as mesmas medidas. Cada animação é feita uma vez e serve às duas.
O corpo é feito de pedaços duros, então cada pedaço segue um osso só: não há pele para dobrar.

| Esqueleto | Quem usa | Animações |
|---|---|---|
| Curvado | Lasca, Vulto, Colosso e Fundeiro, cada um com o seu tamanho | parado, andar nos punhos, bater, levar golpe, cair |
| Curvado, extras | Colosso: arremessar. Fundeiro: pegar a pedra e atirar. Lasca: enrolar-se em bola e se abrir | uma ou duas por tipo |
| Quatro patas | Matriz | parado, andar, criar e arremessar a Lasca, levar golpe, cair |

O andar é ajustado por tamanho: a Lasca dá passos curtos e rápidos; o Colosso, longos e pesados.

## Etapas
Cada uma termina com algo para ver. A seguinte só começa com aprovação.

1. **Vulto, só visual.** Versão leve em pedra e madeira, esqueleto e as cinco animações. Entra no lugar da armadura do Oco, com as regras de hoje.
   Fotos e um vídeo curto das animações antes de entrar no jogo. Cada inimigo sorteia a família ao nascer.
2. **Tipos de inimigo.** Vida, golpe, velocidade e tamanho passam para `mods/base/inimigos.json`, e cada onda de `invasoes.json` diz quantos vêm de cada tipo. Salvamento guarda tipo e família. Entra a Lasca.
3. **Colosso.** Arremesso de 2 blocos de altura e 4 de distância; o Gelmo cai tonto, como nos tombos de hoje. Precisa de caminho para corpo largo.
4. **Fundeiro.** Feito em 30/12/2026; nas ondas desde 31/12/2026, a partir da 6ª. 120 de vida, 10 de perto e pedrada de 20 a cada 4 s, até 12 blocos. Regras em `Colonia.Pedradas.cs`, fotos em `imagens/inimigos-fungo/fundeiro-pedrada.png`. A pedra vai para onde o Gelmo estava; muro e porta a seguram, sem se estragar. A pedra some da mão em `SOLTA` = 0,46 de "atirar" e volta quando ele pega outra nas costas. Pedra contaminada em arco, com dano em quem ela acerta. Muros e ameias protegem.
5. **Matriz.** Cria Lascas e as arremessa; os poros deixam o Gelmo lento e mais fraco. Feita em 31/12/2026; nas ondas a partir da 12ª. Regras em `Colonia.Ninhada.cs` e `mecanicas.md`, foto em `imagens/inimigos-fungo/matriz-no-jogo.png`. A Lasca some da mão em `SOLTA` = 0,46 de "atirar", que dura 2,8 s; ao cair, ela se abre com "cair" ao contrário.
6. **Números.** Vida, defesa e dano com o desenvolvedor, depois de todos existirem. Proposta em `numeros-de-combate.md`.

A infecção da árvore-mãe no lugar do roubo do Coração é outro plano.

## Desempenho
- Meta: 30 inimigos na tela a 60 FPS no PC de referência.
- Dois níveis de detalhe no Vulto (o de longe tem 1.500 triângulos); um terceiro, se 30 na tela pesarem. Pedra e madeira têm malhas próprias (7.300 triângulos cada no Vulto, de perto), e todos os inimigos de uma família dividem o material.
- Cogumelos na mesma malha do corpo; orelhas-de-pau somem de longe. Sem luz de verdade nos olhos: só cor acesa.

## Regra para gerar os modelos
Um Blender por vez, em prioridade baixa. Prévia antes da versão final. Nunca junto com o jogo ou os testes.

## A decidir
1. Pedra e madeira diferem só na aparência ou também na resistência.

Decidido: Colosso e Matriz derrubam a porta. O Colosso só dá a volta se houver passagem aberta a poucos passos.
