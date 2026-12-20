# Temas da barra da Aurora

Cada arquivo `.json` desta pasta é um tema da barra de tarefas. O nome do arquivo
precisa começar com `Aurora_` (só letras, números e `_`). O painel mostra no grupo "Da Aurora".
Os `Aurora_Jogo*.json` são gerados por `scripts/temas/barras-jogos.py`.

Quem desenha a barra é a extensão **Windows 11 Taskbar Styler** do Windhawk. O tema
só diz o que ela deve mudar:

| Campo           | O que é |
|-----------------|---------|
| `nome`          | Nome que aparece no painel. |
| `descricao`     | Uma frase sobre o tema. |
| `jogo`          | Opcional: nome do jogo que inspirou o tema (vai para o grupo "Inspiradas em jogos"). |
| `cores`         | Opcional: 4 cores da miniatura (barra, botão, botão em uso e borda). |
| `base`          | Um tema pronto da extensão para usar por baixo (ex.: `DockLike`), ou `""`. |
| `clicarAtraves` | `true` deixa clicar através das partes vazias da barra (bom para barra flutuante). |
| `constantes`    | Valores do tema base que você quer trocar, no formato `Nome=Valor`. |
| `estilos`       | Lista de `alvo` (qual pedaço da barra) e `estilos` (o que mudar nele). |
| `recursos`      | Opcional: `Chave=Valor` para trocar recursos do Windows. |

A linguagem dos alvos e estilos é a da extensão:
https://github.com/ramensoftware/windows-11-taskbar-styling-guide

Dica: `{ThemeResource SystemAccentColorDark3}` usa a cor de destaque escolhida na Aurora.
