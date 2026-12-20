"""Gera os temas de barra inspirados em jogos (src/Aurora/Temas/Barra/Aurora_Jogo*.json).
Tudo é desenhado só com cores, bordas e degradês: nenhuma imagem de jogo é usada.
Rodar: python -I scripts/temas/barras-jogos.py <pasta Temas/Barra> [modelo.xaml para conferir o desenho]"""
import json, pathlib, sys
from xml.sax.saxutils import escape

def liso(c): return f'<SolidColorBrush Color="{c}" />'
def degrade(pontos, p1="0.5,0", p2="0.5,1", extra=""):
    """pontos = [(posição, cor), ...]"""
    g = "".join(f'<GradientStop Color="{c}" Offset="{o:g}" />' for o, c in pontos)
    return f'<LinearGradientBrush StartPoint="{p1}" EndPoint="{p2}"{extra}>{g}</LinearGradientBrush>'
def chanfro(claro, escuro):
    """Relevo de botão de jogo: luz em cima, sombra embaixo."""
    return degrade([(0, claro), (.12, claro), (.88, escuro), (1, escuro)])
def pixels(cores, lado):
    """Quadradinhos de cor repetidos na horizontal, com 'lado' pontos cada."""
    n = len(cores); pts = []
    for i, c in enumerate(cores): pts += [(i / n, c), ((i + 1) / n, c)]
    return degrade(pts, "0,0", f"{n * lado},0", ' MappingMode="Absolute" SpreadMethod="Repeat"')

# Pedra da hotbar: luz em cima, sombra embaixo, sem brilho no meio. O espaço é escuro e transparente, com sombra no alto.
PEDRA = degrade([(0, "#FFA3A3A3"), (.1, "#FF8B8B8B"), (.9, "#FF6E6E6E"), (1, "#FF565656")])
SLOT = degrade([(0, "#B8101010"), (.09, "#B8101010"), (.09, "#80181818"), (1, "#80181818")])
SLOT_CLARO = degrade([(0, "#90303030"), (.09, "#90303030"), (.09, "#70585858"), (1, "#70585858")])

