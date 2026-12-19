# Plano do Aurora (15/12/2026)

## O que o usuário escolheu
- Partes: barra de tarefas e Menu Iniciar (sem Dock separado e sem widgets)
- Aparência: cores e tema, papel de parede, cursor e ícones, cantos e transparência
- Estilo: limpo, inspirado no Mac (sem marca nem logo da Apple)
- Desempenho: equilíbrio (religar só a transparência e os efeitos que fazem diferença)
- Quer o modo "por dentro" (barra de vidro/estilo Dock) desde a versão 0.1

## Dois jeitos de mudar o visual
1. **Oficial:** o programa muda opções que o próprio Windows oferece (registro do usuário, papel de parede, cursores). É seguro, não quebra com atualização e dá para desfazer.
2. **Por dentro:** coloca código dentro da barra de tarefas e do Menu Iniciar (Explorer) para redesenhá-los.
   Decisão: usar o **Windhawk** (gratuito e de código aberto) com as extensões "Windows 11 Taskbar Styler" e
   "Windows 11 Start Menu Styler", em vez de escrever um injetor próprio.
   Riscos: a barra pode travar ou sumir até reiniciar o Explorer; atualizações do Windows (ainda mais nesta
   versão de teste, a 26300) podem quebrar o visual; cada extensão desliga com um clique.

## Tecnologia
- C# / .NET 10 (já instalado), painel em WPF com o visual do Windows 11.
- Medições no PC (15/12): janela WPF moderna ~110 MB **só enquanto está aberta**; janela simples ~46 MB;
  programa invisível parado ~22 MB e 0% de processador; programas Electron gastam de 200 a 400 MB.
- Metas: painel fechado = 0 MB. Qualquer "ajudante" que fique rodando (por exemplo, para o papel de parede animado) deve gastar menos de 30 MB e perto de 0% de processador parado.

## Versão 0.1 (protótipo)
- Tema claro/escuro, cor de destaque (paleta suave) e transparência ligada/desligada
- Barra de tarefas: ícones no centro ou à esquerda; esconder os botões de Pesquisa, Widgets e Visão de tarefas
- Papel de parede (imagem)
- 3 visuais prontos
- Barra "vidro/Dock" pelo Windhawk (se instalado)
- Botão **Desfazer tudo**

## Versão 0.2 (feita em 15/12/2026)
- Painel em abas: Visual, Barra e Iniciar, Cursor, Ícones de pastas
- Cursores: conjuntos da pasta Documents\ICONS\cursors (lê o arquivo .crs), tamanho, prévia
- Menu Iniciar: organização, recentes, dicas (oficial) + visual pelo "Windows 11 Start Menu Styler"
- Ícones de pastas (oficial, com "Tirar ícone"), usando os .ico de Documents\ICONS
- Lista completa de visuais das extensões do Windhawk (54 da barra), com ★ nos de estilo limpo
- Widgets: o Windows protege essa opção (UCPD); o Aurora abre a tela de Configurações
- Medido: painel aberto ~160 MB / ~115 MB privada; 0% de processador parado; fechado = 0

## Versão 0.3 (em andamento): "Ajudante Aurora", um programa pequeno sempre ligado
- [feito] **Alternador de janelas (Alt+Tab) com estilos:** Fileira, Carrossel, Pilha 3D e Grade.
  `src/AuroraAjudante`: .NET sem WPF/WinForms, só janelas do Windows. Usa as miniaturas ao vivo
  oficiais do Windows (DWM thumbnails); escuta o Alt+Tab com o gancho de teclado oficial
  (WH_KEYBOARD_LL, sem entrar em outros programas). Liga pela aba "Alt+Tab" (entrada em Inicializar);
  "Desfazer tudo" desliga. Medido: parado ~2 MB de memória ativa (7 MB reservados) e 0% de processador.
  Limite do Windows: com uma janela de administrador na frente, aparece o Alt+Tab normal.
- **Papel de parede animado** que pausa sozinho com jogo ou janela em tela cheia.
- Meta: menos de 30 MB e perto de 0% de processador parado.
- Religar as animações oficiais de janelas (abrir, minimizar e maximizar) como opção.

## Pedidos avaliados e não recomendados
- **Janelas "gelatina" (wobbly):** exigiria colocar código dentro do programa que desenha todas as
  janelas (dwm.exe). Se falhar, a tela pode ficar preta. Não fazer.

## Depois
- Deixar o painel mais leve quando aberto; cursor original do Aurora; temas salvos pelo usuário

## Não fazer
- Trocar arquivos do sistema (ícones do sistema inteiro) e usar ExplorerPatcher
- Nada que desligue o Windows Defender, o Windows Update ou a segurança
