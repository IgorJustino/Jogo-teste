# Números de combate: proposta

Só o Vulto (160 de vida, 8 de golpe), a Lasca (80 e 7), o Colosso (600 e 34, a partir da onda 10), o Fundeiro (120, pedrada de 20 e 10 de perto, a partir da onda 6), a Matriz (120 e 6, a partir da onda 12), a vida fixa e as novas quantidades das ondas estão no jogo. O resto é o ponto de partida para a etapa 6 de `plano-contaminados.md`, depois de todos os inimigos existirem.
O desenvolvedor levantou os valores de Castle Story em 30/12/2026. Usamos só as **proporções** como referência de gênero;
os números, as regras e o código são nossos. Nenhum arquivo ou código extraído daquele jogo entra neste repositório.

## O que a comparação ensina (Gelmo com 100 de vida, soco de 8)

| Medida | Referência | Hoje aqui | Proposta |
|---|---|---|---|
| Espada, em socos | 2 | 2 (16) | manter 16 |
| Lança, em socos | 2,7 | não existe | 21 |
| Vida útil do cavaleiro completo, em Gelmos sem nada | 2, mais o escudo | 2,9 (65% de defesa) | manter; rever quando o escudo mudar |
| Inimigo pequeno, vida em Gelmos | 0,7 | Lasca 0,8 | manter 80 |
| Inimigo comum, vida em Gelmos | 1,4 | Vulto 1,6 (160) | feito: um Gelmo perde, dois ganham |
| Gigante, vida em Gelmos | 7 | Colosso 6 (600) | feito |
| Gigante, golpes para derrubar um Gelmo | 3 | Colosso 3 (34 por golpe) | feito |
| Golpes do inimigo comum para abrir pedra | 40 | 30 | manter 30 (36 s) |
| Madeira em relação à pedra | metade | não existe como bloco | metade: 15 golpes |
| Golpes do gigante para abrir pedra | 3 | Colosso 4 (7 s) | feito |
| Portas em relação a um bloco de pedra | 1, 2 e 4 vezes | 0,3, 0,7 e 1,7 | 0,5, 1 e 2 (180, 360 e 720) |

## Ideias de regra que valem adaptar
1. **Papéis no muro.** Lasca e Vulto quase não abrem pedra; quem abre é o Colosso. O muro ganha valor, e o Colosso vira alvo prioritário.
2. **Colosso não recua** ao ser ferido.
3. **Escudo com fôlego.** O bloqueio pela frente gasta fôlego em vez de vida; sem fôlego, o golpe passa. Troca os 30% fixos de hoje.
4. **Inimigo se cura** devagar se ficar um tempo sem levar dano. Castiga a defesa que só arranha.

## Sentinela de cristal (no jogo desde 30/12/2026)
Defesa construída que atira sozinha, porque o número de Gelmos é limitado. Os valores ficam em `mods/base/postos.json`.

Aprovado pelo desenvolvedor: gasta lascas de cristal, um Gelmo a recarrega, só atira no que enxerga, pode ser quebrada, quantidade limitada pela árvore-mãe; 10 de dano a cada 1,5 s, alcance de 14 blocos.

Escolhido por mim, a confirmar jogando: custa 4 toras e 10 s de montagem; 4 lascas de carga, de qualquer cor, com 10 tiros cada (400 de dano por carga cheia, ou 2,5 Vultos); 2, 4, 6 e 8 sentinelas conforme o tamanho da árvore-mãe; 150 de resistência, como os outros postos.

O inimigo não a persegue: só bate nela se ela estiver no caminho. Desenho em `ferramentas/sentinela.py`, com fotos em `imagens/sentinela/`.

## O que não seguir
- Armadura como vida extra: a nossa reduz o dano e já funciona.
- Níveis de personagem: a força do Gelmo vem do equipamento.