# fundo/borda = a barra; b, bb = botão e borda dele; s = mouse em cima; a = programa em uso; pt = pontinho de programa aberto
JOGOS = {
 # Como a hotbar do jogo hoje: contorno preto, moldura cinza de pedra, espaços colados e transparentes, moldura branca no escolhido.
 "Blocos": dict(nome="Blocos", jogo="Minecraft", desc="A hotbar do jogo: espaços colados de pedra, transparentes, e moldura branca no programa em uso.",
    fundo=liso("#00000000"), borda=liso("#FF000000"), grossura="2", raio="0", slot_margem="-2,-2,-2,-2", barra_margem=-2,
    b=SLOT, bb=PEDRA, s=SLOT_CLARO, sb=PEDRA, a=SLOT_CLARO, ab=degrade([(0, "#FFFFFFFF"), (.5, "#FFE2E2E2"), (1, "#FFA8A8A8")]),
    bg=3, braio="0", a_margem="-2,-4,-2,-4", a_bg=5, pt="#FF3CE03C", pta="#FF3CE03C", ptw=14, ptwl=20, pth=2, ptr=0, icone=20, caixinhas=True,
    texto="#FFFFFF", fonte="Bahnschrift", mini=["#70101010", "#B0707070", "#FFF2F2F2", "#FF000000"]),
 "Aventura": dict(nome="Aventura", jogo="Terraria", desc="Espaços azuis de inventário, um por programa, e dourado no que está em uso.",
    fundo=liso("#8C1B2350"), borda=liso("#FF0E1436"), grossura="2", raio="10", slot_margem="2,1,2,1",
    b=degrade([(0, "#E65A6CC4"), (1, "#E63A4794")]), bb=liso("#FF141B47"), s=degrade([(0, "#F27D90E8"), (1, "#F25263BD")]), sb=liso("#FFB9C6FF"), a=degrade([(0, "#FFFFE680"), (1, "#FFDDA22B")]), ab=liso("#FF6E4508"),
    bg=2, braio="8", pt="#9FB0FF", pta="#6E4508", ptw=6, pth=3, ptr=1.5, texto="#FFFFFF", fonte="Segoe UI Semibold", mini=["#1B2350", "#4A5AB0", "#F0C04A", "#0E1436"]),
 "Fazenda": dict(nome="Fazenda", jogo="Stardew Valley", desc="Caixa de madeira clara com moldura marrom e contorno vermelho no programa em uso.",
    fundo=liso("#FFF2B56B"), borda=degrade([(0, "#B5561A"), (.5, "#DC7B28"), (1, "#7A3208")]), grossura="4", raio="5", slot_margem="2,2,2,2",
    b=liso("#FFFFD596"), bb=chanfro("#C97B33", "#E8A355"), s=liso("#FFFFE7BD"), sb=liso("#FFB5561A"), a=liso("#FFFFE7BD"), ab=liso("#FFD9301F"),
    bg=2, braio="2", pt="#B5561A", pta="#D9301F", ptw=8, pth=3, ptr=0, texto="#4A1A08", fonte="Segoe UI Semibold", mini=["#F2B56B", "#FFD596", "#D9301F", "#8F3F0D"]),
 "Neon": dict(nome="Neon", jogo="Cyberpunk 2077", desc="Amarelo elétrico com botões pretos, azul neon no programa em uso e vermelho ao passar o mouse.",
    fundo=degrade([(0, "#FFFCEE0A"), (.9, "#FFFCEE0A"), (.9, "#FF101014"), (1, "#FF101014")]), borda=liso("#FF101014"), grossura="0", raio="0,14,0,0", slot_margem="2,0,2,3",
    b=liso("#FF15151B"), bb=liso("#FF2E2E38"), s=liso("#FF3A0713"), sb=liso("#FFFF003C"), a=liso("#FF062B33"), ab=liso("#FF00F0FF"),
    bg=2, braio="0,7,0,7", pt="#FF003C", pta="#00F0FF", ptw=10, pth=3, ptr=0, texto="#101014", fonte="Bahnschrift", mini=["#FCEE0A", "#15151B", "#00F0FF", "#101014"]),
 "Labirinto": dict(nome="Labirinto", jogo="Pac-Man", desc="Parede azul de labirinto em linha dupla; cada programa aberto é uma bolinha.",
    fundo=liso("#FF000008"), borda=liso("#FF2A3CFF"), grossura="2", raio="11", slot_margem="2,2,2,2", linha="#FF2A3CFF",
    b=liso("#00000000"), bb=liso("#00000000"), s=liso("#402A3CFF"), sb=liso("#FF2A3CFF"), a=liso("#33FFE600"), ab=liso("#00000000"),
    bg=1, braio="8", pt="#FFFFB8AE", pta="#FFFFE600", ptw=4, pth=4, ptr=2, ptwa=6, texto="#FFFFFF", fonte="Bahnschrift", mini=["#000008", "#14143C", "#FFE600", "#2A3CFF"]),
 "Batalha": dict(nome="Batalha", jogo="Fortnite", desc="Cartas azuis com brilho; roxo ao passar o mouse e dourado lendário no programa em uso.",
    fundo=liso("#99081A3A"), borda=liso("#00000000"), grossura="0", raio="8", slot_margem="2,0,2,0",
    b=degrade([(0, "#FF1B56B0"), (1, "#FF3FB4F5")]), bb=liso("#FF7FD3FF"), s=degrade([(0, "#FF5B22A6"), (1, "#FFB65CF2")]), sb=liso("#FFDDA8FF"), a=degrade([(0, "#FFB4501A"), (1, "#FFFBB53C")]), ab=liso("#FFFFE08A"),
    bg=1.5, braio="4", pt="#FFFFFF", pta="#FFFFFF", ptw=6, pth=3, ptr=1, texto="#FFFFFF", fonte="Segoe UI Black", mini=["#12294F", "#2F8AD8", "#F29A30", "#7FD3FF"]),
 "Santuario": dict(nome="Santuário", jogo="Zelda", desc="Pedra escura com fio dourado e luz azul antiga no programa em uso.",
    fundo='<WindhawkBlur BlurAmount="20" TintColor="#D00E151B" FallbackColor="#FF0E151B" />', borda=degrade([(0, "#00D8C38A"), (.2, "#FFD8C38A"), (.8, "#FFD8C38A"), (1, "#00D8C38A")], "0,0.5", "1,0.5"), grossura="0,1.5,0,1.5", raio="6", slot_margem="2,1,2,1",
    b=liso("#26D8C38A"), bb=liso("#33D8C38A"), s=liso("#40FF9A3C"), sb=liso("#FFFF9A3C"), a=degrade([(0, "#1A3FE0FF"), (1, "#803FE0FF")]), ab=liso("#FF5CE6FF"),
    bg=1, braio="4", pt="#FFFF9A3C", pta="#FFB5F6FF", ptw=12, pth=2, ptr=1, texto="#F3EAD0", fonte="Segoe UI Semibold", mini=["#0E151B", "#2C3234", "#5CE6FF", "#D8C38A"]),
}

