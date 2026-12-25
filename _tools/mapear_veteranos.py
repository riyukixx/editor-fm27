#!/usr/bin/env python3
"""Acha na memoria do FM os veteranos: jogadores que o jogo trata tambem como comissao tecnica. So le.

Uso: py -3.12 -I _tools/mapear_veteranos.py PASTA_DE_SAIDA
Com o FM aberto, um save que ja passou de uma temporada para outra e o mod instalado. Leva cerca de um minuto.
Le mapa.json, mapa-extra.json e mapa-transferencia.json da PASTA_DE_SAIDA e escreve mapa-veteranos.json e check-veteranos.md.

Na virada da temporada o jogo passa quase todo mundo de 30 anos ou mais para outro tipo de objeto. A parte de pessoa (nome,
nascimento, contrato) fica no mesmo lugar em relacao ao UID; a parte de jogador (atributos, posicoes, time) recua, porque a de
comissao entra no meio. Como acha: nas listas de elenco ha itens com outro marcador; depois do comeco de cada um, procura o UID
e um contrato que aponte de volta. A prova e comparar altura, pes, nascimento e atributos com o que o jogo responde.
"""
import collections
import json
import random
import re
import statistics
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import EXISTE, Jogo, perguntar  # noqa: E402

ANTES, DEPOIS = 1100, 220   # quanto ler em volta do ponteiro de tipo
MINIMO = 100                # veteranos nos elencos, para a prova valer; no primeiro ano de um save ha so uns 30
CARACTERISTICAS, OCULTAS = 180, 1 << 48 | 1 << 49 | 1 << 53 | 1 << 61 | 1 << 62   # ver mapear_caracteristicas.py


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    ler = lambda n: json.loads((saida / n).read_text(encoding="utf-8-sig"))
    mapa, extra, tr = ler("mapa.json"), ler("mapa-extra.json"), ler("mapa-transferencia.json")
    jogo, erros, provas = Jogo(), [], []
    b, dist = jogo.base, mapa["distancia_do_tipo"]
    um = lambda onde: struct.unpack("<Q", jogo.ler(onde, 8).ljust(8, b"\0"))[0]
    comum, contrato = b + int(mapa["tipo_no_modulo"], 16), b + int(extra["contrato"]["tipo"], 16)

    itens = {}   # item da lista de elenco -> times em que ele esta
    for t in jogo.varrer(struct.pack("<Q", b + int(tr["tipo_time"], 16)), 8):
        x = jogo.ler(t + tr["lista"], 24)
        ini, fim, cabe = struct.unpack("<3Q", x) if len(x) == 24 else (0, 0, 0)
        if 0x10000 < ini < fim <= cabe and (fim - ini) % 8 == 0 and fim - ini <= 3200:
            for p in struct.unpack("<%dQ" % ((fim - ini) // 8), jogo.ler(ini, fim - ini).ljust(fim - ini, b"\0")):
                itens.setdefault(p, []).append(t)
    achados, donos = collections.Counter(), {}
    for p in itens:
        x = jogo.ler(p, 2000)
        for o in range(tr["objeto"] + 8, len(x) - tr["contrato"] - 8, 8):
            tipo, c = struct.unpack_from("<Q", x, o)[0], struct.unpack_from("<Q", x, o + tr["contrato"])[0]
            if tipo != comum and b <= tipo < b + jogo.tamanho and c > 0x10000 and um(c) == contrato and um(c + tr["jogador_no_contrato"]) == p + o:
                achados[(tipo, o - tr["objeto"])] += 1
                donos[p + o] = itens[p]
    provas.append("Itens de elenco com outro tipo: %s" % ", ".join("%s recuo %d (%d)" % (hex(t - b), r, n) for (t, r), n in achados.most_common(4)))
    if not achados or achados.most_common(1)[0][1] < 0.95 * sum(achados.values()):
        erros.append("nao ha um tipo so para os veteranos" if achados else "este save nao tem veteranos; use um que ja passou de uma temporada para outra")
    else:
        (tipo, recuo), _ = achados.most_common(1)[0]
        lugar = lambda d: ANTES + dist + (d - recuo if d < -dist else d)
        gente, no_time = {}, 0
        for o in donos:
            x = jogo.ler(o - ANTES, ANTES + DEPOIS)
            indice, uid = struct.unpack_from("<iI", x.ljust(ANTES + DEPOIS, b"\0"), ANTES + dist - 4)
            if um(o) == tipo and uid and indice in EXISTE:
                gente[uid] = (indice, x, o)
                no_time += um(o + tr["time"] - recuo) in donos[o]
        ca, pa = mapa["habilidade"]["CA"], mapa["habilidade"]["PA"]
        dois = lambda x, d: struct.unpack_from("<h", x, lugar(d))[0]
        ruins = sum(not (0 <= dois(x, ca) <= dois(x, pa) <= 200 and all(1 <= x[lugar(d)] <= 100 for d in mapa["atributos"].values())) for _, x, _ in gente.values())
        provas.append("%d veteranos em elencos: %d com atributos, CA ou PA fora da faixa, e %d com o time atual igual ao da lista" % (len(gente), ruins, no_time))
        if len(gente) < MINIMO or ruins > 0.01 * len(gente) or no_time < 0.97 * len(gente):
            erros.append(provas[-1])
        else:
            random.seed(6)
            # Os de CA alto primeiro: deles o jogo mostra os atributos sem precisar de olheiro.
            famosos = sorted(gente, key=lambda u: -dois(gente[u][1], ca))[:120]
            quais, nomes = random.sample(sorted(gente), min(140, len(gente))), sorted(mapa["atributos"])
            pedidos = ["pessoa:%d/%s" % (gente[u][0], p) for u in quais for p in ("Height", "DateOfBirth", "FullContract/EndDate", "IsInjured")]
            pedidos += ["pessoa:%d/Footedness/PreferredFoot" % gente[u][0] for u in famosos]
            atributo = lambda u, a: "pessoa:%d/Attribute%s/PropertyValue" % (gente[u][0], a)
            # Sem olheiro o jogo esconde quase tudo: metade dos 36 de cada um, revezando, para todos terem prova.
            pares = [(u, a) for n, u in enumerate(famosos[:60]) for a in nomes[n % 2::2]]
            pedidos += ["pessoa:%d/PlayerTraits%s" % (gente[u][0], p) for u in famosos for p in ("Visible", "Count")]
            r = perguntar(pedidos + [atributo(u, a) for u, a in pares])
            med, pes, con = extra["medidas"], extra["pes"], extra["contrato"]
            pega = lambda u, p: r.get("pessoa:%d/%s" % (gente[u][0], p), "")
            data = lambda t: (int(t) >> 8 & 0x1FF, int(t) >> 17)

            def confere(nome, minimo, casos):
                certos = sum(casos)
                provas.append("%s: %d de %d iguais ao que o jogo mostra" % (nome, certos, len(casos)))
                if len(casos) < minimo or certos < len(casos):
                    erros.append(provas[-1])

            confere("Altura", 90, [gente[u][1][lugar(med["Altura"])] == int(v) for u in quais for v in [pega(u, "Height")] if v.isdigit()])
            nascer = [(u, m.group(1)) for u in quais for m in [re.search(r"Data1 = (\d+)", pega(u, "DateOfBirth"))] if m]
            confere("Nascimento", 90, [data(v) == (dois(gente[u][1], med["NascDia"]) & 0x1FF, dois(gente[u][1], med["NascAno"])) for u, v in nascer])

            def preferido(e, d):   # o mesmo de Memoria.PePreferido
                v = lambda x: max(1, (x + 2) // 5)
                return 4 if v(min(e, d)) >= 18 else (0 if v(d) < 8 else 1) if e > d else (2 if v(e) < 8 else 3)
            # O 5 quer dizer que o jogo ainda nao sabe o pe dele.
            confere("Pe preferido", 60, [preferido(gente[u][1][lugar(pes["PeEsquerdo"])], gente[u][1][lugar(pes["PeDireito"])]) == int(v)
                                         for u in famosos for v in [pega(u, "Footedness/PreferredFoot")] if v in ("0", "1", "2", "3", "4")])
            confere("Atributos", 100, [max(1, (gente[u][1][lugar(mapa["atributos"][a])] + 2) // 5) == int(v)
                                       for u, a in pares for v in [pega(u, "Attribute%s/PropertyValue" % a)] if v.isdigit() and v != "0"])
            # Com o treinador sem clube o jogo mostra as de quase ninguem. A outra prova, de 24/12/2026: em 7.531 de 7.635
            # veteranos elas eram as mesmas de antes da virada, no mesmo lugar em relacao ao UID.
            confere("Caracteristicas", 0, [bin(struct.unpack_from("<Q", gente[u][1], lugar(CARACTERISTICAS))[0] & ~OCULTAS).count("1") == int(pega(u, "PlayerTraitsCount") or -1)
                                            for u in famosos if pega(u, "PlayerTraitsVisible") == "True"])
            fins = []
            for u in quais:
                m, c = re.search(r"Data1 = (\d+)", pega(u, "FullContract/EndDate")), struct.unpack_from("<Q", gente[u][1], lugar(con["Ponteiro"]))[0]
                if m and c:
                    x = jogo.ler(c, 80)
                    fins.append(len(x) == 80 and data(m.group(1)) == (struct.unpack_from("<H", x, con["FimDia"])[0] & 0x1FF, struct.unpack_from("<H", x, con["FimAno"])[0]))
            confere("Fim do contrato", 30, fins)
            machucado = []
            for u in quais:
                v, lista = pega(u, "IsInjured"), um(gente[u][2] + dist + extra["lesao"]["Ponteiro"] - recuo)
                if v in ("True", "False"):
                    ini, fim = struct.unpack("<2Q", jogo.ler(lista, 16).ljust(16, b"\0")) if lista else (0, 0)
                    machucado.append((fim > ini) == (v == "True"))
            confere("Machucado", 90, machucado)
            # O CA o jogo nao responde. Ele acompanha a media dos atributos, e no goleiro a das notas de goleiro.
            media = lambda x, quais_: sum(x[lugar(d)] for d in quais_) / len(quais_)
            linha = [x for _, x, _ in gente.values() if x[lugar(extra["posicoes"]["PosGK"])] < 10]
            corr = statistics.correlation([dois(x, ca) for x in linha], [media(x, mapa["atributos"].values()) for x in linha])
            provas.append("CA e media dos atributos: correlacao %.2f em %d jogadores de linha" % (corr, len(linha)))
            faixas = sum(not (all(1 <= x[lugar(d)] <= 20 for d in list(extra["posicoes"].values()) + list(extra["personalidade"].values()) + list(extra["moral"].values()))
                              and max(x[lugar(d)] for d in extra["posicoes"].values()) >= 15) for _, x, _ in gente.values())
            provas.append("Posicoes, personalidade ou moral fora de 1 a 20, ou sem posicao boa: %d" % faixas)
            if corr < 0.8 or faixas > 0.01 * len(gente):
                erros.append("; ".join(provas[-2:]))
            if not erros:
                (saida / "mapa-veteranos.json").write_text(json.dumps({"build": mapa["build"], "tipo_veterano": hex(tipo - b), "recuo": recuo}, indent=1) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-veteranos.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
