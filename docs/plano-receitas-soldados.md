# Receitas dos cinco soldados e de onde vem o bronze

No jogo desde 31/12/2026, com os custos que ele definiu. Os modelos e as regras de luta estão em `plano-guerreiro.md`; as receitas, em `mods/base/postos.json`.
O que está marcado com * é sugestão minha.

## De onde vem o bronze
1. **Minério de estanho**, novo, na pedra. Raro e fundo, para obrigar a cavar túnel. São 4 jazidas de 35 blocos nas montanhas altas, nunca à vista; as quantidades dos três minérios estão em `plano-mundo.md`.

2. **Barras simples**: 10 minérios = 1 barra, para ferro, cobre e estanho. É assim na fornalha hoje; a fundição continua rendendo 2.*
3. **Barra de bronze** (a liga dos três metais): 4 barras de ferro + 3 de cobre + 1 de estanho = 4 de bronze, em 20 s, **só na fundição**.*
   Cada barra de bronze gasta duas barras comuns, então o melhor metal custa o dobro do ferro. O estanho é o que menos entra, porque é o mais raro.

Uma jazida tem 35 blocos de estanho. Na fundição, isso dá 70 barras de estanho, ou 280 de bronze: uns 15 soldados.

## Receitas
Tempo na forja: 5 s, mais 5 s por barra de metal.*

| Conjunto | Arma | Escudo | Cabeça | Corpo |
|---|---|---|---|---|
| Guerreiro de cobre | 3 cobre + 3 tábuas | 2 cobre + 8 tábuas* | 1 cobre | 4 cobre + 2 tecidos |
| Lanceiro de ferro | 2 ferro + 6 tábuas | não usa | 1 ferro | 1 ferro + 5 tecidos |
| Guerreiro de ferro | 4 ferro + 2 tábuas | 4 ferro + 8 tábuas* | 4 ferro | 6 ferro |
| Guerreiro de bronze | 4 bronze + 2 tábuas | 4 bronze + 8 tábuas* | 4 bronze | 6 bronze |
| Lanceiro de bronze | 1 ferro + 1 bronze + 6 tábuas* | 8 bronze + 16 tábuas* | 4 bronze | 6 bronze (a mesma) |

As 8 tábuas do escudo são a regra que ele deu antes; o escudo grande leva o dobro.

### Custo do conjunto inteiro
| Conjunto | Metal | Outros | Forja |
|---|---|---|---|
| Guerreiro de cobre | 10 cobre | 11 tábuas, 2 tecidos | 70 s |
| Lanceiro de ferro | 4 ferro | 6 tábuas, 5 tecidos | 35 s |
| Guerreiro de ferro | 18 ferro | 10 tábuas | 110 s |
| Guerreiro de bronze | 18 bronze (18 ferro, 13,5 cobre, 4,5 estanho) | 10 tábuas | 110 s |
| Lanceiro de bronze | 19 bronze + 1 ferro (20 ferro, 14,25 cobre, 4,75 estanho) | 22 tábuas | 120 s |

O ferro sobe de 7 para 18 barras. Só para derreter, uma fornalha leva 6 minutos por soldado de ferro, e uma fundição, 4.
O de bronze leva uns 8 minutos de uma fundição, contando a liga. Com ondas a cada 12 minutos, é cerca de um soldado de bronze por onda para cada fundição.

## Escudo grande
A defesa das peças se soma. O elmo (13%) e a armadura (32%) já dão 45%, e o escudo de bronze normal dá 35%.

| Escudo grande | Defesa total | Dano que passa | Aguenta, comparado ao guerreiro de bronze |
|---|---|---|---|
| Como era, 40% | 85% | 15% | 1,3 vez |
| **No jogo: 42%*** | 87% | 13% | 1,5 vez |
| 1,5 vez o número do escudo: 52,5% | 97,5% | 2,5% | 8 vezes |
| O dobro do número: 70% | 100% | nada | não morre |

## O que mudou junto
- A forja custa 1 barra de cobre, e não mais de ferro, para o conjunto de cobre poder vir primeiro.
- A janela da forja tem 20 receitas em quatro abas: Cobre, Ferro, Bronze e Trilhos. O número ao lado do nome conta as encomendas daquela aba.
- A forja e a fundição têm um terceiro lugar de material. Partidas antigas abrem normalmente (versão 10 do salvamento).
- O estrado de barras guarda ferro ou bronze de um lado, cobre ou estanho do outro. O armazém e as estações do carrinho aceitam minério de estanho.
- Mapas já salvos não têm estanho. Para fazer bronze é preciso começar um mundo novo.
- O mundo mudou em 31/12/2026: o estanho agora vem em jazidas (ver `plano-mundo.md`).

## O que fica de fora
- Contaminação por poros e a proteção do bronze contra ela.
- Transformar uma peça antiga na seguinte.
- O âmbar é só enfeite: não entra no custo.
