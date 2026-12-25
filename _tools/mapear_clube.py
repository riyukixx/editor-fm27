#!/usr/bin/env python3
"""Acha onde o FM guarda o dinheiro de cada clube e confere com o jogo. So le.

Uso: py -3.12 -I _tools/mapear_clube.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube recem-carregado e o mod instalado (ele responde as perguntas). Leva menos de 1 minuto.
Le mapa.json da PASTA_DE_SAIDA (para saber a versao do FM) e escreve mapa-clube.json e check-clube.md.

Como acha: o jogo responde o saldo, a verba e a folha exatos do seu clube, em libras. Onde os tres aparecem juntos esta o
objeto das financas; quem aponta para ele, com o UID do seu clube, e o clube. A prova e pedir ao jogo os tres valores de
outros clubes sorteados: cada campo tem de ter um lugar so, igual ao do jogo em pelo menos 95% deles. Nao se exige 100%
porque o jogo as vezes mostra 0 onde guarda 1 libra. Num time B o jogo mostra o saldo do clube principal: ele so conta
se o valor for, no mesmo lugar, o de outro clube da memoria. O segundo melhor lugar tem de ficar longe.
"""
import json
import random
import re
import struct
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(RAIZ / "_tools"))
from mapear_estadio import Jogo, perguntar  # noqa: E402

CAMPOS = {"saldo": "OverallBalance", "verba": "TransferBudget", "folha": "WageBudget"}
MEU = "jogo/GameCurrentManagerClubTeam/Club/"
ALCANCE, INDICE, UID = 4096, 8, 12
SORTEADOS, MIN_CLUBES = 90, 100


def numero(texto):
    m = re.search(r"-?\d+", (texto or "").split("=")[-1])
    return int(m.group()) if m else None


def comeco(jogo, dentro, alcance):
    """Volta de 8 em 8 bytes ate o ponteiro de tipo que abre o objeto."""
    base = (dentro & ~7) - alcance
    b = jogo.ler(base, alcance + 8)
    for o in range(len(b) - 8, -1, -8):
        (v,) = struct.unpack_from("<Q", b, o)
        if jogo.base <= v < jogo.base + jogo.tamanho:
            return base + o, v
    return 0, 0


def lugares(financas, valores):
    """Para cada campo, os lugares em ordem de acerto: (quantos clubes iguais ao jogo, lugar)."""
    achados = {}
    for campo in CAMPOS:
        achados[campo] = sorted(((sum(struct.unpack_from("<i", financas[i], o)[0] == v[campo] for i, v in valores.items()), o)
                                 for o in range(8, ALCANCE - 4, 4)), reverse=True)
    return achados


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    build = json.loads((saida / "mapa.json").read_text(encoding="utf-8"))["build"]
    jogo, erros, provas = Jogo(), [], []
    r = perguntar([MEU + p for p in ["UniqueId", *CAMPOS.values()]])
    uid, meus = numero(r.get(MEU + "UniqueId")), {c: numero(r.get(MEU + p)) for c, p in CAMPOS.items()}
    if not uid or None in meus.values() or not meus["saldo"]:
        print("fail: o jogo nao informou o dinheiro do seu clube:", meus)
        (saida / "check-clube.md").write_text("fail: o jogo nao informou o dinheiro do seu clube\n", encoding="utf-8")
        return 1

    donos = {}
    for onde in jogo.varrer(struct.pack("<i", meus["saldo"]), 4):
        perto = jogo.ler(onde, ALCANCE)
        if any(perto.find(struct.pack("<i", meus[c])) < 0 for c in ("verba", "folha")):
            continue
        financas, tipo_financas = comeco(jogo, onde, 256)
        if not financas:
            continue
        for aponta in jogo.varrer(struct.pack("<Q", financas), 8):
            clube, tipo_clube = comeco(jogo, aponta, 1024)
            if clube and struct.unpack("<I", jogo.ler(clube + UID, 4).ljust(4, b"\0"))[0] == uid & 0xFFFFFFFF:
                donos[(tipo_clube, tipo_financas, aponta - clube)] = clube
    if len(donos) != 1:
        erros.append("achei %d estruturas para o seu clube, esperava 1" % len(donos))
    else:
        ((tipo_clube, tipo_financas, ponteiro),) = donos
        clubes, uids = {}, set()
        for onde in jogo.varrer(struct.pack("<Q", tipo_clube), 8):
            b = jogo.ler(onde, ponteiro + 8)
            if len(b) < ponteiro + 8:
                continue
            (f,) = struct.unpack_from("<Q", b, ponteiro)
            financas = jogo.ler(f, ALCANCE) if f else b""
            if len(financas) < ALCANCE or struct.unpack_from("<Q", financas)[0] != tipo_financas:
                continue
            clubes[struct.unpack_from("<i", b, INDICE)[0]] = financas
            uids.add(struct.unpack_from("<I", b, UID)[0])
        random.seed(8)
        amostra = random.sample([i for i in clubes if i >= 0], min(SORTEADOS, len(clubes)))
        r = perguntar(["clube:%d/%s" % (i, p) for i in amostra for p in CAMPOS.values()])
        valores = {i: {c: numero(r.get("clube:%d/%s" % (i, p))) for c, p in CAMPOS.items()} for i in amostra}
        valores = {i: v for i, v in valores.items() if None not in v.values()}
        achados = lugares(clubes, valores)
        provas.append("%d clubes na memoria, %d UIDs diferentes" % (len(clubes), len(uids)))
        for campo, bons in achados.items():
            (certos, lugar), (segundo, _) = bons[:2]
            todos = {struct.unpack_from("<i", f, lugar)[0] for f in clubes.values()} - {0}
            do_principal = sum(struct.unpack_from("<i", clubes[i], lugar)[0] != v[campo] and v[campo] in todos for i, v in valores.items())
            provas.append("%s: %d de %d clubes sorteados iguais ao jogo, mais %d times B com o do clube principal; no segundo melhor lugar, %d" % (campo, certos, len(valores), do_principal, segundo))
            if certos + do_principal < 0.95 * len(valores) or certos < 0.8 * len(valores) or segundo > 0.9 * len(valores):
                erros.append("%s: o lugar nao ficou claro" % campo)
        if len(valores) < 60:
            erros.append("so %d clubes responderam" % len(valores))
        if len(clubes) < MIN_CLUBES or len(uids) != len(clubes):
            erros.append("clubes de menos ou com UID repetido")
        if not erros:
            (saida / "mapa-clube.json").write_text(json.dumps({
                "build": build, "tipo_clube": hex(tipo_clube - jogo.base), "tipo_financas": hex(tipo_financas - jogo.base),
                "uid": UID, "indice": INDICE, "financas": ponteiro, **{c: b[0][1] for c, b in achados.items()},
                "clubes": len(clubes)}, indent=2) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-clube.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
