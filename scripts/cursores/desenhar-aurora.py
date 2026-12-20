"""Desenha do zero o cursor próprio da Aurora: as 17 formas que o Windows usa, com as cores da aurora
(verde-água, violeta e rosa) passeando devagar, contorno azul-noite e vários tamanhos no mesmo arquivo
(32, 48, 64 e 96 pontos), para continuar nítido quando o cursor aumenta.
Rodar: python -I scripts/cursores/desenhar-aurora.py <pasta de saída> [imagem de prévia.png]"""
import math, pathlib, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SAIDA = pathlib.Path(sys.argv[1])
TAMANHOS = [32, 48, 64, 96]
SUPER = 8                       # desenha 8x maior e reduz: bordas lisas
QUADROS, RITMO = 16, 8          # quadros da animação e tempo de cada um (em 1/60 de segundo)

CORES = {  # nome: (cores do corpo em ciclo, contorno, brilho em volta)
    "Aurora": ([(70, 232, 196), (124, 120, 255), (245, 120, 214), (124, 120, 255)], (14, 14, 38), 0.34),
    "Aurora Noite": (None, None, 0.60),     # corpo azul-noite com a aurora no contorno
}
AURORA = CORES["Aurora"][0]
NOITE = (16, 17, 42)

# ---------------------------------------------------------------- formas (numa grade de 32 x 32)
# Cada forma é uma lista de partes: ("poli", pontos, arredondado) | ("linha", pontos, grossura) | ("bola", x, y, raio) | ("anel", x, y, raio, grossura)

SETA = [(3.2, 2.6), (3.2, 23.2), (8.6, 18.6), (12.2, 26.4), (15.8, 24.8), (12.4, 17.2), (19.2, 16.8)]
def seta(k=1.0, dx=0, dy=0): return ("poli", [(x * k + dx, y * k + dy) for x, y in SETA], 1.0)
def ponta(x, y, ang, r=4.4):
    """triângulo com a ponta em (x, y), virado para ang (graus)"""
    a = math.radians(ang); p = [(x, y)]
    for s in (-1, 1): p.append((x - r * math.cos(a) + s * r * .92 * math.sin(a), y - r * math.sin(a) - s * r * .92 * math.cos(a)))
    return ("poli", p, .9)
def duas_pontas(ang):
    a = math.radians(ang); c, s = math.cos(a), math.sin(a); r = 11.6
    return [("linha", [(16 - c * 7, 16 - s * 7), (16 + c * 7, 16 + s * 7)], 2.6), ponta(16 + c * r, 16 + s * r, ang), ponta(16 - c * r, 16 - s * r, ang + 180)]

MAO = [("linha", [(12.2, 5.2), (12.2, 17)], 4.4), ("linha", [(16.5, 13.2), (16.5, 18)], 4.3), ("linha", [(20.7, 14.2), (20.7, 19)], 4.1),
       ("linha", [(24.5, 15.8), (24.5, 20)], 3.7), ("linha", [(6.0, 16.6), (10.8, 22.6)], 4.0),
       ("poli", [(11.2, 16), (25.1, 18), (25.1, 22), (22.6, 27.6), (13.2, 27.6), (9.6, 22.4)], 1.2)]
VINCOS = [[(14.45, 15.6), (14.45, 18.4)], [(18.65, 16.4), (18.65, 19)], [(22.7, 17.4), (22.7, 19.8)]]

# gancho do "?": um arco liso que desce até a haste
INTERROGACAO = [(24.2 + 3.2 * math.cos(math.radians(g)), 8.4 + 3.2 * math.sin(math.radians(g))) for g in range(-172, 41, 8)] + [(25.4, 11.5), (24.6, 12.5), (24.3, 13.6), (24.3, 14.5)]

