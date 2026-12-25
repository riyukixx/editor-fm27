#!/usr/bin/env python3
"""Confere na memoria do FM a reputacao e as instalacoes dos clubes com o que o jogo mostra. So le.

Uso: py -3.12 -I _tools/mapear_instalacoes.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube recem-carregado e o mod instalado. Leva cerca de 25 segundos.
Le mapa-clube.json da PASTA_DE_SAIDA (como achar os clubes) e escreve mapa-instalacoes.json e check-instalacoes.md.

O clube aponta para a lista de times; o primeiro e o principal e guarda a reputacao. Aponta tambem para um bloco com as
instalacoes. O objeto das financas repete dois valores e guarda as comerciais. A prova e comparar 140 clubes sorteados, e o
seu, com o jogo. O jogo guarda respostas ate o dia passar: rode antes de editar.
"""
import json
import random
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import Jogo, perguntar  # noqa: E402

# A partir do clube: a lista de times, o bloco das instalacoes e o alvo da reputacao (16 bits; 0 quando nao ha).
TIMES, BLOCO, ALVO = 24, 256, 360
# A partir do time principal: o ponteiro de volta para o clube e a reputacao (16 bits, ate 10000).
CLUBE_DO_TIME, REPUTACAO = 48, 168
# Clube sem aquele nivel: na memoria fica 255, e o jogo responde -1.
SEM = 255
# 1 byte, de 1 a 20. No bloco, e no objeto das financas.
NO_BLOCO = {"Treino": 288, "Base": 299, "Jovens": 300, "Recrutamento": 301}
NAS_FINANCAS = {"Comercial": 2221}
COPIAS = {"Jovens": 2218, "Recrutamento": 2219}
PEDIDOS = {"Reputacao": "Reputation", "Treino": "TrainingFacilityRating/Rating", "Base": "YouthFacilityRating/Rating",
           "Jovens": "YouthCoachingLevel", "Recrutamento": "YouthRecruitment", "Comercial": "CorporateFacilityRating/Rating"}


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    c = json.loads((saida / "mapa-clube.json").read_text(encoding="utf-8"))
    jogo, erros, provas, clubes, tipos, copias, perto, vazios = Jogo(), [], [], {}, set(), 0, 0, 0
    q = lambda b, o=0: struct.unpack_from("<Q", b, o)[0] if len(b) >= o + 8 else 0
    for onde in jogo.varrer(struct.pack("<Q", jogo.base + int(c["tipo_clube"], 16)), 8):
        b = jogo.ler(onde, 400)
        if len(b) < 400:
            continue
        f = q(b, c["financas"])
        if q(jogo.ler(f, 8)) != jogo.base + int(c["tipo_financas"], 16):
            continue
        t = q(jogo.ler(q(b, TIMES), 8))
        time, bloco, financas = jogo.ler(t, 200), jogo.ler(q(b, BLOCO), 304), jogo.ler(f + 2200, 24)
        if len(time) < 200 or len(bloco) < 304 or len(financas) < 24 or q(time, CLUBE_DO_TIME) != onde:
            continue
        v = {n: bloco[o] for n, o in NO_BLOCO.items()}
        v.update({n: financas[o - 2200] for n, o in NAS_FINANCAS.items()})
        v["Reputacao"] = struct.unpack_from("<H", time, REPUTACAO)[0]
        # Da captacao de jovens o jogo mostra a copia. Time filiado tem 1 nos dois niveis da base e mostra os do outro clube.
        v["Mostrado"] = None if v["Jovens"] == v["Recrutamento"] == 1 or v["Recrutamento"] == SEM else financas[COPIAS["Recrutamento"] - 2200]
        tipos.add(q(time))
        # O jogo refaz as copias aos poucos: enquanto isso, ficam perto do valor. Num time filiado, sao as do outro clube.
        if SEM in (v["Jovens"], v["Recrutamento"]):
            vazios += 1
        else:
            copias += all(financas[o - 2200] == v[n] for n, o in COPIAS.items())
            perto += all(abs(financas[o - 2200] - v[n]) <= 2 for n, o in COPIAS.items())
        clubes[struct.unpack_from("<i", b, 8)[0]] = (struct.unpack_from("<I", b, c["uid"])[0], v)
    provas.append("%d clubes lidos, %d com as duas copias iguais, %d a no maximo 2 pontos, %d sem os niveis da base" % (len(clubes), copias, perto, vazios))
    absurdos = sum(v["Reputacao"] > 10000 or any(20 < v[n] < SEM for n in list(NO_BLOCO) + ["Comercial"]) for _, v in clubes.values())
    if len(clubes) < 100 or len(tipos) != 1 or copias < 0.75 * len(clubes) or perto < 0.85 * len(clubes) or vazios > 0.05 * len(clubes) or absurdos:
        erros.append("%d clubes, %d tipos de time, %d copias iguais, %d valores absurdos" % (len(clubes), len(tipos), copias, absurdos))
    else:
        meu = perguntar(["jogo/GameCurrentManagerClubTeam/Club/UniqueId"]).popitem()[1]
        dono = [i for i, (uid, _) in clubes.items() if str(uid) == meu]
        random.seed(4)
        # Os clubes pequenos demais respondem vazio; quem tem reputacao 1 e de mentira (selecoes de liga, por exemplo).
        amostra = dono + random.sample([i for i, (_, v) in clubes.items() if v["Reputacao"] > 100 and i not in dono], 140)
        if not dono:
            erros.append("nao achei o clube do usuario")
        r = perguntar(["clube:%d/%s" % (i, p) for i in amostra for p in PEDIDOS.values()])
        for nome, p in PEDIDOS.items():
            pares = [(clubes[i][1]["Mostrado" if nome == "Recrutamento" else nome], r.get("clube:%d/%s" % (i, p), "")) for i in amostra]
            if nome in NO_BLOCO:
                pares = [p for p, i in zip(pares, amostra) if not clubes[i][1]["Jovens"] == clubes[i][1]["Recrutamento"] == 1]
            if nome == "Jovens":
                pares = [(a, str(SEM) if b == "-1" else b) for a, b in pares]
            pares = [(a, int(b)) for a, b in pares if b.isdigit() and a is not None and (a != SEM or nome == "Jovens")]
            if nome in ("Reputacao", "Jovens"):  # o proprio numero; clube filiado mostra a base do outro
                certos = sum(a == b for a, b in pares)
                minimo = len(pares) if nome == "Reputacao" else 0.95 * len(pares)
            elif nome in ("Treino", "Base"):  # uma palavra a cada 2 pontos, de 11 a 20; clube filiado mostra as do outro
                certos = sum(b == 10 + a // 2 for a, b in pares)
                minimo = 0.95 * len(pares)
            else:  # tambem uma palavra: cada valor da memoria deve dar sempre a mesma, em ordem
                mais = {a: max(set(x), key=x.count) for a in {a for a, _ in pares} for x in [[b for k, b in pares if k == a]]}
                ordem = [mais[a] for a in sorted(mais) if sum(a == x for x, _ in pares) > 2]
                certos = sum(mais[a] == b for a, b in pares)
                minimo = 0.95 * len(pares) if ordem in (sorted(ordem), sorted(ordem)[::-1]) and len(set(ordem)) > 3 else len(pares) + 1
            provas.append("%s: %d de %d iguais ao que o jogo mostra" % (nome, certos, len(pares)))
            if len(pares) < 60 or certos < minimo:
                erros.append("%s: %d de %d" % (nome, certos, len(pares)))
    if not erros:
        (saida / "mapa-instalacoes.json").write_text(json.dumps(
            {"build": c["build"], "tipo_time": hex(tipos.pop() - jogo.base), "times": TIMES, "bloco": BLOCO, "alvo": ALVO,
             "clube_do_time": CLUBE_DO_TIME, "reputacao": REPUTACAO, "no_bloco": NO_BLOCO, "nas_financas": NAS_FINANCAS,
             "copias": COPIAS}, indent=1) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-instalacoes.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
