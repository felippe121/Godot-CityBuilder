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
- **As atividades são definidas automaticamente pelo jogo.** O jogador não escolhe quem fica de plantão, quando, nem quem sai para exploração ou coleta.

### Efeitos do dia e da noite
- **Dia:** animais grandes ficam mais ativos; animais pequenos ficam escondidos; grandes predadores têm **100% de chance** de aparecer.
- **Noite:** animais pequenos ficam mais ativos; animais grandes ficam escondidos; predadores grandes e pequenos têm maior chance de aparecer.
- A tribo precisa de vigias noturnos.

## 5. Personagens
- Não possuem atributos (força, velocidade etc.).
- Consomem 1 unidade de alimento por quarto. Cada personagem gera 1 de consumo.
- **Descanso:** custa 1 quarto. O personagem precisa dormir; quem não descansa morre.
- **Preguiçosos:** **10% da população** são preguiçosos e **não trabalham**: não são designados como vigias nem saem para coletar. Arredondamento para baixo (assumido, ver Pendências).
- **Automático:** vigias noturnos e coleta de comida são designados pela IA da tribo. Quem não é vigia pode sair para coletar comida.
- **Cansaço:** construir cansa, e personagens cansados precisam descansar.
- **Morte por falta de sono:** após **6 quartos** sem descanso (1,5 dia). Todos precisam descansar: à noite, todos; de dia, só os vigias.
- **Fome:** sem alimento, **a cada 2 dias** (120 s) enquanto a comida estiver zerada morre **1 membro, mais o dobro da porcentagem que ele representa** (pedido por áudio: 10 de 500 = 2%, então morrem mais 4%). Arredondado para cima, mínimo 1 (assumido). Qualquer alimento zera o contador.
- **Morte por velhice:** após **200 dias** de vida.
- **Crescimento da população (ajuste do usuário por áudio):** a cada **dia**, a população cresce **10%**. Arredondado para baixo, com mínimo de 1 membro novo (assumido, ver Pendências). Substitui a reprodução por gestação de 30 dias, que não está implementada.

### Jogador e chefe
- O jogador comanda a tribo por meio de um **chefe**.
- Quando o chefe morre, a tribo recebe um novo chefe no spawn e **gasta 5 unidades de alimento**. Sem alimento para pagar, o jogo acaba.
- **Causas de morte do chefe:**
  - **Cansaço:** 6 quartos sem entrar na oca. O chefe descansa com clique direito numa oca construída.
  - **Fome:** junto com a tribo, a cada período de 2 dias sem comida.
  - **Predador:** fora da oca e a até 1,5 célula de um predador, há **10% de chance por quarto** (ajuste do usuário por áudio).
- O jogador também precisa dormir.

## 6. Recursos
- **Alimento:** obtido por caça e por coleta.
- **Materiais de construção:** obtidos por coleta/busca.
- **Coleta:** cada coletor acha **5 unidades de alimento por dia procurado**, e o mesmo rendimento vale para materiais (ajuste do usuário por áudio). É paga a cada quarto (5 por dia divididos em 4 quartos; o resto vai para o quarto seguinte). Com 18 coletores, são 90 por dia, contra 80 de consumo.
- **Armazenamento:** alimento e materiais têm, cada um, o teto da seção 7.

## 7. Construções
| Construção | Custo | Tempo | Função |
|---|---|---|---|
| Dormitório | 40 materiais | 3 dias (3 min) | Abrigo e descanso; 10 vagas (o primeiro tem 20) |
| Oca grande | 80 materiais | 3 dias (3 min) | Abrigo e descanso; 20 vagas. Tecla Q (2ª etapa do ciclo) |
| Oca nível 3 | 400 materiais | 3 dias (3 min) | Abrigo e descanso; 50 vagas. Tecla Q (3ª etapa). Tamanho 4x3 (assumido) |
| Armazém | 20 materiais | 3 dias (3 min) | Dá +20 de capacidade de materiais e de alimento; exige 2 vigias noturnos |
| Armazém nível 2 (“maior”) | 120 materiais | 3 dias (3 min) | Dá +30 de capacidade (50% a mais que o nível 1). Tamanho 3x2. Tecla W (2ª etapa). 2 vigias, ou 1 com fogueira por perto |
| Armazém nível 3 | 200 materiais | 3 dias (3 min) | Dá +40 de capacidade (o dobro do nível 1). Tamanho da oca grande (4x3). Tecla W (3ª etapa). Sempre 3 vigias, mesmo com fogueira |
| Fogueira | 10 materiais | 3 dias (3 min) | Ilumina a noite; reduz em 30% a chance de invasão de animais |
| Cerca | 10 materiais | 3 dias (3 min) | Proteção contra animais |

