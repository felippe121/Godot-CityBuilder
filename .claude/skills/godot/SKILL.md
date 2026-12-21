---
name: godot
description: Convenções para desenvolver o Godot-CityBuilder em Godot 4.8 (build mono) com C#: estrutura de cenas, sinais, autoloads, build com dotnet, testes headless e exportação. Use ao criar ou alterar cenas, scripts C#, autoloads ou configuração do projeto Godot.
---

# Godot 4.8 (mono, C#) no Godot-CityBuilder

Fonte de verdade das regras do jogo: `Doc/Main.md` (GDD). Antes de implementar uma mecânica, leia a seção correspondente lá.

## Ambiente
- Engine: **Godot 4.8-stable, build mono**, em `D:\Godot_v4.8-stable_mono_win64`.
- Linguagem: **C#** (não GDScript). Scripts são classes que herdam de `Node`, `Node2D`, `Control`, etc.
- Executável do editor: `D:\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe` (confirmar o nome exato do `.exe` na pasta).
- Requer .NET SDK compatível com a versão do Godot mono 4.8 instalado.

## Estrutura do projeto
```
res://
  scenes/        # .tscn (main, menus, mundo, HUD)
  scripts/       # .cs, espelhando a estrutura das cenas
  autoload/      # singletons (ex.: GameClock, Score)
  systems/       # lógica pura C# sem nós: tempo, sobrevivência, combate, ranking
  data/          # constantes e tabelas (construções, espécies de animais)
  assets/        # logo (Doc/Logo-Scorpion.png é a fonte), fontes
  tests/         # testes dos sistemas puros
```
- Ao criar o projeto, deixar `.csproj` e `.sln` na raiz. Versionar ambos.
- `.gitignore` deve cobrir `.godot/`, `bin/` e `obj/`.

## Convenções C#
- Namespace por pasta: `CityBuilder.Systems`, `CityBuilder.Scripts`, etc.
- Nomes: classes e métodos em `PascalCase`; campos privados em `_camelCase`; constantes em `PascalCase`.
- Atributos de exportação: `[Export]` apenas para o que deve ser editável no Inspetor.
- Scripts de nó devem ter o nome da classe igual ao nome do arquivo.
- Usar `partial class` para scripts com `.tscn` associado, como o Godot gera.

## Regras de arquitetura
- **Lógica do jogo fora da UI.** Sistemas como o relógio de quartos, necessidade de descanso e cálculo de pontos devem ser classes C# puras (sem herança de `Node`), testáveis sem cena.
- **Sinais e eventos.** Usar `[Signal]` com delegates `EventHandler` do Godot para a UI, ou eventos C# (`event Action<int>`) dentro dos sistemas. A UI nunca altera o estado do jogo diretamente.
- **Autoloads só para estado global** (tempo da partida, pontuação). Evitar autoload para tudo.
- **Constantes do GDD em `data/`**, não espalhadas pelo código: duração do dia (1 min), quartos por dia (4), descanso máximo sem dormir (6 quartos), idade máxima (200 dias), game over (menos de 10 membros), custo de construção (10 materiais), tempo de construção (2 dias).
- **Aleatoriedade por seed.** Toda geração procedural usa `System.Random` (ou `RandomNumberGenerator` do Godot) construído com a seed da partida, para que a mesma seed gere o mesmo mapa.

## Tempo do jogo
- Contador de quartos baseado em `delta` no `_Process`, não `Timer` espalhado.
- Pausa deve parar o relógio (`GetTree().Paused`).

## Build e testes
- Compilar: `dotnet build` na raiz do projeto, ou pelo editor (botão de build C#).
- Testes de sistemas puros: projeto xUnit separado em `tests/`, referenciando as classes de `systems/`. Rodar com `dotnet test`.
- Criar o teste antes de implementar cada regra numérica do GDD.

## Exportação
- Presets em **Projeto > Exportar**. Exportação C# exige o template mono correspondente à versão 4.8.
- Não commitar credenciais de assinatura.

## Checklist antes de concluir uma tarefa Godot
- [ ] `dotnet build` sem erros.
- [ ] Cena abre sem erros no editor.
- [ ] Nenhum `GD.Print` de debug esquecido.
- [ ] Valores numéricos vêm de `data/`, não de literais.
- [ ] `dotnet test` passa, se a regra for numérica.
