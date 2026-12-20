namespace Aurora;

/// <summary>
/// Como desenhar a miniatura dos visuais dos grupos "Mais barras" e "Mais visuais". São dos autores das extensões do Windhawk:
/// o nome fica o original, e aqui vão uma explicação curta, o formato e as cores do nosso desenho (feito na hora, do zero).
/// Um visual novo que ainda não está nesta lista aparece "sem miniatura".
/// </summary>
public static class VisuaisExtras
{
    public sealed record Extra(string Detalhe, string Modelo, params string[] Cores);

    /// <summary>Barra. Cores: barra, botão, botão em uso e borda. Sem cores = as do tema claro ou escuro.</summary>
    public static readonly Dictionary<string, Extra> Barra = new()
    {
        [""] = new("", "inteira"),
        ["TranslucentTaskbar"] = new("Barra inteira, quase transparente", "inteira", "#30101030", "#00FFFFFF", "#38FFFFFF", "#00FFFFFF"),
        ["DockLike"] = new("Duas caixas escuras: ícones e relógio", "caixas", "#E01C2028", "#00FFFFFF", "#40FFFFFF", "#30FFFFFF"),
        ["Squircle"] = new("Botões em quadrados arredondados, à esquerda", "soltos-esquerda", "#00000000", "#C0302420", "#E0181210", "#00000000"),
        ["WinXP_variant_Zune"] = new("Windows XP cinza, com o Iniciar laranja", "esquerda-iniciar", "#FF4A4A4A", "#FFD76A27", "#FF6B6B6B", "#FF7A7A7A"),
        ["RosePine"] = new("Escura, com borda rosa no ícone em uso. Esconde o botão Iniciar: use a tecla Windows", "inteira", "#FF191724", "#FF302D47", "#FFEBBCBA", "#FF191724"),
        ["WinVista"] = new("Cinza com brilho, como no Windows Vista", "esquerda-brilho", "#E03A424C", "#00FFFFFF", "#60FFFFFF", "#80FFFFFF"),
        ["CleanSlate"] = new("Na sua cor de destaque, com nomes nos botões", "esquerda-nomes", "acento", "#50000000", "#A0000000", "#00000000"),
        ["Lucent"] = new("Escura, com a janela em uso na cor de destaque", "esquerda-nomes", "#D0101820", "#28FFFFFF", "acento-vivo", "#00000000"),
        ["Lucent_variant_Light"] = new("A mesma, em versão clara", "esquerda-nomes", "#E0F2F3F6", "#28000000", "acento-vivo", "#00000000"),
        ["SunValley"] = new("Reta, ícones à esquerda", "esquerda", "#F01B2230", "#00FFFFFF", "#38FFFFFF", "#30FFFFFF"),
        ["21996Taskbar"] = new("Como nas primeiras versões do Windows 11", "inteira", "#F01A2233", "#00FFFFFF", "#38FFFFFF", "#30FFFFFF"),
        ["BottomDensy"] = new("Ícones grandes e bem juntos. Esconde o botão Iniciar: use a tecla Windows", "juntos", "#FF000000", "#FF2A2A2E", "#FF44444A", "#00000000"),
        ["BottomDensy_variant_NoInd"] = new("Igual, sem o risquinho do app aberto. Também esconde o botão Iniciar", "juntos", "#FF000000", "#FF2A2A2E", "#FF2A2A2E", "#00000000"),
        ["TaskbarXII"] = new("Três caixas claras: clima, ícones e relógio", "tres-caixas", "#B0F4F1EC", "#00FFFFFF", "#50FFFFFF", "#60FFFFFF"),
        ["xdark"] = new("Cápsulas pretas, com o relógio amarelo", "soltos-relogio", "#00000000", "#FF08080A", "#FF2A2A30", "#FFE0B040"),
        ["Aeris"] = new("Vidro claro, ícones à esquerda", "esquerda", "#A0BFE6F2", "#00FFFFFF", "#80FFFFFF", "#50FFFFFF"),
        ["Plasma"] = new("Cinza-escura e reta", "esquerda", "#FF2A2E32", "#00FFFFFF", "#FF3DAEE9", "#00FFFFFF"),
        ["WindowGlass"] = new("Cápsula de vidro com tudo dentro", "flutua", "#78EAF2FF", "#00FFFFFF", "#80FFFFFF", "#A0FFFFFF"),
        ["WindowGlass_variant_Split"] = new("O mesmo vidro, com o relógio separado", "caixas", "#78EAF2FF", "#00FFFFFF", "#80FFFFFF", "#A0FFFFFF"),
        ["WindowGlass_variant_FullLength"] = new("O mesmo vidro, de ponta a ponta", "inteira", "#78EAF2FF", "#00FFFFFF", "#80FFFFFF", "#A0FFFFFF"),
        ["Surface"] = new("Cada ícone num quadrado branco", "caixas", "#48FFFFFF", "#F4FFFFFF", "#FFFFFFFF", "#50FFFFFF"),
        ["Oversimplified&Accentuated"] = new("Só os ícones, com detalhes na cor de destaque", "inteira", "#B0000000", "#00FFFFFF", "acento-vivo", "#00000000"),
        ["Luminosity_variant_Dock"] = new("Vidro escuro que flutua", "flutua", "#90301420", "#00FFFFFF", "#50FFFFFF", "#50FFFFFF"),
        ["Luminosity_variant_Classic"] = new("O mesmo vidro, de ponta a ponta", "inteira", "#90301420", "#00FFFFFF", "#50FFFFFF", "#50FFFFFF"),
        ["Luminosity_variant_Compact"] = new("O mesmo vidro, só do tamanho dos ícones", "caixas", "#90301420", "#00FFFFFF", "#50FFFFFF", "#50FFFFFF"),
        ["LayerMicaUI"] = new("Caixinhas separadas, de ponta a ponta", "tres-caixas", "#E0F2F2F4", "#00FFFFFF", "#30000000", "#40FFFFFF"),
        ["Fluid"] = new("Na sua cor de destaque, com cantos suaves", "inteira", "acento", "#00FFFFFF", "#50FFFFFF", "#30FFFFFF"),
        ["TintedGlass"] = new("Vidro escuro com nomes nos botões", "esquerda-nomes", "#B0101014", "#00FFFFFF", "#30FFFFFF", "#00000000"),
        ["TaskbarToStatusbar"] = new("Uma linha fina, só com relógio e avisos. Esconde o Iniciar e os ícones dos apps", "fina", "#F0101014", "#00FFFFFF", "#00FFFFFF", "#00000000"),
        ["UltraWideFriendly"] = new("Ícones e relógio juntinhos, para telas largas", "juntas", "#C8241A1E", "#00FFFFFF", "#40FFFFFF", "#30FFFFFF"),
        ["LiquidGlass"] = new("Vidro escuro de ponta a ponta", "inteira", "#90081428", "#00FFFFFF", "#48FFFFFF", "#60FFFFFF"),
        ["LiquidGlass_variant_Alternate"] = new("O mesmo vidro, com o relógio separado", "caixas", "#90081428", "#00FFFFFF", "#48FFFFFF", "#60FFFFFF"),
        ["Borderless"] = new("Escura, flutua com os ícones à esquerda", "flutua-esquerda", "#F0182234", "#00FFFFFF", "#38FFFFFF", "#18FFFFFF"),
        ["Command_Center"] = new("Cada botão na sua caixinha escura", "soltos", "#50081020", "#E0141A28", "#FF2C3650", "#00000000"),
        ["FluentGlass"] = new("Vidro claro que flutua de ponta a ponta", "flutua", "#48FFFFFF", "#00FFFFFF", "#60FFFFFF", "#50FFFFFF"),
        ["OS26_Liquid_Glass_variant_ClearMacDockCompact"] = new("Dock de vidro claro, mais baixa", "dock", "#60FFFFFF", "#30FFFFFF", "#80FFFFFF", "#A0FFFFFF"),
        ["OS26_Liquid_Glass_variant_DarkMacDockCompact"] = new("Dock de vidro com botões pretos, mais baixa", "dock", "#60FFFFFF", "#FF101014", "#FF2E2E36", "#90FFFFFF"),
        ["OS26_Liquid_Glass_variant_ClearTaskbar"] = new("Barra inteira, com botões de vidro claro", "inteira", "#28FFFFFF", "#50FFFFFF", "#90FFFFFF", "#50FFFFFF"),
        ["OS26_Liquid_Glass_variant_DarkTaskbar"] = new("Barra inteira, com botões pretos", "inteira", "#28FFFFFF", "#FF101014", "#FF2E2E36", "#50FFFFFF"),
        ["FrostyGlass"] = new("Dock de vidro fosco", "dock", "#70304068", "#00FFFFFF", "#50FFFFFF", "#60FFFFFF"),
        ["FrostedAcrylic"] = new("Vidro fosco claro, ícones à esquerda", "flutua-esquerda", "#70FFF6E0", "#00FFFFFF", "#60FFFFFF", "#50FFFFFF"),
        ["Pills"] = new("Uma cápsula para cada app, com o nome", "soltos-nomes", "#00000000", "#B0303840", "#E0101418", "#00000000"),
        ["Blob"] = new("Azul-escura, com nomes nos botões", "esquerda-nomes", "#FF101C2C", "#FF0A1420", "#FF24344A", "#00000000"),
        ["One_UI_8_5_variant_Taskbar"] = new("Ícones redondos de celular, barra inteira", "inteira-redonda", "#D0181A20", "#FFE9ECF4", "#FF5B8DEF", "#00000000"),
    };

