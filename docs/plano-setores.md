# Setores de trabalho, ficha da obra e marcos (no jogo desde 30/12/2026)

O desenvolvedor escolheu a v1, com a aba da direita e as setas da v2 no lugar das barras de sinal. Fotos: `imagens/setores-no-jogo-*.png`.

## O que ficou de fora
- Escavação: abertura do túnel, comprimento, rumo e lado do trilho. A aba usa a ordem de cavar que já existia.
- Plantação e derrubada: "replantar", "deixar jovens" e "colher de novo".
- Ficha: "copiar" e "selecionar o muro todo". O − e o + dela mudam os Gelmos do setor, não só os da obra.
- Marcos: recompensa por estrela. Os objetivos de `mods/base/marcos.json` são exemplos, até ele definir os de verdade.

Maquete clicável: `interface/setores.html`. Fotos: `imagens/interface-setores-*.png`.

## O que o desenvolvedor pediu
- Clicar na silhueta de uma obra abre uma caixa: nome, descrição, Gelmos designados, prioridade e lista de recursos.
- Prioridade em cinco níveis: interrompida, baixa, neutra, alta e muito alta. Ela pode tirar um Gelmo de outra tarefa.
- Embaixo, à direita, um botão de martelo e serra abre a aba dos setores de obra. O que se posiciona entra no setor escolhido: muro, trilho, armazém, bancada. O setor tem prioridade, quantidade de Gelmos e a soma do que pede.
- Botões iguais para escavação, derrubada, colheita de fibra e plantação, com a lista do que foi marcado e um símbolo em cima de cada planta.
- O menu de baixo continua, reorganizado.
- No alto, no meio, o nome do mundo escolhido pelo jogador, com dois botões de cada lado.
- Marcos em estrelas: objetivos do jogo, a definir por ele.

## Telas propostas
| Tela | Como abre |
|---|---|
| Ficha da obra | clique na silhueta |
| Obras, Escavação (C), Derrubada (V), Colheita (G), Plantação (H) | cinco botões embaixo, à direita |
| Colônia: todos os setores numa tabela | alto, à esquerda do nome |
| Estoque: o que há, quanto muda por dia e quanto as obras pedem | alto, à esquerda do nome |
| Marcos | alto, à direita do nome, ou nas estrelas |
| Invasões | alto, à direita do nome |

Dois formatos para os setores: **A**, aba na direita com todos na mesma coluna (recomendado); **B**, cartões embaixo, que mostram poucos setores de cada vez.
No menu de baixo ficam selecionar (que também desmarca e desmonta) e os oito grupos de construção. Cavar, cortar, colher e plantar passam para a direita; "urgente" vira a prioridade muito alta.

## Regras no jogo, a confirmar jogando
1. Tudo que se posiciona vai para o setor ativo, escrito acima do menu de baixo. Dá para mudar uma obra de setor depois.
2. A obra segue a prioridade do setor, a não ser que receba uma só dela.
3. Gelmo designado trabalha no setor dele. Sem serviço possível ali, ajuda os outros, se a opção estiver ligada.
4. Gelmo sem setor continua como hoje: serviço mais perto, na ordem das prioridades.
5. Só "muito alta" interrompe quem já está trabalhando fora dali. As outras valem na próxima escolha, para ninguém ficar indo e voltando.
6. Quem está equipado para lutar não conta como trabalhador.
7. Setor interrompido guarda o que já foi entregue. Todo setor parado mostra o motivo.
8. A cor do setor é a cor da silhueta no mapa.
9. A aba de escavação cobre o túnel de `plano-trilho.md`: abertura de 1x2, 3x3 ou 5x3, comprimento, rumo e lado do trilho.

## Marcos, só como exemplo
Cinco estrelas: Acampamento, Vila, Fortaleza, Reino e Lenda, com 3 ou 4 objetivos cada. Completar uma pode abrir uma construção.
Objetivos e recompensas da maquete são inventados para preencher a tela; o desenvolvedor define os de verdade.

## Etapas (1 a 5 feitas; a 6 falta)
1. Prioridade em cinco níveis e ficha da obra.
2. Setores de obra: criar, escolher o ativo, designar Gelmos, somar material; menu de baixo reorganizado.
3. Derrubada, colheita e plantação como setores, com os símbolos no mapa.
4. Nome do mundo, Colônia, Estoque e Invasões.
5. Marcos.
6. Escavação com trilho e carrinho.

## Versões 2 e 3 da maquete
A primeira versão usava barras de sinal para a prioridade; o desenvolvedor recusou o símbolo e pediu para manter a aba (formato A).
- **v2, `interface/setores-v2.html`**: a aba da direita. Prioridade com nome escrito e setas: pausa, seta para baixo, traço, seta para cima, duas setas. Um controle vai de transparente a opaco.
- **v3, `interface/setores-v3.html`**: sem aba. Cada setor tem uma placa no lugar dele no mapa; o clique abre a caixa ali do lado. Os botões da direita abrem um mural embaixo, em cinco colunas: a coluna é a prioridade. Arrasta-se o cartão entre colunas e o Gelmo entre setores.
