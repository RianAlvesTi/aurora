# Plano da Aurora (15/12/2026)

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
- Widgets: o Windows protege essa opção (UCPD); a Aurora abre a tela de Configurações
- Medido: painel aberto ~160 MB / ~115 MB privada; 0% de processador parado; fechado = 0

## Versão 0.3 (em andamento): "Ajudante Aurora", um programa pequeno sempre ligado
- [feito] **Alternador de janelas (Alt+Tab) com estilos:** Fileira, Carrossel, Pilha 3D e Grade.
  `src/AuroraAjudante`: .NET sem WPF/WinForms, só janelas do Windows. Usa as miniaturas ao vivo
  oficiais do Windows (DWM thumbnails); escuta o Alt+Tab com o gancho de teclado oficial
  (WH_KEYBOARD_LL, sem entrar em outros programas). Liga pela aba "Alt+Tab" (entrada em Inicializar);
  "Desfazer tudo" desliga. Medido: parado ~2 MB de memória ativa (7 MB reservados) e 0% de processador.
  Limite do Windows: com uma janela de administrador na frente, aparece o Alt+Tab normal.
- [feito] Mais estilos de Alt+Tab: Arco, Roda gigante, Só ícones e Destaque (8 no total).
- [feito] **Papel de parede animado "Aurora"**: faixas de luz nas cores do destaque, atrás dos ícones
  (camada de fundo do Windows pedida com 0x052C; no Windows 11 24H2+ a janela vira filha do Progman,
  logo abaixo do SHELLDLL_DefView, com WS_EX_LAYERED). Desenha 320x180, suaviza até a metade da tela e
  o Windows só dobra. Medido: ~2 ms por quadro a 15 quadros/s = 1,8% de um núcleo; pausa (0%) com jogo,
  tela cheia, apresentação ou janela maximizada. Velocidade: Calma / Normal / Viva.
- O ajudante liga só o que estiver marcado (HKCU\Software\Aurora: AltTab, PapelAnimado) e fecha sozinho
  se nada estiver ligado. Inicializar: valor "Aurora".

- [feito] **Instalar com 1 clique** (aba Barra e Iniciar): instala o Windhawk pelo winget e as extensões
  Taskbar Styler e Start Menu Styler direto de mods.windhawk.net (versions.json → <versão>.wh.cpp + <versão>_64.dll),
  registrando igual ao botão "Instalar" do Windhawk (Engine\Mods\64, ModsSource, HKLM\SOFTWARE\Windhawk\Engine\Mods,
  opções iniciais lidas do código, userprofile.json). Decisão: a Aurora NÃO injeta código por conta própria; usa o Windhawk.