BARRA = "Taskbar.TaskbarFrame > Grid#RootGrid > Taskbar.TaskbarBackground > Grid"
BANDEJA = "StackPanel#SystemTrayFrameGrid, Grid#SystemTrayFrameGrid"
BOTOES = ", ".join(f"{p}@CommonStates > {m}Border#BackgroundElement" for p in ("Taskbar.TaskListButtonPanel", "SearchUx.SearchUI.SearchButtonRootGrid#SearchBoxButtonRootPanel") for m in ("Grid > ", ""))
APPS = "Grid#IconPanel@CommonStates > Border#BackgroundElement, Taskbar.TaskListLabeledButtonPanel@CommonStates > Border#BackgroundElement"
PONTO = "Grid#IconPanel@RunningIndicatorStates > Rectangle#RunningIndicator, Taskbar.TaskListLabeledButtonPanel@RunningIndicatorStates > Rectangle#RunningIndicator"

ICONES = ", ".join(["Grid#IconPanel > Image#Icon", "Taskbar.TaskListLabeledButtonPanel#IconPanel > Image#Icon"]
    + [f"{p} > {m}Microsoft.UI.Xaml.Controls.AnimatedVisualPlayer#Icon" for p in ("Taskbar.TaskListButtonPanel", "SearchUx.SearchUI.SearchButtonRootGrid#SearchBoxButtonRootPanel") for m in ("Grid > ", "")])