FORMAS = {  # papel: (partes, ponto do clique, animado, extras)
    "Arrow":       ([seta()], (3, 2), True, {}),
    "Help":        ([seta(.86), ("linha", INTERROGACAO, 2.7), ("bola", 24.3, 18.6, 1.75)], (3, 2), True, {}),
    "AppStarting": ([seta(.86)], (3, 2), True, {"giro": (23.6, 22.6, 5.0, 2.6)}),
    "Wait":        ([], (16, 16), True, {"giro": (16, 16, 10.2, 4.0)}),
    "Crosshair":   ([("linha", [(16, 3.6), (16, 11.6)], 2.1), ("linha", [(16, 20.4), (16, 28.4)], 2.1), ("linha", [(3.6, 16), (11.6, 16)], 2.1), ("linha", [(20.4, 16), (28.4, 16)], 2.1), ("bola", 16, 16, 1.3)], (16, 16), False, {}),
    "IBeam":       ([("linha", [(16, 6.4), (16, 25.6)], 2.2), ("linha", [(12.2, 4.6), (14.3, 4.8), (16, 6.6), (17.7, 4.8), (19.8, 4.6)], 2.0), ("linha", [(12.2, 27.4), (14.3, 27.2), (16, 25.4), (17.7, 27.2), (19.8, 27.4)], 2.0)], (16, 16), False, {}),
    "NWPen":       ([("poli", [(3.4, 28.6), (5.6, 20.6), (19.8, 6.4), (25.6, 12.2), (11.4, 26.4)], .9), ("linha", [(23.4, 4.9), (27.1, 8.6)], 4.2)], (3, 29), False, {"vinco": [[(17.6, 8.8), (23.2, 14.4)], [(6.6, 21.2), (10.8, 25.4)]]}),
    "No":          ([("anel", 16, 16, 10.0, 3.6), ("linha", [(9.2, 9.2), (22.8, 22.8)], 3.4)], (16, 16), False, {"rosa": True}),
    "SizeNS":      (duas_pontas(90), (16, 16), False, {}),
    "SizeWE":      (duas_pontas(0), (16, 16), False, {}),
    "SizeNWSE":    (duas_pontas(45), (16, 16), False, {}),
    "SizeNESW":    (duas_pontas(-45), (16, 16), False, {}),
    "SizeAll":     ([("linha", [(16, 8), (16, 24)], 2.4), ("linha", [(8, 16), (24, 16)], 2.4)] + [ponta(16 + 12.6 * c, 16 + 12.6 * s, a, 3.9) for a, c, s in ((0, 1, 0), (90, 0, 1), (180, -1, 0), (270, 0, -1))], (16, 16), False, {}),
    "UpArrow":     ([("linha", [(16, 9), (16, 27)], 3.2), ponta(16, 3.2, -90, 8.0)], (16, 3), False, {}),
    "Hand":        (MAO, (12, 3), True, {"vinco": VINCOS}),
    "Pin":         ([("bola", 16, 12, 8.2), ("poli", [(9.3, 16.2), (22.7, 16.2), (16, 28.2)], .8)], (16, 28), False, {"furo": (16, 12, 3.2)}),
    "Person":      ([("bola", 16, 9.2, 5.4), ("poli", [(6.6, 26.6), (6.9, 22.6), (9.4, 19.4), (13, 18.2), (19, 18.2), (22.6, 19.4), (25.1, 22.6), (25.4, 26.6)], 1.4)], (16, 16), False, {}),
}
ARQUIVOS = {"Arrow": "Normal", "Help": "Ajuda", "AppStarting": "Trabalhando", "Wait": "Ocupado", "Crosshair": "Precisao", "IBeam": "Texto",
            "NWPen": "Caneta", "No": "Proibido", "SizeNS": "Vertical", "SizeWE": "Horizontal", "SizeNWSE": "Diagonal1", "SizeNESW": "Diagonal2",
            "SizeAll": "Mover", "UpArrow": "Alternativo", "Hand": "Link", "Pin": "Local", "Person": "Pessoa"}

# ---------------------------------------------------------------- desenho

