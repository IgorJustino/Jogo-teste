# Trilho, carrinho e túnel (visual aprovado em 30/12/2026; trilho e carrinho no jogo)

Modelos: `ferramentas/trilho.py`. Fotos em `imagens/trilho-e-carrinho.png` e `imagens/trilho-subida.png`; vídeo em `imagens/carrinho-empurrado.mp4`.

## O que o desenvolvedor pediu (30/12/2026)
- Dois trilhos: madeira e ferro, madeira e cobre. Cada peça ocupa 1 bloco. Reto, curva, subida e descida, na ideia do Minecraft.
- Carrinho de 1 bloco, de madeira com rodas de ferro, em caixa reta e escura, para pedra e minério. Também uma versão de dois juntos.
- O Gelmo empurra o carrinho.
- Ordem de túnel: uma área de 3x3 ou de 5 de comprimento por 3 de largura, em parede ou no chão, que se estica para a frente e aceita subida e descida.
- O trilho do túnel fica na extrema esquerda ou direita, e os Gelmos o põem enquanto cavam.
- A pedra vai direto para o carrinho. Cheio, um Gelmo o empurra para fora, até um armazém com descarga automática.
- Ideia mais simples, dele também: uma estrutura pronta de 3x3 no meio do túnel, onde o Gelmo descarrega o que leva, e de onde o carrinho sobe.
- Ele ainda vai mandar a referência da interface. **Não começar o túnel antes dela.**

## Recomendação
Fazer a versão simples primeiro. A estação e o carrinho servem às duas ideias: a versão completa só troca o lugar onde se descarrega,
da estação para o carrinho parado na ponta do trilho.

## Etapas, cada uma jogável sozinha
1. Trilho: marcar arrastando; reto, curva e subida se escolhem pelos vizinhos. **No jogo desde 30/12/2026**; regras em `mecanicas.md`.
2. Carrinho entre duas estações, empurrado por um Gelmo. A de fora descarrega sozinha no armazém ao lado. **No jogo desde 30/12/2026**, só o simples.
3. Ordem de túnel: seção escolhida, esticar para a frente, subir e descer 1 bloco por bloco.
4. Trilho automático no lado escolhido do túnel, e o carrinho seguindo quem cava.

## A decidir
- Capacidade. Um túnel de 3x3 rende perto de 110 cascalhos por bloco avançado (9 células a 12,5): com 100 por carrinho, seria uma viagem a cada bloco.
  No jogo, o simples leva 200 (a confirmar). Sugestão para o duplo: 400.
- Diferença entre ferro e cobre. Sugestão: o carrinho anda mais rápido no ferro. Hoje os dois são iguais.
- Custo e visual das estações, escolhidos sem ele: estrado com duas caixas, guindaste na carga e esteira na descarga.
- Largura do túnel: com 3 blocos o meio do teto fica a 2 das paredes e se sustenta. Se a área puder ficar mais larga, precisará de escoras.

Todo carrinho parado mostra o motivo: trilho interrompido, vazio, sem quem empurre, armazém cheio.