def tema(j):
    def botao(estados_ativos):
        r = [f"CornerRadius={j['braio']}", f"Margin={j['slot_margem']}", f"BorderThickness={j['bg']}", f"Background:={j['b']}", f"BorderBrush:={j['bb']}"]
        for e in ("InactivePointerOver", "InactivePressed", "MultiWindowPointerOver", "MultiWindowPressed"):
            r += [f"Background@{e}:={j['s']}", f"BorderBrush@{e}:={j['sb']}"]
        for e in estados_ativos:
            r += [f"Background@{e}:={j['a']}", f"BorderBrush@{e}:={j['ab']}"]
            if "a_bg" in j: r += [f"BorderThickness@{e}={j['a_bg']}", f"Margin@{e}={j['a_margem']}"]
        return r
    ativos = ("ActiveNormal", "ActivePointerOver", "ActivePressed")
    est = [
        dict(alvo=BARRA, estilos=[f"BorderBrush:={j['borda']}", f"BorderThickness={j['grossura']}", f"CornerRadius={j['raio']}"]),
        # A bandeja do relógio ganha a mesma caixa da barra.
        dict(alvo=BANDEJA, estilos=[f"BorderBrush:={j['borda']}", f"BorderThickness={j['grossura']}", f"CornerRadius={j['raio']}", "Margin=0,2,4,2", "Padding=8,0,8,0"]),
        dict(alvo=BOTOES, estilos=botao(ativos)),
        dict(alvo=APPS, estilos=botao(ativos)),
        dict(alvo=PONTO, estilos=[f"Fill={j['pt']}", f"Width={j['ptw']}", f"Height={j['pth']}", f"RadiusX={j['ptr']}", f"RadiusY={j['ptr']}",
            f"Fill@ActiveRunningIndicator={j['pta']}", f"Width@ActiveRunningIndicator={j.get('ptwa', j.get('ptwl', j['ptw'] * 2))}"]
            + ([f"Height@ActiveRunningIndicator={j['ptwa']}", f"RadiusX@ActiveRunningIndicator={j['ptwa'] / 2}", f"RadiusY@ActiveRunningIndicator={j['ptwa'] / 2}"] if "ptwa" in j else [])),
        dict(alvo="TextBlock#TimeInnerTextBlock, TextBlock#DateInnerTextBlock", estilos=[f"Foreground={j['texto']}", f"FontFamily={j['fonte']}"]),
        dict(alvo="SystemTray.TextIconContent > Grid > SystemTray.AdaptiveTextBlock#Base > TextBlock, SystemTray.LanguageTextIconContent > Grid > SystemTray.AdaptiveTextBlock > TextBlock, SystemTray.BatteryIconContent > Grid#ContainerGrid > StackPanel > Grid > TextBlock, SystemTray.BatteryIconContent > Grid#ContainerGrid > StackPanel > TextBlock", estilos=[f"Foreground={j['texto']}"]),
        dict(alvo="TextBlock#LabelControl, TextBlock#SearchBoxTextBlock", estilos=["Foreground=" + ("#4A1A08" if j["nome"] == "Fazenda" else "#FFFFFF")]),
    ]
    i = j.get("icone", 18)  # o normal do Windows é 24: menor, o ícone fica dentro do quadrado
    est.append(dict(alvo=ICONES, estilos=[f"Width={i}", f"Height={i}"]))
    if "barra_margem" in j:     # igual ao DockLike (que usa -6), para a moldura encostar no primeiro e no último espaço
        m = j["barra_margem"]
        est[0]["estilos"].append(f"Margin={{{{$TrayInFrame?$DockOffset+{6 + m}:{m}}}}},{{{{$TrayInFrame?$DockTopGap:0}}}},{{{{$TrayInFrame?max(TrayInFrameWidth-6-$DockOffset,0)+{6 + m}:{m}}}}},{{{{$TrayInFrame?$DockBottomGap:0}}}}")
    if "caixinhas" in j:        # relógio, rede e setinha também viram espaços de pedra
        est[1]["estilos"][-1] = "Padding=0"
        est.append(dict(alvo="Border#BackgroundBorder", estilos=[f"Background:={j['b']}", f"BorderBrush:={j['bb']}", f"BorderThickness={j['bg']}", "CornerRadius=0", "Margin=0"]))
    if "linha" in j:
        est.append(dict(alvo=BARRA + " > Rectangle#BackgroundFill", estilos=["Visibility=Visible", "Fill=Transparent", f"Stroke={j['linha']}", "StrokeThickness=1.5", "Margin=3", "RadiusX=7", "RadiusY=7"]))
    return dict(nome=f'{j["nome"]} ({j["jogo"]})', descricao=j["desc"], jogo=j["jogo"], cores=j["mini"], base="DockLike",
                # Desligado: às vezes a extensão mede a área antes da hora e corta as pontas da barra.
                clicarAtraves=False,
                constantes=[f"DockBackground={j['fundo']}", "DockTopGap=2", "DockBottomGap=2"], estilos=est)

