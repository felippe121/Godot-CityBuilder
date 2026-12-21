---
name: gdd-sync
description: Mantém o código do Godot-CityBuilder alinhado ao GDD em Doc/Main.md. Use antes de implementar, alterar ou balancear uma regra do jogo, e ao encontrar um valor numérico ou mecânica que não está claro no GDD.
---

# Sincronização com o GDD

`Doc/Main.md` é a fonte de verdade das regras. O código deve refletir o GDD, não o contrário.

## Stack
- Godot 4.8 mono, C#. Ver a skill `godot` para as convenções de código.

## Antes de implementar
1. Leia a seção do GDD que trata da mecânica.
2. Se houver pendência ou valor ausente, **pare e pergunte ao usuário**. Não invente números.
3. Anote no commit ou na descrição qual seção do GDD a mudança implementa.

## Valores já definidos (resumo)
- Dia: 1 minuto, 4 quartos, 2 quartos por período.
- Descanso: 1 quarto. Morte por sono após 6 quartos sem descanso.
- Idade máxima: 200 dias. Gestação: 30 dias.
- Consumo: 1 alimento por personagem por quarto.
- Construções: 10 materiais, 2 dias (2 minutos).
- Armazém: exige 1 guarda. Fogueira: -30% de chance de invasão.
- Predador com guarda: alimento não é perdido; guarda pode morrer com 30%.
- Predador sem guarda: nenhum membro perdido; alimento roubado 5% garantido, máximo 10%.
- Cerca: quebra e bloqueia o ataque; não altera a quantidade roubada.
- Troca de chefe: custo de 5 alimentos.
- Game over: menos de 10 membros.
- Pontuação: segundos sobrevividos + soma da população ao longo da partida.
- Cultura: **removida do jogo**. Contato amigável: **removido**.

## Quando o GDD mudar
- Atualize `Doc/Main.md` primeiro, depois o código.
- Registre a mudança na seção de pendências se ainda não estiver fechada.

## Sinais de desalinhamento
- Literal numérico no código que não está no GDD.
- Mecânica implementada que não tem seção no GDD (ex.: cultura).
- Mecânica do GDD sem implementação, quando marcada no escopo do MVP.
