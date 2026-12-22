# GDD - Godot-CityBuilder

## 1. Visão geral
- **Engine:** Godot.
- **Desenvolvimento:** jogo implementado por agentes; o papel humano é verificar, fazer QA e gerar/aprovar visuais de personagens.
- **Gênero:** city builder / sobrevivência tribal, procedural.
- **Modo de jogo:** infinito, sem salvamento, sem limite de tempo e sem condição de vitória.
- **Objetivo:** sobreviver o máximo possível e acumular pontos.

## 2. Visual
- Estilo pixel art, em 2D.
- Resolução interna de 320 × 180 px, ampliada com vizinho mais próximo (pixels nítidos).
- Perspectiva ortogonal, sem isometria. A movimentação segue a grade reta.
- Tamanhos: tiles de terreno 16 × 16; personagens 16 × 16; árvores 16 × 24; animais pequenos 8 × 8; onça 24 × 16; oca 48 × 32.
- Contornos escuros de 1 px nos objetos (personagens, árvores, animais, construções). Terreno sem contorno.
- No máximo 3 ou 4 tonalidades por material.
- Pouca textura e formas facilmente reconhecíveis.
- Vegetação modular, construída com tiles reutilizáveis.
- Paleta fixa (hex):
  - Floresta: 30452C, 527543, 82AB55, A9C780.
  - Estruturas e contornos: 353936, 686C6D, B68D50, D2B078.
  - Terreno e água: CFDDB4, E2E7BC, 527C77, 86B0A0.
  - Exceção: vermelho do alerta de ataque (fora da paleta, só nesse uso).
- Todo o visual é gerado proceduralmente em código, sem arquivos de imagem de terreno ou personagens.
- Névoa de exploração: célula não explorada é escura; célula explorada fora da visão mostra só a marca do terreno, em cor sólida da paleta.
- Aparências (cores, formas) podem ser ajustadas, mas continuam dentro da paleta.

## 3. Procedural
- Tudo é procedural: mapa, eventos, visual, inimigos e demais elementos.
- O mapa é gerado a cada partida a partir de uma seed aleatória.
- Dimensão do mapa: indefinida.
- Exploração: o jogador anda pelo mapa junto com a câmera. As explorações apenas deixam marcas no mapa escuro (névoa).

## 4. Tempo e ciclo dia/noite
- Um **dia dura 1 minuto** e é dividido em **4 quartos** (15 segundos cada).
- Cada **2 quartos** formam um período: dia ou noite. Os períodos alternam.
- Cada personagem executa **1 atividade por quarto**.
- Atividades: descanso, caça, vigia, construção, coleta/busca de materiais.

### Efeitos do dia e da noite
- **Dia:** animais grandes ficam mais ativos; animais pequenos ficam escondidos; grandes predadores têm **100% de chance** de aparecer.
- **Noite:** animais pequenos ficam mais ativos; animais grandes ficam escondidos; predadores grandes e pequenos têm maior chance de aparecer.
- A tribo precisa de vigias noturnos.

## 5. Personagens
- Não possuem atributos (força, velocidade etc.).
- Consomem 1 unidade de alimento por quarto. Cada personagem gera 1 de consumo.
- **Descanso:** custa 1 quarto. O personagem precisa dormir; quem não descansa morre.
- **Cansaço:** construir cansa, e personagens cansados precisam descansar.
- **Morte por falta de sono:** após **6 quartos** sem descanso (1,5 dia).
- **Morte por velhice:** após **200 dias** de vida.
- **Reprodução:** requer comida e abrigo para acontecer, mas não gera custo antes dela. Gestação de **30 dias**, sem gasto extra durante a gestação.

### Jogador e chefe
- O jogador comanda a tribo por meio de um **chefe**.
- Quando o chefe morre, a tribo recebe um novo chefe e **gasta 5 unidades de alimento**.
- O jogador também precisa dormir.

## 6. Recursos
- **Alimento:** obtido por caça.
- **Materiais de construção:** obtidos por coleta/busca.
  - Cada busca gera 1 material.

## 7. Construções
| Construção | Custo | Tempo | Função |
|---|---|---|---|
| Dormitório | 10 materiais | 2 dias (2 min) | Abrigo e descanso |
| Armazém | 10 materiais | 2 dias (2 min) | Armazenar alimento; exige 1 guarda |
| Fogueira | 10 materiais | 2 dias (2 min) | Ilumina a noite; reduz em 30% a chance de invasão de animais |
| Cerca | 10 materiais | 2 dias (2 min) | Proteção contra animais |

### Armazém e guarda
- Cada armazém precisa de **1 guarda**.

### Cerca
- Durabilidade: 1 ponto.
- Quando um animal tenta atacar, a cerca quebra e impede o ataque.
- A cerca **não afeta a quantidade roubada**: o roubo segue as mesmas regras da seção de predadores (com guarda, o alimento não é perdido; sem guarda, perda garantida de 5%, com máximo de 10%).

## 8. Animais e predadores
- O jogo se passa na Amazônia, com animais da região.
- Total de **8 espécies**, com foco nos animais maiores.
- Animais podem atacar a tribo e roubar comida.
- Ao derrotar um predador, o ganho de alimento é proporcional ao tamanho dele.
- Ataque de predador:
  - **Com guarda:** o alimento não é perdido. Com 30% de chance, o guarda é perdido.
  - **Sem guarda:** nenhum membro é perdido, mas o alimento é roubado: perda **garantida de 5%**, podendo chegar a **no máximo 10%**.

## 9. Outras tribos e combate
- Existem apenas conflitos: uma tribo ataca outra.
- Ataques são feitos aleatoriamente durante explorações.
- Resultado de um ataque bem-sucedido: ganho de alimento e de membros.
- Mecânica de combate exata (duração, resolução, perdas): a definir.

## 10. Interface e controles
- **Controles:** mouse e teclado.
- **Movimentação:** o jogador anda pelo mapa com o personagem (chefe), com câmera parecida com Warcraft.
- **Telas:**
  - Intro com a logo do estúdio (`Doc/Logo-Scorpion.png`).
  - Menu principal com apenas o botão Start.
  - Tela de pausa.
  - Tela de game over.
  - Ranking.
- **HUD (sempre visível):**
  - número de membros;
  - estoque de alimento;
  - custo de alimento por fração do dia;
  - alerta de ataque: borda da tela fica vermelha durante ataques.

## 11. Pontuação e ranking
- Pontuação = **total de segundos sobrevividos + soma da população ao longo da partida**.
- Pontos são computados ao morrer ou ao fim da partida.
- Ranking sem limite de entradas, no estilo fliperama.

## 12. Game over
- Ocorre quando a tribo tem **menos de 10 membros**.

## 13. Escopo do MVP
- Interações e exploração.
- Inimigos (animais e tribos).
- Construções.
- Ciclo dia/noite e necessidade de descanso.
- Pontuação e ranking.

---

## 14. Itens removidos
- **Cultura** (prédio de música, bônus de alimento e bônus de ataque): removida do jogo.
- **Contato amigável** com outras tribos: removido. Só existem conflitos.

## Pendências
Nenhuma pendência aberta no momento.