- [feito] **Temas próprios da Aurora para a barra** (src/Aurora/Temas/Barra/*.json, aparecem com ✦): Aurora Ilha,
  Aurora Vidro, Aurora Faixa. Ao trocar para outro visual ou Desfazer tudo, voltam os estilos que a pessoa tinha.
- [feito] Papel animado visível de verdade no Windows 11 26300: só aparece se a imagem for entregue por Direct3D
  (swap chain "blt", DXGI_SCALING_STRETCH) E com SetLayeredWindowAttributes(255) DEPOIS do SetParent no Progman.
  GDI, UpdateLayeredWindow e as outras ordens ficam invisíveis (testado na tela real). Usa WARP (software):
  ~14 MB e ~2% de um núcleo; a placa NVIDIA ocupava ~65 MB e não devolvia. Monta de novo se o Explorador reinicia
  (o relógio de conferência agora fica no ajudante, não na janela do papel).
- [feito] Alt+Tab: estilos Círculo (mouse vai para o meio, aponta para escolher) e Círculo central (a escolhida vai
  para o meio). Fundo do Alt+Tab: Escuro, Fosco, Desfocado, Transparente, Cor de destaque (AltTabFundo).
- [feito] Aurora no tom da cor de destaque (faixas e céu) e troca sozinha quando a cor do Windows muda.
- [feito] Tema "Aurora Boreal" para a barra e temas da Aurora para o Menu Iniciar (Temas\Iniciar: Vidro, Boreal,
  Faixa), por cima do visual TranslucentStartMenu da extensão. A pessoa achou o papel animado pouco útil: fica como
  opção, mas não é prioridade.
- [feito] v0.4 (ideias escolhidas pela pessoa: 1, 2, 3, 5, 6, 7; a 8 "pronto para lançar" fica para o fim):
  - Visuais prontos completos (cores, papel, barra, Iniciar, Alt+Tab) + "Salvar meu visual"/"Abrir visual" (.aurora).
  - Claro de dia, escuro de noite (no ajudante; só age quando o período muda) com imagem do dia/noite.
  - Área de Trabalho: sem setinha nos atalhos (Shell Icons 29, com administrador), menu completo do botão direito
    (CLSID 86ca1aa0 em HKCU), esconder ícones (HideIcons + WM_COMMAND 0x7402). Pergunta antes de reiniciar o Explorador.
  - Prévia desenhada antes de aplicar (aba Visual).
  - (Sons da Aurora existiram na v0.4 e foram tirados a pedido: a pessoa não vai usar.)
- [feito] Menu lateral + procurar opções; textos legíveis; setinha sem quadrado preto (máscara do ícone vazio).
- [feito] Iniciar: 6 temas da Aurora que repetem Rosé/Verde suave em outras cores (scripts/temas/variar-iniciar.py)
  e os lançadores "embaixo" na lista curta.
- [feito] Cursores: 6 cópias do "Purple Glowing" (Diamond, domínio público) em outras cores
  (scripts/cursores/recolorir.py), em src/Aurora/Cursores.
  - Busca rápida Alt+Espaço (no ajudante, linha própria STA): apps do shell:AppsFolder, configurações, pastas, contas.
  - Lista do Iniciar só com os visuais escolhidos (OnlySearch, RosePine, Everblush, lançador escuro/claro) + "Mostrar todos".
- [feito] Ícone próprio da Aurora (docs/icone.png; desenhado por scripts/icone/desenhar-icone.py).
- [corrigido] "Instalar com 1 clique" travava para sempre (o download esperava a tela da Aurora, parada esperando ele).
- [feito] v0.5: instalador do Windhawk copia também os arquivos de apoio; aviso "Ligar o Windhawk" quando o serviço está parado.
- [feito] v0.6: Instalar-Aurora.exe, aviso de versão nova com troca dos arquivos, "Copiar relatório", desinstalar devolvendo o Windows.
- [feito] v0.7: "Meus visuais" (%APPDATA%\Aurora\Meus visuais, uma pasta por visual, com cópia do papel de parede e miniatura;
  1 clique aplica só a aparência), lista da barra enxuta (21 em grupos, com miniatura; o resto em "Mostrar todos"), 7 barras
  inspiradas em jogos (scripts/temas/barras-jogos.py; conferidas na barra de verdade) e cursores próprios Aurora e Aurora Noite (scripts/cursores/desenhar-aurora.py, 32 a 96 pontos).
- [feito] v0.7.1: conserta os ícones pretos (a setinha invisível agora tem todos os tamanhos e opacidade 1 de 255; quem usou a versão
  antiga recebe a pergunta "Consertar agora?"), conserta o cursor que não mudava (a lista perdia a escolha) e põe desenho em todas as
  opções de "escolha uma" (Miniaturas.cs): Iniciar, tema, posição da barra, papel de parede, fundo do Alt+Tab e pastas.
- [feito] v0.8: depois de aplicar, a Aurora confere cada mudança (Core/Conferencia.cs), inclusive se a extensão do Windhawk está carregada
  na barra (explorer) e no Iniciar (StartMenuExperienceHost). Se algo não mudou, diz o quê e mostra "Tentar consertar" (MainWindow.Conserto.cs).
  As listas da barra e do Iniciar mostram tudo direto (saiu o "Mostrar todos"), com desenho e explicação curta em cada visual
  (VisuaisExtras.cs, Miniaturas.Extras.cs); os que escondem o botão Iniciar avisam isso.
- [feito] v0.8.1: o cursor que a pessoa já usava e não está na lista aparece no começo dela e não é mais trocado sem querer;
  quem usa um tamanho maior que 96 também não perde o tamanho ao aplicar.
- [feito] v0.8.2: a aurora animada (papel de parede) saiu do programa a pedido: pouca utilidade. O código está no histórico (até a v0.8.1).
  Quem usava: as escolhas dela são apagadas e o ajudante para de abrir com o Windows se só servia para ela.
- Meta: menos de 30 MB e perto de 0% de processador parado.
- Religar as animações oficiais de janelas (abrir, minimizar e maximizar) como opção.

## Pedidos avaliados e não recomendados
- **Janelas "gelatina" (wobbly):** exigiria colocar código dentro do programa que desenha todas as
  janelas (dwm.exe). Se falhar, a tela pode ficar preta. Não fazer.

## Depois
- Deixar o painel mais leve quando aberto (a pessoa acha que não está pesado)

## Não fazer
- Trocar arquivos do sistema (ícones do sistema inteiro) e usar ExplorerPatcher
- Nada que desligue o Windows Defender, o Windows Update ou a segurança
