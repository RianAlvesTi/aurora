"""Faz cópias de um conjunto de cursores (.ani/.cur) em outras cores, girando o tom de cada ponto e mantendo
brilho, transparência e animação. Usado com o "Purple Glowing" (de Diamond, rw-designer.com, domínio público).
Rodar: python -I scripts/cursores/recolorir.py <pasta do conjunto original> <pasta de saída>"""
import colorsys, io, pathlib, shutil, struct, sys
from PIL import Image

orig, saida = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
CORES = {  # nome: (tom em graus, ou None para branco/prata), saturação extra
    "Brilho Azul": (212, 1.0), "Brilho Verde-água": (168, 1.0), "Brilho Rosa": (328, 1.0),
    "Brilho Âmbar": (36, 1.0), "Brilho Vermelho": (356, 1.0), "Brilho Branco": (None, 0.0),
}

def recolorir_pixels(px, tom, sat):
    """px: bytes BGRA. Devolve BGRA com o tom trocado."""
    out = bytearray(px)
    for i in range(0, len(px), 4):
        b, g, r, a = px[i:i + 4]
        if a == 0: continue
        h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        if tom is None: s, v = s * 0.08, min(1.0, v * 1.08)     # branco/prata: tira a cor e clareia um pouco
        else: h, s = tom / 360, min(1.0, s * sat)
        nr, ng, nb = colorsys.hsv_to_rgb(h, s, v)
        out[i:i + 3] = bytes((round(nb * 255), round(ng * 255), round(nr * 255)))
    return bytes(out)

def recolorir_ico(ico, tom, sat):
    """Arquivo .cur/.ico inteiro (bytes) -> recolorido."""
    ico = bytearray(ico)
    n = struct.unpack_from("<H", ico, 4)[0]
    for k in range(n):
        ent = 6 + 16 * k
        tam, off = struct.unpack_from("<II", ico, ent + 8)
        img = bytes(ico[off:off + tam])
        if img[:8] == b"\x89PNG\r\n\x1a\n":
            im = Image.open(io.BytesIO(img)).convert("RGBA")
            r, g, b, a = im.split(); bgra = Image.merge("RGBA", (b, g, r, a)).tobytes()
            nb = recolorir_pixels(bgra, tom, sat)
            b2, g2, r2, a2 = Image.frombytes("RGBA", im.size, nb).split()
            buf = io.BytesIO(); Image.merge("RGBA", (r2, g2, b2, a2)).save(buf, "PNG")
            raise SystemExit("PNG dentro do cursor: tamanho muda, não suportado ainda")
        hdr, w, h2, _, bpp = struct.unpack_from("<IiiHH", img, 0)
        if bpp != 32: raise SystemExit(f"cursor com {bpp} bits por ponto: só 32 é suportado")
        h = abs(h2) // 2
        ini = off + hdr
        ico[ini:ini + w * h * 4] = recolorir_pixels(bytes(ico[ini:ini + w * h * 4]), tom, sat)
    return bytes(ico)

def recolorir_ani(d, tom, sat):
    d = bytearray(d)
    i = 12
    while i < len(d):
        cid = bytes(d[i:i + 4]); sz = struct.unpack_from("<I", d, i + 4)[0]
        if cid == b"LIST":
            j = i + 12
            while j < i + 8 + sz:
                c2 = bytes(d[j:j + 4]); s2 = struct.unpack_from("<I", d, j + 4)[0]
                if c2 == b"icon": d[j + 8:j + 8 + s2] = recolorir_ico(bytes(d[j + 8:j + 8 + s2]), tom, sat)
                j += 8 + s2 + (s2 & 1)
        i += 8 + sz + (sz & 1)
    return bytes(d)

for nome, (tom, sat) in CORES.items():
    pasta = saida / nome
    pasta.mkdir(parents=True, exist_ok=True)
    for f in orig.iterdir():
        if f.suffix.lower() == ".ani": (pasta / f.name).write_bytes(recolorir_ani(f.read_bytes(), tom, sat))
        elif f.suffix.lower() == ".cur": (pasta / f.name).write_bytes(recolorir_ico(f.read_bytes(), tom, sat))
        elif f.suffix.lower() == ".crs": shutil.copy(f, pasta / f.name)
    (pasta / "LEIA-ME.txt").write_text(
        f"{nome}: cópia recolorida do conjunto \"Purple Glowing\", de Diamond (http://www.rw-designer.com/cursor-set/purple-glowing),\n"
        "liberado em domínio público pelo autor. Recolorido pelo Aurora (scripts/cursores/recolorir.py).\n", encoding="utf-8")
    print(nome, len(list(pasta.glob("*.ani"))), "cursores")
