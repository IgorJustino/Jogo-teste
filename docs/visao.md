# Pedravento (nome provisório)

Escala: 1 bloco = 1 m = 1 unidade Godot.

1. **Clima:** acolhedor de dia, tenso à noite. Ciclo de 20 min: 13 dia, 2 entardecer, 5 noite.
   À noite, só tochas e janelas dão luz quente (raio 8).
2. **Luz:** fim de tarde. Sol a 25° do horizonte, cor #FFD5A7, força 2,7, sombras suaves.
   Céu #6FA3C7 no topo e #F2C9A0 no horizonte. Luz ambiente #6A6450, força 1,4, metade dela vinda do céu.
   Medida no muro: #B8A07D no sol e #4C453A na sombra, que fica com uns 45% do brilho; embaixo do horizonte, #6B6A58, a luz rebatida do chão. O horizonte segue claro porque aparece no fim do mapa.
   Névoa exponencial #E3C7A8, densidade 0.002 (cerca de 33% a 200 m).
3. **Estilo:** textura simples, sem contorno: chão em pixels macios, pedra dos Gelmos pintada à mão. 128 px por bloco, rugosidade 0.8 a 1.0,
   sem metal exceto ferramentas. Exceção: gelatina, cristal e bronze. 3 a 4 tons por material.
4. **Chão:** mundo Três picos: campo aberto com um rio, montanhas nos cantos e encostas em degraus, 256x256, desnível de 48 blocos.
   - Desenhado em quadradinhos macios de 1/12 de bloco, em várias versões sorteadas, com manchas grandes de tom. Detalhes só em 2D.
   - Sombras: o jogador pode desligá-las no menu do topo. Em 1080p, na Radeon integrada, elas custam de 14 a 21 FPS.
   - Grama #456C28 (de #30531F a #608A39), com trevos, folhas caídas, pedrinhas, margaridas e falhas de terra. Tufos em 10% da área, mais moitas de capim no vale e na área inicial.
   - Terra #6B4A2F, com pedrinhas. Camada de 3 blocos sob a grama.
   - Pedra #85878A, com veios claros #A9A59B. Aparece em encostas acima de 50°.
   - Neve #E8EEF2, lisa, só acima da altura 40.
5. **Árvores:** cerca de 900 no mapa, em bosques com clareiras de 12 a 20 blocos.
   - Pinheiro: 7 a 9 blocos, copa de 3, #3F5E3A. Encostas, 1 a cada 12 m².
   - Carvalho: 5 a 6 blocos, copa redonda de 5, #6E8436. Vale, 1 a cada 80 m².
   - Área inicial de 40x40 plana e sem árvores. Até 1.500 triângulos, 3 LODs.
6. **Pedras e plantas:** rochas de 1 a 2 blocos, cerca de 150, junto às encostas.
   Arbustos de 0,8 bloco, cerca de 400, na borda dos bosques.
   Flores #D9A441 e #B5546A, em grupos de 5 a 8, só perto da água.
7. **Quem são:** Gelmos, povo barrigudo de pedra terracota e musgo, com barba de musgo florida e uma semente no peito.
   Aparência, cores e história em `identidade-forja-de-cristal.md`.
8. **Corpo:** 1,7 bloco de altura, 1,3 de largura com os braços. Robusto e caricato. Cabeça = 1/3 da altura,
   mãos grandes, pernas curtas. Até 11.000 triângulos de perto e 2.900 a mais de
   30 blocos da câmera, cerca de 30 ossos, cor nos vértices e textura de cor e relevo.
   Modelo próprio, esculpido por `ferramentas/gelmo_bloco.py` e levado ao jogo por `ferramentas/gelmo.py`; animações em `imagens/gelmo-animacoes.png`.
9. **Roupa:** avental, cinto e luvas de couro, e punhos. Cor dos punhos + ferramenta = função:
   lenhador verde #4F7A4A, pedreiro azul #4A6C8C, construtor ocre #C98A2E, guarda vinho #8C3B3B.
10. **Jeito:** animados, um pouco atrapalhados. Andam a 2,5 blocos/s, 1,8 com carga.
    Animações: parado, andar, carregar, cortar, minerar, plantar, colher, construir, pular um bloco, tropeçar (2% das viagens) e comemorar.
    O tropeço não atrasa a tarefa.
11. **Castelo:** base de pedra talhada #9A968C, andares de madeira escura #4B3424,
    telhado de ardósia #55606B, bandeiras na cor do jogador.
12. **Construir:** blocos de 1x1x1 e 2x1x1; peças prontas: porta 2x3, escada, janela, telhado e ameia.
    O jogador faz a planta, os Gelmos executam.
    Bloco sem apoio até 3 blocos de distância não pode ser colocado.
13. **Inimigos:** os Ocos, armaduras vazias movidas por névoa, que vêm roubar o Coração.
    Primeiro ataque na noite 3, depois a cada 2 noites, com aviso de 60 s.
14. **O que gosto (hipótese, confirmar):** Castle Story: ver o castelo subir bloco a bloco pelas mãos dos
    trabalhadores. Timberborn: água e relevo que mudam o jeito de construir.
15. **O que irrita (detalhado em `mecanicas.md`):** Castle Story: trabalhadores que travam ou ignoram ordens.
    Timberborn: pouca ameaça externa, então defender não importa.
    **Diferencial:** cada trabalhador mostra o que faz e por que parou, e o castelo precisa resistir
    tanto à água quanto aos ataques.