### Capacidade de materiais e descanso (ajustes do usuário, por áudio)
- **Materiais:** sem armazém, cabem **20**; cada armazém construído soma **20**.
- **Alimento:** teto base de **80** (ajuste do usuário por áudio, o consumo de um dia); cada armazém soma **20**.
- O excedente é perdido. Alimento inicial: 100 no código, limitado ao teto base (80). Ver Pendências.
- Descanso à noite exige **vaga numa oca**: o membro fica encostado na oca. Quem não tem vaga **fica sem descanso**.
- **Ciclo do Q (pedido por áudio):** Q seleciona a oca pequena; Q de novo, a grande; mais um Q, a nível 3; mais um Q, sai a seleção. A tecla T não é mais usada.
- **Substituir oca:** uma oca maior pode ser construída por cima de ocas menores (Dormitório < grande < nível 3). As menores são apagadas e a nova começa a ser construída. Armazéns e fogueiras não são substituídos.
- Cerca continua custando **10 materiais**.

### Armazém e guarda
- Cada armazém tem **2 vigias** designados automaticamente durante a noite. **Com fogueira construída a até 10 células do armazém, basta 1 vigia** (pedido por áudio; vale para os níveis 1 e 2, não para o nível 3). À noite, a fogueira ilumina a mesma área de raio 10 em que conta para os vigias. Os vigias patrulham **até 2 células** de distância do armazém que guardam. Se uma construção cair sobre o vigia, ele sai para a célula livre mais próxima e continua a patrulha.
- Se não houver membros suficientes para 2 vigias num armazém, ele fica com **1 vigia**. Se não houver nem para 1, fica **sem vigia**.
- Os armazéns são preenchidos na ordem de construção.
- Quem não é vigia e não é preguiçoso pode sair para coletar comida. **Todos os personagens descansam à noite, dentro de uma oca** (preguiçosos inclusive). **Vigias descansam de dia**, que é a diferença deles; de dia, preguiçosos ficam ociosos.
- **Movimento dos membros:** andam com a mesma colisão do chefe (caixa de 0,8 célula, sem atravessar água, oca ou construção, deslizando ao longo de paredes). **Árvores não bloqueiam pessoas** (chefe e membros passam por elas), mas continuam impedindo construir. Não teleportam. Construção não pode ser colocada sobre um membro, como ocorre com o chefe.
- Regra de guarda para predadores (seção 8): ver Pendências sobre o que conta como "com guarda".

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
  - **Sem guarda:** nenhum membro é perdido, mas o alimento é roubado: perda **garantida de 5%**, podendo chegar a **no máximo 10%**. Arredondamento para baixo (decidido pelo usuário): em estoques pequenos a perda pode ser 0.
- **Predador e chefe:** fora da oca e a até 1,5 célula de um predador, o chefe pode morrer (10% por quarto). Ver seção 5.

## 9. Outras tribos e combate
- Existem apenas conflitos: uma tribo ataca outra.
- Ataques são feitos aleatoriamente durante explorações.
- Resultado de um ataque bem-sucedido: ganho de alimento e de membros.
- Mecânica de combate exata (duração, resolução, perdas): a definir.

## 10. Interface e controles
- **Controles:** mouse e teclado.
- **Movimentação:** o chefe é movido com o **mouse**: clique direito define o destino e o chefe segue até lá. As **setas** do teclado também movem o chefe diretamente. A câmera segue o chefe, parecida com Warcraft. **Clique direito numa oca construída** manda o chefe entrar nela para descansar. À noite, as ocas construídas piscam em contorno, sinalizando que o jogador pode mandar o chefe descansar nelas. Oca em obra não pisca e não recebe o chefe: clicar com o direito nela mostra o tempo até a conclusão.
- **Clique esquerdo:** reservado para colocar construções (ver abaixo).
- **Construção:** cada construção da seção 7 tem uma tecla: **Q** Dormitório, **T** Oca grande, **W** Armazém, **E** Fogueira, **R** Cerca.
  - A tecla **R** faz um ciclo: cerca vertical (1 × 2 células), depois cerca horizontal (2 × 1 células), depois sem seleção.
  - Apertar a tecla seleciona a construção, que aparece presa ao cursor como prévia.
  - Clicar em uma célula válida coloca a construção.
  - Apertar a mesma tecla de novo, ou clicar de novo sem colocar, desmarca a seleção.
  - Apertar outra tecla troca a construção selecionada.
- **Debug (só em build de debug):** botão de velocidade do tempo (x1, x2, x4, x8, x16 e volta a x1); botão de concluir obras; F8 (alerta de ataque); F10 (remove 1 membro). Os botões não pegam o foco do teclado.
- **Telas:**
  - Intro: vinheta SCORPIUS de 5 s (assets em `assets/intro/scorpius/`). Qualquer tecla ou clique pula.
  - Menu principal com apenas o botão Start.
  - Tela de pausa.
  - Tela de game over.
  - Ranking.