    /// <summary>Iniciar. Cores: painel, pesquisa, detalhe e borda. Sem cores = as do tema claro ou escuro.</summary>
    public static readonly Dictionary<string, Extra> Iniciar = new()
    {
        ["TranslucentStartMenu"] = new("Vidro transparente", "fixados", "#78301858", "#50100828", "#C0FFFFFF", "#40FFFFFF"),
        ["NoRecommendedSection"] = new("Sem a parte de recomendações", "fixados"),
        ["SideBySide"] = new("Fixados de um lado, lista de apps do outro", "lista-direita"),
        ["SideBySide2"] = new("A lista de apps fica à esquerda", "lista-esquerda"),
        ["SideBySideMinimal"] = new("Lista e fixados, sem recomendações", "lista-esquerda-fixados"),
        ["Down Aero"] = new("Vidro claro que flutua, com moldura", "moldura", "#D8F2F4FF", "#60FFFFFF", "#A0303050", "#90FFFFFF"),
        ["Windows10"] = new("Blocos e lista, como no Windows 10", "blocos", "#F01F2430", "#FF3A4152", "#B0FFFFFF", "#00000000"),
        ["Windows10_variant_Minimal"] = new("Só a lista de apps do Windows 10", "lista", "#F01F2430", "#FF3A4152", "#B0FFFFFF", "#00000000"),
        ["Windows11_Metro10"] = new("Lista à esquerda, apps à direita", "lista-esquerda", "#F01D1826", "#FF2C2538", "#A0FFFFFF", "#30FFFFFF"),
        ["Windows11_Metro10Minimal"] = new("Só a lista, em vinho", "lista", "#F04A1030", "#50FFFFFF", "#B0FFFFFF", "#30FFFFFF"),
        ["Fluent2Inspired"] = new("Azul-noite, só com os fixados", "fixados", "#F0141C38", "#60304070", "#C0FFFFFF", "#28FFFFFF"),
        ["SunValley"] = new("Azul, com os apps em caixinhas", "categorias", "#F0142844", "#FF1E3A5C", "acento-vivo", "#30FFFFFF"),
        ["21996"] = new("Como nas primeiras versões do Windows 11", "tudo", "#F0142050", "#40FFFFFF", "#A0FFFFFF", "#28FFFFFF"),
        ["UniMenu"] = new("Colado na barra, como uma peça só", "colado", "#D0182820", "#50000000", "#A0FFFFFF", "#40FFFFFF"),
        ["LegacyFluent"] = new("Quadro com apps em blocos", "quadro", "#F01C1C20", "#FF303036", "#A0FFFFFF", "#50FFFFFF"),
        ["OnlySearch_variant_Minimal"] = new("Só a busca, ainda menor", "busca-pequena", "#F02B2B30", "#FF3D3D44", "#E0FFFFFF", "#40FFFFFF"),
        ["WindowGlass"] = new("Vidro escuro, com o celular ao lado", "celular", "#C0101830", "#50304878", "#A0FFFFFF", "#50FFFFFF"),
        ["Fluid"] = new("Azul, com os apps em caixinhas", "categorias", "#E0102A58", "#60285090", "#B0FFFFFF", "#40FFFFFF"),
        ["Oversimplified&Accentuated"] = new("Preto, com poucos detalhes", "fixados", "#E8060606", "#00000000", "#A0FFFFFF", "#20FFFFFF"),
        ["LiquidGlass2"] = new("Vidro bem transparente", "tudo", "#30FFFFFF", "#40FFFFFF", "#D0FFFFFF", "#80FFFFFF"),
        ["LiquidGlass"] = new("Vidro azul, com o celular ao lado", "celular", "#B0082060", "#603060C0", "#A0FFFFFF", "#60FFFFFF"),
        ["Windows10X"] = new("Claro, em tons de pêssego e azul", "tudo", "#F0F3E4DE", "#FFFFFFFF", "#80404050", "#60FFFFFF"),
        ["TintedGlass"] = new("Vidro escuro, só com os fixados", "fixados", "#B8180810", "#40FFFFFF", "#A0FFFFFF", "#20FFFFFF"),
        ["LayerMicaUI"] = new("Camadas, com o celular ao lado", "celular", "#F0202A30", "#FF2E3A42", "#A0FFFFFF", "#40FFFFFF"),
        ["Borderless"] = new("Largo e azul-escuro, sem bordas", "largo", "#F00E2038", "#00000000", "#A0FFFFFF", "#00000000"),
        ["Command Center"] = new("Caixas separadas para apps e celular", "separado", "#D8101420", "#FF222838", "#A0FFFFFF", "#30FFFFFF"),
        ["FullScreen"] = new("Ocupa a tela inteira", "tela"),
        ["FrostyGlass"] = new("Vidro azul, só com os ícones", "fixados", "#A0122448", "#40FFFFFF", "#A0FFFFFF", "#40FFFFFF"),
        ["FlyoutStartMenu"] = new("Largo, com o celular ao lado", "celular"),
        ["Raycast"] = new("Busca e uma lista, para quem usa o teclado", "comandos", "#F8141418", "#00000000", "#90FFFFFF", "#30FFFFFF"),
    };
}
