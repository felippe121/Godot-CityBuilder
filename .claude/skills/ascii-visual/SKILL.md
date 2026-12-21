---
name: ascii-visual
description: Regras para o visual ASCII em perspectiva diamante (isométrica) com paleta bege do Godot-CityBuilder: grade de caracteres, projeção isométrica, paleta, névoa de exploração e HUD. Use ao criar ou alterar qualquer elemento visual do mapa, personagens, construções ou interface.
---

# Visual ASCII do Godot-CityBuilder

Referência: seção 2 e seção 3 de `Doc/Main.md`.

## Princípios
- Todo elemento visual do mundo é um **caractere** em uma grade, não sprite.
- Perspectiva **diamante** (isométrica): a grade lógica é `(x, y)` e a tela recebe a projeção.
- Paleta **bege**: fundo e tons de bege/marrom; destaques discretos. Alerta de ataque usa **borda vermelha**, conforme o GDD.
- Aparências (cores, símbolos) podem ser escolhidas antes da partida, mas a seed controla o mundo.

## Projeção diamante
Converter coordenada lógica para tela:
```csharp
public static Vector2 GridToScreen(Vector2I cell, Vector2 tile)
{
    return new Vector2(
        (cell.X - cell.Y) * tile.X * 0.5f,
        (cell.X + cell.Y) * tile.Y * 0.5f
    );
}
```
- Desenhar do fundo para frente: ordenar por `cell.x + cell.y` (profundidade) para que elementos próximos cubram os distantes.
- Manter `tile` fixo em um só lugar (`data/`).

## Renderização
- Usar uma grade de `Label` ou `RichTextLabel` com fonte **monoespaçada**, ou um único `Control` (C#, sobrescrevendo `_Draw`) que desenha caracteres com `DrawString`.
- Para performance, redesenhar apenas células alteradas, não o mapa inteiro a cada quadro.
- Cores por célula vêm da paleta, não de literais espalhados.

## Caracteres
- Definir um dicionário de símbolos em `data/`: terreno, árvore, água, construção, personagem, animal, predador, cerca, fogueira.
- Símbolos devem caber na fonte monoespaçada escolhida. Evitar caracteres de largura variável.
- Personagens e animais precisam ser distinguíveis pelo símbolo **e** pela cor, para leitura com pouco contraste.

## Névoa de exploração
- Célula não explorada: símbolo de escuro (`' '` ou `·` em tom mais escuro).
- Explorada: mostra o terreno.
- Exploração só revela marcas; não mostra a população ou animais em tempo real (ver seção 3).

## Interface (HUD)
- Sempre visível: membros, estoque de alimento, custo de alimento por fração do dia.
- Ataque: borda vermelha da tela, com cor da paleta de alerta.
- Ícones em texto, sem imagens.

## Checklist
- [ ] Elemento tem símbolo e cor distintos dos vizinhos.
- [ ] Projeção usa `grid_to_screen`, não coordenadas de tela direto.
- [ ] Mapa é gerado a partir da seed da partida.
- [ ] Névoa aplicada a elementos não explorados.
