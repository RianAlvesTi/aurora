"""Compõe os sons do Aurora (originais, feitos aqui com matemática: sinos suaves).
Uso: python compor-sons.py <pasta de saída>"""
import sys, os, wave, numpy as np

SR = 44100
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)

def nota(n):  # n = semitons a partir do Lá 440
    return 440.0 * 2 ** (n / 12)

def sino(freq, dur, vol=1.0, brilho=1.0, decai=4.0):
    t = np.arange(int(SR * dur)) / SR
    parciais = [(1, 1.0), (2.0, 0.42 * brilho), (3.01, 0.18 * brilho), (4.22, 0.09 * brilho), (5.43, 0.04 * brilho)]
    s = np.zeros_like(t)
    for mult, amp in parciais:
        s += amp * np.sin(2 * np.pi * freq * mult * t + 0.3 * mult) * np.exp(-t * decai * (0.7 + 0.45 * mult))
    ataque = np.clip(t / 0.006, 0, 1)
    return s * ataque * vol

def suave(freq, dur, vol=1.0):  # nota redonda, sem brilho (para avisos e erros)
    t = np.arange(int(SR * dur)) / SR
    s = np.sin(2 * np.pi * freq * t) + 0.25 * np.sin(2 * np.pi * freq * 2 * t)
    env = np.clip(t / 0.012, 0, 1) * np.exp(-t * 6.5)
    return s * env * vol

def juntar(partes, total):
    out = np.zeros(int(SR * total))
    for inicio, som in partes:
        i = int(SR * inicio)
        n = min(len(som), len(out) - i)
        out[i:i + n] += som[:n]
    return out

def ambiente(s, mix=0.22):  # um pouco de "sala" para não soar seco
    out = s.copy()
    for atraso, g in [(0.043, 0.5), (0.071, 0.35), (0.113, 0.25), (0.167, 0.15)]:
        d = int(SR * atraso)
        out[d:] += s[:-d] * g * mix * 2
    return out

def salvar(nome, s, pico=0.55):
    s = ambiente(s)
    s = s / (np.max(np.abs(s)) + 1e-9) * pico
    fim = int(SR * 0.04)
    s[-fim:] *= np.linspace(1, 0, fim)
    dados = (s * 32767).astype('<i2').tobytes()
    with wave.open(os.path.join(OUT, nome + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(dados)

# Notificação: duas notas subindo (Mi → Si)
salvar('notificacao', juntar([(0, sino(nota(19), 1.2, 0.8)), (0.11, sino(nota(26), 1.3, 1.0))], 1.45))
# Padrão: um toque curto
salvar('padrao', juntar([(0, sino(nota(21), 0.6, 1.0, brilho=0.7, decai=7))], 0.65), pico=0.45)
# Informação: um sino só
salvar('informacao', juntar([(0, sino(nota(24), 1.1, 1.0))], 1.15), pico=0.5)
# Aviso: duas notas descendo, mais redondas
salvar('aviso', juntar([(0, suave(nota(14), 0.7)), (0.14, suave(nota(9), 0.8))], 1.0))
# Erro: duas notas graves e suaves
salvar('erro', juntar([(0, suave(nota(2), 0.6)), (0.12, suave(nota(-3), 0.8, 0.9))], 0.95))
# Aparelho conectado: três notas subindo; desconectado: descendo
salvar('conectado', juntar([(0, sino(nota(12), 0.8, 0.7)), (0.08, sino(nota(16), 0.8, 0.8)), (0.16, sino(nota(19), 1.0, 1.0))], 1.2))
salvar('desconectado', juntar([(0, sino(nota(19), 0.8, 0.8)), (0.08, sino(nota(16), 0.8, 0.8)), (0.16, sino(nota(12), 1.0, 0.9))], 1.2))
# Mensagem: três notinhas brilhantes
salvar('mensagem', juntar([(0, sino(nota(24), 0.6, 0.6)), (0.07, sino(nota(28), 0.6, 0.7)), (0.14, sino(nota(31), 0.9, 0.9))], 1.05))
print('ok')
