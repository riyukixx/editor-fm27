#!/usr/bin/env python3
"""Acha a comissao tecnica (treinadores, olheiros, medicos...) na memoria do FM e confere com o jogo. So le.

Uso: py -3.12 -I _tools/mapear_comissao.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube carregado ha pouco e o mod instalado. Leva cerca de 70 segundos.
Le mapa.json da PASTA_DE_SAIDA (para saber a versao do FM) e escreve mapa-comissao.json e check-comissao.md.

Como acha: pega o UID de quem trabalha no seu clube, procura na memoria e fica com o lugar em que os atributos batem com
os do jogo; 12 bytes antes do UID esta o ponteiro de tipo, igual em toda a comissao. A prova e comparar todos os atributos
da sua comissao e os de gente sorteada de fora. O jogo guarda a resposta de cada um ate o dia passar: rode antes de editar.
"""
import json
import random
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import EXISTE, Jogo, perguntar  # noqa: E402

# Nome no jogo (mais "Attribute") -> lugar a partir do UID, 1 byte de 1 a 100; o jogo mostra (valor + 2) / 5.
CEM = {"GoalkeepingCoaching": -225, "JudgingPlayerAbility": -224, "JudgingPlayerPotential": -223, "PeopleManagement": -222,
       "Motivating": -221, "Physiotherapy": -220, "TacticalKnowledge": -219, "Attacking": -218, "Defending": -217,
       "CoachingFitness": -216, "Possession": -215, "Technical": -214, "Tactical": -213, "AnalysingData": -208,
       "SportsScience": -205, "Negotiating": -203, "JudgingStaffAbility": -202, "SetPieces": -201, "Determination": -239}
# Estes ja vao de 1 a 20.
VINTE = {"Authority": -248, "WorkingWithYoungster": -240, "Adaptability": 100}
# 16 bits, de 0 a 200. O jogo nao mostra; vale pela regra de nunca o CA passar do PA.
HABILIDADE = {"CA": -50, "PA": -48}
ANTES, TAMANHO, TIPO = 252, 360, 12


def valor(b, campo):
    x = b[ANTES + (CEM.get(campo) or VINTE.get(campo))]
    return max(1, (x + 2) // 5) if campo in CEM else x


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    build = json.loads((saida / "mapa.json").read_text(encoding="utf-8"))["build"]
    jogo, campos, erros, provas = Jogo(), list(CEM) + list(VINTE), [], []
    r = perguntar(["jogo/GameCurrentManagerClubTeam/StaffAllList|UniqueId"])
    meus = {int(v) & 0xFFFFFFFF for p, v in r.items() if p.endswith("/UniqueId") and v.lstrip("-").isdigit()}
    pega = lambda i, c: r.get("pessoa:%d/%sAttribute/PropertyValue" % (i, c), "")
    tipos = {}
    for uid in sorted(meus)[1:3]:
        for onde in jogo.varrer(struct.pack("<I", uid), 4):
            b = jogo.ler(onde - ANTES, TAMANHO)
            if len(b) < TAMANHO:
                continue
            (t,) = struct.unpack_from("<Q", b, ANTES - TIPO)
            (ca, pa) = struct.unpack_from("<2h", b, ANTES + HABILIDADE["CA"])
            if jogo.base <= t < jogo.base + jogo.tamanho and 0 <= ca <= pa <= 200 and all(1 <= valor(b, c) <= 20 for c in campos):
                tipos[t] = tipos.get(t, 0) + 1
        if tipos:
            break
    if len(tipos) != 1:
        erros.append("achei %d tipos de objeto para a comissao" % len(tipos))
    else:
        (tipo,) = tipos
        gente, repetidos = {}, set()
        for onde in jogo.varrer(struct.pack("<Q", tipo), 8):
            b = jogo.ler(onde + TIPO - ANTES, TAMANHO)
            if len(b) < TAMANHO:
                continue
            uid = struct.unpack_from("<I", b, ANTES)[0]
            if not uid or struct.unpack_from("<i", b, ANTES - 4)[0] not in EXISTE:  # memoria ja solta, que nao e mais uma pessoa
                continue
            (repetidos.add(uid) if uid in gente else gente.__setitem__(uid, b))
        indice = lambda uid: struct.unpack_from("<i", gente[uid], ANTES - 4)[0]
        habil = [struct.unpack_from("<2h", b, ANTES + HABILIDADE["CA"]) for b in gente.values()]
        ruins = sum(not 0 <= ca <= pa <= 200 for ca, pa in habil)
        random.seed(8)
        fora = random.sample([u for u in gente if u not in meus and indice(u) >= 0], 120)
        dentro = [u for u in meus if u in gente]
        # Dos de fora, 7 atributos cada, variando: cabe em tres pedidos e cobre todos.
        pedidos = [(u, c) for u in dentro for c in campos] + [(u, campos[(n * 7 + k) % len(campos)]) for n, u in enumerate(fora) for k in range(7)]
        r = perguntar(["pessoa:%d/%sAttribute/PropertyValue" % (indice(u), c) for u, c in pedidos])
        for nome, grupo in (("seu clube", set(dentro)), ("de fora", set(fora))):
            certos, total, quem, vistos = 0, 0, set(), set()
            for u, c in pedidos:
                v = pega(indice(u), c)
                if u not in grupo or not v.isdigit() or v == "0":  # 0: cargo sem atributos, ou o jogo nao mostra
                    continue
                total += 1
                certos += int(v) == valor(gente[u], c)
                quem.add(u)
                vistos.add(c)
            provas.append("%s: %d de %d atributos iguais aos do jogo, em %d pessoas" % (nome, certos, total, len(quem)))
            if certos < total or len(quem) < 15 or len(vistos) < len(campos):
                erros.append("%s: %d de %d iguais, %d pessoas, %d atributos" % (nome, certos, total, len(quem), len(vistos)))
        provas.append("%d pessoas na memoria, %d repetidas, %d com CA maior que PA ou fora de 0 a 200" % (len(gente), len(repetidos), ruins))
        if repetidos or ruins:
            erros.append("objetos repetidos ou CA e PA absurdos")
        if not erros:
            (saida / "mapa-comissao.json").write_text(json.dumps(
                {"build": build, "tipo_comissao": hex(tipo - jogo.base), "distancia": TIPO, "habilidade": HABILIDADE,
                 "cem": CEM, "vinte": VINTE}, indent=1) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-comissao.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