def modelo():
    """Um desenho aproximado (WPF) com as mesmas cores e bordas, para conferir sem mexer na barra."""
    import re
    def wpf(b): return re.sub(r'<WindhawkBlur.*?TintColor="(.*?)".*?/>', r'<SolidColorBrush Color="\1" />', b)
    def caixa(fundo, borda, g, r, dentro, extra=""):
        r4 = r if "," in str(r) else str(r)
        return f'<Border BorderThickness="{g}" CornerRadius="{r4}" SnapsToDevicePixels="True" {extra}><Border.Background>{wpf(fundo)}</Border.Background><Border.BorderBrush>{wpf(borda)}</Border.BorderBrush>{dentro}</Border>'
    def margem(m):  # o botão de verdade já tem uns 2 pontos de folga de cada lado
        e, c, d, b = map(float, m.split(","))
        return f'Margin="{e + 2},{c},{d + 2},{b}"'
    icones = ["#0A84FF", "#F2F2F7", "#FFD60A", "#34C759", "#FF375F", "#BF5AF2", "#64D2FF"]
    linhas = ""
    for j in JOGOS.values():
        slots = ""
        for i, c in enumerate(icones):
            est = "a" if i == 3 else "s" if i == 5 else "b"
            pt = ""
            if i in (2, 3, 4):
                ativo = i == 3; w = j.get("ptwa", j.get("ptwl", j["ptw"] * 2)) if ativo else j["ptw"]; h = j.get("ptwa", j["pth"]) if ativo else j["pth"]
                pt = f'<Rectangle Width="{w}" Height="{h}" RadiusX="{h/2 if j["ptr"] else 0}" RadiusY="{h/2 if j["ptr"] else 0}" Fill="{j["pta"] if ativo else j["pt"]}" VerticalAlignment="Bottom" Margin="0,0,0,{float(j["slot_margem"].split(",")[3]) + 1}" />'
            slots += (f'<Grid Width="44" Height="36">{caixa(j[est], j[est + "b"], j.get("a_bg", j["bg"]) if est == "a" else j["bg"], j["braio"], "", margem(j.get("a_margem", j["slot_margem"]) if est == "a" else j["slot_margem"]))}'
                      f'<Rectangle Width="{j.get("icone", 18)}" Height="{j.get("icone", 18)}" RadiusX="4" RadiusY="4" Fill="{c}" />{pt}</Grid>')
        fundo2 = f'<Rectangle Margin="3" RadiusX="7" RadiusY="7" Stroke="{j["linha"]}" StrokeThickness="1.5" />' if "linha" in j else ""
        hora = f'<TextBlock Foreground="{j["texto"]}" FontFamily="{j["fonte"]}" FontSize="12" TextAlignment="Right" VerticalAlignment="Center" Margin="14,0">12:00<LineBreak/>20/12/2026</TextBlock>'
        if "caixinhas" in j: hora = caixa(j["b"], j["bb"], j["bg"], 0, hora)
        linhas += (f'<TextBlock Foreground="White" FontSize="14" FontFamily="Segoe UI Semibold" Margin="0,10,0,4">{escape(j["nome"])}  ·  inspirada em {escape(j["jogo"])}</TextBlock>'
                   f'<StackPanel Orientation="Horizontal"><Grid Height="44">{caixa(j["fundo"], j["borda"], j["grossura"], j["raio"], "")}{fundo2}<StackPanel Orientation="Horizontal" Margin="{-j.get("barra_margem", -6)},0">{slots}</StackPanel></Grid>'
                   f'<Grid Height="44" Margin="90,0,0,0">{caixa(j["fundo"], j["borda"], j["grossura"], j["raio"], hora)}</Grid></StackPanel>')
    return ('<StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="640"><StackPanel.Background><LinearGradientBrush StartPoint="0,0" EndPoint="1,1">'
            '<GradientStop Color="#1D3B53" Offset="0"/><GradientStop Color="#5B4A7A" Offset="0.6"/><GradientStop Color="#A0617C" Offset="1"/></LinearGradientBrush></StackPanel.Background>'
            f'<StackPanel Margin="20,10,20,20">{linhas}</StackPanel></StackPanel>')

if __name__ == "__main__":
    pasta = pathlib.Path(sys.argv[1])
    for k, j in JOGOS.items():
        (pasta / f"Aurora_Jogo{k}.json").write_text(json.dumps(tema(j), ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if len(sys.argv) > 2: pathlib.Path(sys.argv[2]).write_text(modelo(), encoding="utf-8")
