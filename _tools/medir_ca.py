#!/usr/bin/env python3
"""Mede quanto cada atributo custa em CA, por posicao em campo.

Uso: py -3.12 _tools/medir_ca.py MEDIR.bin CONFERIR.bin PASTA_DE_SAIDA     (precisa do numpy; leva cerca de 40 segundos)
Os dois arquivos saem do .build\\Despejar.exe, cada um com um save diferente aberto. Le mapa.json e mapa-extra.json
da PASTA_DE_SAIDA e escreve mapa-ca.json e check-ca.md. Nao abre o jogo.

A conta: em cada posicao, CA = base + soma(peso x atributo) - desconto pela nota na posicao. Vale a posicao que der o
maior numero, mais um tanto por cada outra posicao que ele joga. Os pesos saem do primeiro save; o erro, do segundo.
Os ocultos ficam de fora porque o peso deles deu zero.
"""
import json
import sys
from pathlib import Path

import numpy as np

UID = 400
REGISTRO = 808
CA_MINIMO = 40          # abaixo disso o jogo tem muito jogador incompleto
FAIXAS = [8, 10, 12, 15, 18, 21]   # notas das outras posicoes, cada faixa com o seu custo
ERRO_ACEITO = 4.5


def carregar(arquivo, campos, posicoes, ca):
    b = np.fromfile(arquivo, dtype=np.uint8).reshape(-1, REGISTRO)[:, 8:]
    y = b[:, UID + ca].astype(int) + 256 * b[:, UID + ca + 1].astype(int)
    b, y = b[y >= CA_MINIMO], y[y >= CA_MINIMO].astype(float)
    x = np.stack([b[:, UID + o] for o in campos.values()] + [np.ones(len(b), np.uint8)], 1).astype(float)
    return x, np.stack([b[:, UID + o] for o in posicoes.values()], 1).astype(int), y


def outras(p, j):
    q = p.copy()
    q[np.arange(len(j)), j] = 0
    return np.stack([((q >= a) & (q < b)).sum(1) for a, b in zip(FAIXAS, FAIXAS[1:])], 1).astype(float)


def ajustar(x, p, y, voltas=10):
    """Alterna: escolhe a posicao mais cara de cada um, e acha os pesos que melhor explicam o CA com essa escolha."""
    n, k = p.shape[1], x.shape[1]
    j = p.argmax(1)
    d = np.where(np.arange(21) >= 15, 20 - np.arange(21), 11 + (15 - np.arange(21)) * 3).astype(float)
    for _ in range(voltas):
        nota = p[np.arange(len(j)), j]
        usados = np.bincount(nota, minlength=21) > 60
        resto = np.c_[np.eye(21)[nota], outras(p, j)]
        g, h = np.zeros((n * k + resto.shape[1],) * 2), np.zeros(n * k + resto.shape[1])
        for i in range(n):          # cada jogador so entra nos pesos de uma posicao
            t, s = j == i, slice(i * k, (i + 1) * k)
            g[s, s] = x[t].T @ x[t]
            g[s, n * k:] = x[t].T @ resto[t]
            g[n * k:, s] = g[s, n * k:].T
            h[s] = x[t].T @ y[t]
        g[n * k:, n * k:], h[n * k:] = resto.T @ resto, resto.T @ y
        z = np.linalg.solve(g + 0.05 * np.eye(len(g)), h)
        w, nd, extra = z[:n * k].reshape(n, k).copy(), -z[n * k:n * k + 21], z[n * k + 21:]
        w[:, -1] -= nd[20]
        d = np.where(usados, nd - nd[20], np.maximum(d, 11))
        j = (x @ w.T - d[p]).argmax(1)
    for i in range(n):              # peso perto de zero, ou negativo, e ruido: vira zero, e a base compensa
        fora = np.append(w[i, :-1] < 0.005, False)
        w[i, -1] += (x[j == i][:, fora].mean(0) * w[i, fora]).sum() if (j == i).any() else 0
        w[i, fora] = 0
    return w, d, extra


def prever(x, p, w, d, extra):
    v = x @ w.T - d[p]
    return v.max(1) + outras(p, v.argmax(1)) @ extra


def main():
    if len(sys.argv) != 4:
        print(__doc__)
        return 2
    saida = Path(sys.argv[3])
    mapa, mais = (json.loads((saida / f).read_text(encoding="utf-8")) for f in ("mapa.json", "mapa-extra.json"))
    campos = dict(mapa["atributos"], **mais["goleiro"], **mais["pes"])
    medir, conferir = (carregar(a, campos, mais["posicoes"], mapa["habilidade"]["CA"]) for a in sys.argv[1:3])
    w, d, extra = ajustar(*medir)
    r = prever(conferir[0], conferir[1], w, d, extra) - conferir[2]
    erro = float(np.percentile(abs(r), 95))
    # O mod usa a diferenca entre dois jogadores parecidos; por isso os pesos tem de valer em toda faixa de CA.
    faixas = ["%d a %d: %+.1f" % (a, a + 19, r[(conferir[2] >= a) & (conferir[2] < a + 20)].mean()) for a in range(40, 160, 20)]
    erros = []
    if min(len(medir[2]), len(conferir[2])) < 20000:
        erros.append("poucos jogadores")
    if erro > ERRO_ACEITO or abs(r.mean()) > 1:
        erros.append("erro grande demais")
    if len(medir[2]) == len(conferir[2]) and (medir[2] == conferir[2]).all():
        erros.append("os dois arquivos sao do mesmo save")
    if mapa["build"] != mais["build"]:
        erros.append("os mapas sao de versoes diferentes do FM")
    if not erros:
        nomes = list(campos) + ["Base"]
        (saida / "mapa-ca.json").write_text(json.dumps({
            "build": mapa["build"],
            "erro": round(erro, 1),
            "desconto": {"Nota%d" % n: round(float(v), 2) for n, v in enumerate(d)},
            "outras": {"De%d" % a: round(float(v), 3) for a, v in zip(FAIXAS, extra)},
            "pesos": {pos: {c: round(float(v), 4) for c, v in zip(nomes, w[i]) if v} for i, pos in enumerate(mais["posicoes"])},
        }, indent=1) + "\n", encoding="utf-8")
    texto = ("pass" if not erros else "fail: " + "; ".join(erros)) + "\n\n" + "".join("- %s\n" % t for t in (
        "Medido em %d jogadores, conferido em %d de outro save" % (len(medir[2]), len(conferir[2])),
        "Erro no outro save: media %+.2f, 95%% ate %.1f, 99%% ate %.1f pontos de CA" % (r.mean(), erro, np.percentile(abs(r), 99)),
        "Erro medio por faixa de CA: " + ", ".join(faixas)))
    (saida / "check-ca.md").write_text(texto, encoding="utf-8")
    print(texto)
    for i, pos in enumerate(mais["posicoes"]):
        print(pos, ", ".join("%s %.2f" % (list(campos)[c], 5 * w[i, c]) for c in np.argsort(-w[i, :-1])[:7]))
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