def mascara(partes, n, cresce=0.0):
    """Máscara (0 a 255) das partes numa imagem n x n; cresce = quanto engorda a forma, em unidades da grade."""
    e = n / 32; im = Image.new("L", (n, n), 0); d = ImageDraw.Draw(im)
    def bola(x, y, r): d.ellipse([(x - r) * e, (y - r) * e, (x + r) * e, (y + r) * e], fill=255)
    def linha(ps, g):
        d.line([(x * e, y * e) for x, y in ps], fill=255, width=max(1, round(g * e)))
        for x, y in ps: bola(x, y, g / 2)
    for p in partes:
        if p[0] == "bola": bola(p[1], p[2], p[3] + cresce)
        elif p[0] == "linha": linha(p[1], p[2] + 2 * cresce)
        elif p[0] == "anel":
            _, x, y, r, g = p; fora, dentro = r + g / 2 + cresce, r - g / 2 - cresce
            d.ellipse([(x - fora) * e, (y - fora) * e, (x + fora) * e, (y + fora) * e], outline=255, width=round((fora - dentro) * e))
        else:
            d.polygon([(x * e, y * e) for x, y in p[1]], fill=255)
            g = 2 * (p[2] * .55 + cresce)
            if g > 0: linha(p[1] + [p[1][0]], g)
    return im

def ciclo(t):
    """Cor da aurora em t (0 a 1, dá a volta sem emenda)."""
    t = (t % 1.0) * len(AURORA); i = np.floor(t).astype(int) % len(AURORA); f = (t - np.floor(t))[..., None]
    f = f * f * (3 - 2 * f); c = np.array(AURORA, float)
    return c[i] * (1 - f) + c[(i + 1) % len(AURORA)] * f

def quadro(papel, n, fase, noite):
    partes, _, _, ex = FORMAS[papel]
    N = n * SUPER; y, x = np.mgrid[0:N, 0:N] / N
    cor = ciclo(x * .50 + y * .66 - .06 - fase)
    if ex.get("rosa"): cor = np.broadcast_to(np.array([255, 92, 138.]), cor.shape)
    contorno = 1.25 if n <= 32 else 1.05
    aro = None
    if "giro" in ex:
        cx, cy, r, g = ex["giro"]; ang = (np.arctan2(y * 32 - cy, x * 32 - cx) / (2 * math.pi) - fase) % 1.0
        aro = [("anel", cx, cy, r, g)]
        forca = np.clip(ang * 1.35 - .12, 0, 1) ** .8           # rabo do cometa
        cor_aro = ciclo(.02 + ang * .52)
    todas = partes + (aro or [])
    corpo = np.asarray(mascara(todas, N), float) / 255
    fora = np.asarray(mascara(todas, N, contorno), float) / 255
    for v in ex.get("vinco", []):
        corpo = corpo * (1 - np.asarray(mascara([("linha", v, .9)], N), float) / 255)
    if "furo" in ex: corpo = corpo * (1 - np.asarray(mascara([("bola", *ex["furo"])], N), float) / 255)
    if aro is not None:
        m = (np.asarray(mascara(aro, N, .3), float) / 255)[..., None]
        noite_rgb = np.array(NOITE, float)
        cor = cor * (1 - m) + (cor_aro * forca[..., None] + noite_rgb * (1 - forca[..., None])) * m
    luz = cor + (255 - cor) * (np.clip(1 - (x * .5 + y * .9) * 1.5, 0, 1) * .38)[..., None]   # luz de cima
    if noite and not ex.get("rosa"):
        dentro = np.asarray(mascara(todas, N, -.05), float) / 255
        miolo = np.asarray(Image.fromarray((corpo * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(2 * max(1, round(.62 * N / 32)) + 1)), float) / 255
        if aro is not None: miolo = miolo * (1 - m[..., 0])
        rgb = luz * (1 - miolo[..., None]) + np.array(NOITE, float) * miolo[..., None]
        alfa = np.asarray(mascara(todas, N, .55), float) / 255
        rgb = np.where(((1 - corpo) * dentro)[..., None] > .5, luz, rgb)
    else:
        rgb = luz * corpo[..., None] + np.array(NOITE, float) * (1 - corpo[..., None]); alfa = fora
    # brilho suave em volta, atrás da forma
    forca_brilho = CORES["Aurora Noite" if noite else "Aurora"][2]
    halo = np.asarray(Image.fromarray((fora * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.15 * N / 32)), float) / 255 * forca_brilho
    halo = halo * np.clip(np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)) * 32 / 2.2, 0, 1)   # some antes da beirada
    a = alfa + halo * (1 - alfa)
    pre = rgb * alfa[..., None] + cor * (halo * (1 - alfa))[..., None]
    # reduz com as cores já multiplicadas pela transparência (sem borda escura falsa)
    blocos = lambda m: m.reshape(n, SUPER, n, SUPER, -1).mean(axis=(1, 3))
    a2 = blocos(a[..., None]); c2 = np.where(a2 > 0, blocos(pre) / np.maximum(a2, 1e-6), 0)
    return np.dstack([np.clip(c2, 0, 255), a2 * 255]).round().astype(np.uint8)