- **HUD (sempre visível), em barra no topo da tela, no estilo Age of Empires:**
  - Linha 1: dia e quarto, número de membros, alimento (com o consumo por quarto) e materiais (estoque/capacidade).
  - Linha 2: construção selecionada à esquerda; semente e, em build de debug, os botões de debug à direita.
  - Textos usam uma paleta de interface própria, separada da paleta do mundo (ver Pendências).
  - alerta de ataque: borda da tela fica vermelha durante ataques.
- **Obra em construção** aparece com o contorno da área desde o início.
- Ao colocar uma construção, quem estiver na área é empurrado para fora.

## 11. Pontuação e ranking
- Pontuação = **total de segundos sobrevividos + soma da população ao longo da partida**.
- Pontos são computados ao morrer ou ao fim da partida.
- Ranking sem limite de entradas, no estilo fliperama.

## 12. Game over
- Ocorre quando a tribo tem **menos de 10 membros**.
- Ou quando o chefe morre e a tribo não tem **5 de alimento** para trocá-lo (ver seção 5).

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
Perguntas em aberto, levantadas após a revisão de controles e automação:
1. **Preguiçosos:** respondido: 10% da população, não trabalham. Em aberto: consomem alimento normalmente? Arredondamento de 10% (assumido: para baixo).
2. **Vigias:** respondido: 2 por armazém; com membros insuficientes, 1; sem membros para 1, nenhum. Em aberto: na seção 8, "com guarda" vale para qualquer vigia ou só para armazém com 2?
3. **Mouse:** respondido: o mouse continua como antes, com clique direito para mover o chefe.
4. **Tamanho das construções:** respondido: placeholder de 2 × 2 para todas.
5. **Materiais iniciais:** respondido: 0 por enquanto.
6. **Chance de invasão (assumido):** o GDD não dá número. Usado: 0.10 por quarto de dia e 0.25 por quarto de noite (`GameConstants.AnimalInvasionChanceDay/Night`). A fogueira reduz 30% sobre esse valor (relativo, como em `PredatorAttackRule`).
7. **Predadores: dia × noite (em aberto):** a seção 4 diz "dia: 100% de chance de aparecer" e "noite: maior chance de aparecer", o que é ambíguo. Assumido: predador de dia aparece sempre (chance de aparecer = 1.0); a chance de invasão (ataque) segue o item 6. Em aberto: qual é a chance de aparecer à noite, já que o valor diurno é 100%?
8. **Chance de sucesso da caça (assumido):** por quarto de caça, Pequeno 0.50, Grande 0.30, Predador 0.10 (`GameConstants.HuntSuccessChance*`). O GDD não define.
9. **Rendimento da caça (assumido):** alimento por caça bem-sucedida, proporcional ao tamanho: Pequeno 1, Grande 3, Predador 5 (`GameConstants.HuntFoodYield*`). O GDD só diz "proporcional ao tamanho".
10. **Chance de o predador matar o chefe (respondido por áudio):** 10% por quarto, só fora da oca e a até 1,5 célula de um predador (`AnimalSimulation.ChiefPredatorKillChance`).
11. **Morte do chefe por fome e cansaço (assumido):** fome mata o chefe junto com a tribo a cada período de 2 dias sem comida; cansaço, após 6 quartos sem entrar na oca. Os gatilhos vieram do usuário por áudio; o detalhe (fome matar o chefe a cada período, e não só uma vez) é uma escolha do agente.
12. **Alimento inicial (assumido):** 100 no código (`GameConstants.InitialFood`), limitado à capacidade (20) sem armazém. O GDD não define.
13. **Coleta de comida e materiais (respondido por áudio):** cada coletor acha 5 por dia procurado, e materiais têm o mesmo rendimento. A caça segue com os valores dos itens 8 e 9.
16. **Crescimento da população (respondido por áudio):** 10% a cada dia, sempre, sem depender de comida. Não existe limite de população. Assumido: arredondado para baixo, com mínimo de 1. Se faltar comida, a fome mata membros e o chefe (seção 5).
17. **Natalidade (pedido por áudio):** a população cresce 10% a cada dia (implementado). A oca inicial comporta 30 pessoas desde o começo (respondido por áudio), e o jogo começa com 20 membros.
14. **Paleta da interface (assumido):** textos e barra do HUD usam `HudPalette` (cores escolhidas pelo agente, fora da paleta do mundo da seção 2). Em aberto: o usuário quer outras cores?
15. **Comida e materiais (respondido por áudio):** cada um tem o próprio teto: comida base 80, materiais base 20; cada armazém soma 20 a cada um (seção 6).
