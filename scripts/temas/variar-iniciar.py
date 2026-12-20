"""Cria temas da Aurora para o Menu Iniciar que repetem o jeito de um visual da extensão (Rosé, Verde suave)
trocando só as cores. Lê as regras do visual original no código da extensão instalada e grava um .json por tema
em src/Aurora/Temas/Iniciar. Rodar: python -I scripts/temas/variar-iniciar.py <arquivo .wh.cpp da extensão>"""
import json, re, sys, pathlib

fonte = pathlib.Path(sys.argv[1]).read_text(encoding="utf-8")
destino = pathlib.Path(__file__).resolve().parents[2] / "src" / "Aurora" / "Temas" / "Iniciar"

def cpp(s):  # texto L"..." do C++ -> texto normal
    return re.sub(r'\\u([0-9A-Fa-f]{4})|\\(["\\])', lambda m: chr(int(m.group(1), 16)) if m.group(1) else m.group(2), s)

def regras(nome):
    ini = fonte.index(f"const Theme g_theme{nome} = {{{{")
    fim = fonte.index("}};", ini)
    bloco = fonte[ini:fim]
    out = []
    for m in re.finditer(r'ThemeTargetStyles\{L"((?:[^"\\]|\\.)*)", \{(.*?)\}\}', bloco, re.S):
        estilos = [cpp(s) for s in re.findall(r'L"((?:[^"\\]|\\.)*)"', m.group(2))]
        out.append((cpp(m.group(1)), estilos))
    return out

COR = re.compile(r"#([0-9A-Fa-f]{2})?([0-9A-Fa-f]{6})\b")

def variar(base, origem, paleta, extra=()):
    """Só as regras que têm cor, com as cores trocadas (o resto vem do visual base)."""
    troca = dict(zip(origem, paleta))
    novas = []
    for alvo, estilos in regras(base):
        com_cor = [s for s in estilos if COR.search(s)]
        if not com_cor: continue
        def t(m):
            rgb = m.group(2).lower()
            return "#" + (m.group(1) or "") + troca.get(rgb, rgb)
        novas.append({"alvo": alvo, "estilos": [COR.sub(t, s) for s in com_cor]})
    novas += [{"alvo": a, "estilos": list(e)} for a, e in extra]
    return novas

ROSE = ["191724", "1f1d2e", "ebbcba", "eb6f92", "e0def4", "524f67", "c4a7e7"]   # fundo, caixa, borda, ícones, texto, dica, destaque
VERDE = ["141b1e", "232a2d", "8ccf7e", "b3b9b8", "6cbfbf", "e5c76b", "67b0e8"]  # fundo, caixa, destaque, texto, subtítulo, pastas, nome
PESQUISAR = [("Windows.UI.Xaml.Controls.TextBlock#PlaceholderText", ["Text=Pesquisar"])]

temas = {
    "Aurora_Oceano": ("Oceano", "Como o Rosé (redondo, ícones grandes), em azul profundo com borda azul-clara.", "RosePine",
                      variar("RosePine", ROSE, ["0e1624", "16213a", "8cc8ff", "4fa3ff", "dde8f6", "4b5d7a", "7fd4ff"], PESQUISAR)),
    "Aurora_Floresta": ("Floresta", "Como o Rosé, em verde-musgo com borda verde suave.", "RosePine",
                        variar("RosePine", ROSE, ["0f1a15", "17261f", "9ad7ae", "4fc485", "dcefe3", "4a6a58", "a7e8bd"], PESQUISAR)),
    "Aurora_Ambar": ("Âmbar", "Como o Rosé, em marrom escuro com borda dourada.", "RosePine",
                     variar("RosePine", ROSE, ["1b140d", "271d13", "f2c88a", "f0954a", "f3e7d7", "6f5a43", "f8c77a"], PESQUISAR)),
    "Aurora_NoiteAzul": ("Noite azul", "Como o Verde suave (tudo à mostra), em azul-noite com detalhes azuis e lilás.", "Everblush",
                         variar("Everblush", VERDE, ["15161e", "1f2233", "7aa2f7", "c0caf5", "7dcfff", "bb9af7", "7aa2f7"])),
    "Aurora_Cereja": ("Cereja", "Como o Verde suave, em vinho escuro com detalhes rosa e pêssego.", "Everblush",
                      variar("Everblush", VERDE, ["1a1113", "27191c", "f38ba8", "dccbcf", "f5a97f", "fab387", "f5c2e7"])),
    "Aurora_Noturno": ("Aurora escura", "Como o Verde suave, nas cores da Aurora: verde-água, azul e lilás.", "Everblush",
                       variar("Everblush", VERDE, ["0e1016", "1a1d27", "34d3b0", "c9d1d9", "8ab4ff", "c86be0", "34d3b0"])),
}
# Miniatura na lista do painel: fundo, caixa de pesquisa, detalhe e borda.
cores = {
    "Aurora_Oceano": ["#FF0E1624", "#FF1F2E50", "#FF4FA3FF", "#FF8CC8FF"],
    "Aurora_Floresta": ["#FF0F1A15", "#FF22382D", "#FF4FC485", "#FF9AD7AE"],
    "Aurora_Ambar": ["#FF1B140D", "#FF33261A", "#FFF0954A", "#FFF2C88A"],
    "Aurora_NoiteAzul": ["#FF15161E", "#FF2A2E45", "#FF7AA2F7", "#507AA2F7"],
    "Aurora_Cereja": ["#FF1A1113", "#FF38242A", "#FFF38BA8", "#50F38BA8"],
    "Aurora_Noturno": ["#FF0E1016", "#FF252937", "#FF34D3B0", "#5034D3B0"],
}
for chave, (nome, desc, base, estilos) in temas.items():
    (destino / f"{chave}.json").write_text(json.dumps(
        {"nome": nome, "descricao": desc, "base": base, "cores": cores[chave], "estilos": estilos}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(chave, len(estilos), "regras")