# ---------------------------------------------------------------- arquivos do Windows

def cur(imagens, clique):
    """Vários tamanhos num .cur de 32 bits por ponto."""
    cab, dados = struct.pack("<HHH", 0, 2, len(imagens)), b""
    for im in imagens:
        n = im.shape[0]
        bgra = im[::-1, :, [2, 1, 0, 3]].tobytes()
        passo = ((n + 31) // 32) * 4
        mask = bytearray()
        for lin in im[::-1, :, 3]:
            bits = np.packbits(lin < 128).tobytes(); mask += bits + b"\0" * (passo - len(bits))
        img = struct.pack("<IiiHHIIiiII", 40, n, n * 2, 1, 32, 0, len(bgra) + len(mask), 0, 0, 0, 0) + bgra + bytes(mask)
        px, py = (min(n - 1, round(c * n / 32)) for c in clique)
        cab += struct.pack("<BBBBHHII", n, n, 0, 0, px, py, len(img), 6 + 16 * len(imagens) + len(dados))
        dados += img
    return cab + dados

def ani(quadros, ritmo):
    def bloco(nome, d): return nome + struct.pack("<I", len(d)) + d + (b"\0" if len(d) & 1 else b"")
    anih = struct.pack("<9I", 36, len(quadros), len(quadros), 0, 0, 0, 0, ritmo, 1)
    lista = b"fram" + b"".join(bloco(b"icon", q) for q in quadros)
    corpo = b"ACON" + bloco(b"anih", anih) + bloco(b"LIST", lista)
    return b"RIFF" + struct.pack("<I", len(corpo)) + corpo

if __name__ == "__main__":
    previas = {}
    for nome in CORES:
        pasta = SAIDA / nome; pasta.mkdir(parents=True, exist_ok=True)
        crs = ""
        for papel, (_, clique, anima, ex) in FORMAS.items():
            n_q = QUADROS if anima else 1
            qs = [[quadro(papel, t, k / n_q, nome == "Aurora Noite") for t in TAMANHOS] for k in range(n_q)]
            previas[nome, papel] = qs
            arq = ARQUIVOS[papel] + (".ani" if anima else ".cur")
            dados = [cur(q, clique) for q in qs]
            (pasta / arq).write_bytes(ani(dados, 4 if "giro" in ex else RITMO) if anima else dados[0])
            crs += f"[{papel}]\nPath={arq}\n\n"
        (pasta / "aurora.crs").write_text(crs, encoding="utf-8")
        (pasta / "LEIA-ME.txt").write_text(f"{nome}: cursor próprio da Aurora, desenhado do zero (scripts/cursores/desenhar-aurora.py).\n", encoding="utf-8")
        print(nome, round(sum(f.stat().st_size for f in pasta.iterdir()) / 1e6, 1), "MB")
    if len(sys.argv) > 2:                               # folha para conferir: fundo claro e escuro, 96 e 32 pontos
        L, A = 17 * 100, 150; folha = Image.new("RGB", (L, A * 4), (244, 244, 246)); d = ImageDraw.Draw(folha)
        for i, nome in enumerate(CORES):
            for j, fundo in enumerate([(246, 246, 248), (30, 30, 34)]):
                y0 = (i * 2 + j) * A; d.rectangle([0, y0, L, y0 + A], fill=fundo)
                for k, papel in enumerate(FORMAS):
                    q = previas[nome, papel][0]
                    for t, yy in ((3, 4), (0, 108)):
                        im = Image.fromarray(q[t], "RGBA"); folha.paste(im, (k * 100 + 2 + (30 if t == 0 else 0), y0 + yy), im)
        folha.save(sys.argv[2])
