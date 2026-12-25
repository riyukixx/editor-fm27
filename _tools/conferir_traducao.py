#!/usr/bin/env python3
"""Lista os textos do app e do mod que ainda nao tem ingles em app/tela/ingles.js. So le os arquivos.

Uso: py -3.12 _tools/conferir_traducao.py
Um texto montado com variaveis vira uma frase com {} no lugar delas. O que e nome interno, e nunca aparece na tela, fica em conferir_traducao_internos.txt.
Antes de por um texto novo la, veja se ele nao aparece mesmo.
"""
import re
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
DO_MOD = "Rotulos Conferencia Gravador Treino Ponte Analise Busca ContaCA Contrato Copia Duelo Fornada Mapas Memoria Mercado Reforcos Transferencia".split()
# Nomes de campo, de propriedade do jogo e de arquivo, o que so vai para o registro do mod, e pedacos que so aparecem dentro de uma frase que ja tem ingles.
INTERNOS = set((RAIZ / "_tools/conferir_traducao_internos.txt").read_text(encoding="utf-8").splitlines())
CORTES = [r"(?<=[.!?])\s+", r";\s+", r":\s+", r",\s+", r"\s→\s", r"\s?[()]\s?", r"\se\s"]

def cadeias(t, js):
    """Cada texto do codigo; 'a' + x + 'b' vira a{}b."""
    n, i, sai = len(t), 0, []
    aspas = "'\"`" if js else '"'
    def lit(i):
        q, j, b = t[i], i + 1, []
        verb = not js and i and t[i-1] == "@"
        while j < n and (t[j] != q or (verb and t[j:j+2] == '""')):
            if t[j] == "\\" and not verb: b.append({"n": "\n", "t": "\t"}.get(t[j+1], t[j+1])); j += 2
            else: b.append(t[j]); j += 1
        return "".join(b), j + 1
    def pula(i):
        # a expressao ate o proximo + no mesmo nivel; devolve (fim, seguiu com +)
        d = 0
        while i < n:
            c = t[i]
            if c in aspas: i = lit(i)[1]; continue
            if c in "([{": d += 1
            elif c in ")]}":
                if d == 0: return i, False
                d -= 1
            elif d == 0 and c in ",;?:": return i, False
            elif d == 0 and c == "+" and t[i+1] not in "+=": return i, True
            i += 1
        return i, False
    def espaco(i):
        while i < n and t[i].isspace(): i += 1
        return i
    while i < n:
        if t.startswith("//", i): i = t.find("\n", i); i = n if i < 0 else i; continue
        if t.startswith("/*", i): i = t.find("*/", i) + 2; continue
        if not js and t[i] == "'": i = t.find("'", i + 2) + 1 if t[i+1] == "\\" else i + 3; continue
        if t[i] not in aspas: i += 1; continue
        ini = i; s, i = lit(i); dentro = []; k = t[max(0, ini-40):ini].rstrip()
        if k.endswith("+"): s = "{}" + s
        while True:
            j = espaco(i)
            if j < n and t[j] == "+" and t[j+1] not in "+=":
                j = espaco(j + 1)
                if t[j] in aspas or (t[j] == "@" and t[j+1] in aspas):
                    if t[j] == "@": j += 1
                    x, i = lit(j); s += x
                else:
                    f, mais = pula(j); dentro.append(t[j:f]); s += "{}"; i = f
                continue
            break
        sai.append(s)
        for d in dentro: sai += cadeias(d, js)
    return sai
def serve(s):
    x = s.replace("{}", "").strip()
    if not re.search(r"[A-Za-zÀ-ú]{2}", x): return False
    if re.search(r"[À-ú]", x): return True
    if re.fullmatch(r"[a-z0-9_\-./:#=|*\[\]\"' ]+", x) and " " not in x and "{}" not in s: return False
    if re.match(r"^(M\d|/api|https?:|data-|\[data|aria|#)", x) or re.fullmatch(r"[\w/.#:|%-]*", x) and (x[0].islower() or re.search(r"[a-z][A-Z]|[/_#]", x)): return False
    return True

def miolo(t):
    return re.sub(r"\{n?\}", "{}", t.strip(" \t\n.,;:!?…"))


def main():
    texto = (RAIZ / "app/tela/ingles.js").read_text(encoding="utf-8")
    pares = [linha.split(" => ") for linha in texto.splitlines() if " => " in linha and not linha.startswith(("#", "//"))]
    erros = ["linha com duas setas: " + p[0] for p in pares if len(p) != 2]
    chaves, repetidas = {}, []
    for p in pares:
        k = miolo(p[0])
        if k in chaves and chaves[k] != p[1]:
            repetidas.append(k)
        chaves[k] = p[1]
        if p[0].count("{") != p[1].count("{"):
            erros.append("quantidade de {} diferente: " + p[0])
    erros += ["duas traducoes diferentes: " + k for k in repetidas]
    baixas = {k[:1].lower() + k[1:] for k in chaves}

    def sabe(t):
        t = miolo(t)
        sem_numeros = re.sub(r"\d+", "{}", t)
        if not re.search(r"[A-Za-zÀ-ú]{2}", t.replace("{}", "")) or t[:1].lower() + t[1:] in baixas or sem_numeros[:1].lower() + sem_numeros[1:] in baixas or t in INTERNOS:
            return True
        for c in CORTES:
            partes = re.split(c, t)
            if len(partes) > 1:
                return all(sabe(x) for x in partes)
        return False

    faltam, total = [], 0
    arquivos = [a for a in sorted((RAIZ / "app/tela").glob("*.js")) if a.name not in ("ingles.js", "idioma.js")] + sorted((RAIZ / "app").glob("*.cs"))
    for a in arquivos + [RAIZ / "mod" / (n + ".cs") for n in DO_MOD]:
        for s in dict.fromkeys(cadeias(a.read_text(encoding="utf-8-sig"), a.suffix == ".js")):
            if serve(s):
                total += 1
                if miolo(s).replace("\n", "\\n").replace("\t", "\\t") not in INTERNOS and not sabe(s):
                    faltam.append("%s: %s" % (a.name, miolo(s).replace("\n", "\\n").replace("\t", "\\t")))
    for linha in erros + faltam:
        print(linha)
    print("%d frases em ingles, %d textos conferidos, %d sem traducao, %d erros" % (len(chaves), total, len(faltam), len(erros)))
    return 1 if erros or faltam else 0


if __name__ == "__main__":
    sys.exit(main())