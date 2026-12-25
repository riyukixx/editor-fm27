#!/usr/bin/env python3
"""Confere na memoria do FM como o jogador, o contrato e o elenco do clube se ligam. So le.

Uso: py -3.12 -I _tools/mapear_transferencia.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube recem-carregado e o mod instalado. Leva cerca de 40 segundos.
Le mapa.json, mapa-extra.json, mapa-clube.json e mapa-instalacoes.json da PASTA_DE_SAIDA e escreve mapa-transferencia.json
e check-transferencia.md.

O jogador aponta para o time em que esta e para o contrato; o contrato aponta de volta para ele e, duas vezes, para o time
que o contratou; o time guarda a lista do elenco. A prova e que as pontas contam a mesma historia em todos os jogadores do
save, e que o clube do contrato e o que o jogo responde em 120 sorteados. Na lista ha tambem jogadores-treinadores e os
sem nome que completam clubes pequenos: cada especie tem o seu marcador no comeco do objeto, e so as comuns sao aceitas.
"""
import collections
import json
import random
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import EXISTE, Jogo, perguntar  # noqa: E402

# A partir do ponteiro de tipo do jogador: o comeco do objeto (para tras), o time atual, o contrato e o de emprestimo.
OBJETO, TIME, CONTRATO, EMPRESTIMO = 648, -344, 168, 176
# No contrato: o jogador, e o time que o contratou, repetido.
JOGADOR_NO_CONTRATO, TIME_NO_CONTRATO, OUTRO_TIME = 8, 16, 24
# No time: o clube e a lista do elenco (comeco, fim, ate onde cabe). No clube: a lista de times; o primeiro e o principal.
CLUBE_DO_TIME, LISTA, TIMES = 48, 56, 24
# Uma especie de item so vale se aparecer pelo menos tantas vezes ao lado de jogadores.
MINIMO_DA_ESPECIE = 20


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    ler = lambda n: json.loads((saida / n).read_text(encoding="utf-8-sig"))
    mapa, extra, c, inst = ler("mapa.json"), ler("mapa-extra.json"), ler("mapa-clube.json"), ler("mapa-instalacoes.json")
    jogo, erros, provas = Jogo(), [], []
    b = jogo.base
    hexa = lambda v: int(v, 16) if isinstance(v, str) else v
    tipo_jog, tipo_contrato = b + hexa(mapa["tipo_no_modulo"]), b + hexa(extra["contrato"]["tipo"])
    tipo_time, tipo_clube = b + hexa(inst["tipo_time"]), b + hexa(c["tipo_clube"])
    um = lambda onde: struct.unpack("<Q", jogo.ler(onde, 8).ljust(8, b"\0"))[0]

    jogadores = {}   # ponteiro de tipo -> (indice, time, contrato, emprestimo)
    for o in jogo.varrer(struct.pack("<Q", tipo_jog), 8):
        x = jogo.ler(o + TIME, EMPRESTIMO + 8 - TIME)
        if len(x) < EMPRESTIMO + 8 - TIME:
            continue
        indice, uid = struct.unpack_from("<iI", x, 8 - TIME)
        if uid and indice in EXISTE:
            jogadores[o] = (indice, struct.unpack_from("<Q", x)[0], *struct.unpack_from("<2Q", x, CONTRATO - TIME))
    comeco = {o - OBJETO: o for o in jogadores}
    times, clubes, donos, folga, listas = {}, {}, {}, 0, []
    for t in jogo.varrer(struct.pack("<Q", tipo_time), 8):
        x = jogo.ler(t, LISTA + 24)
        if len(x) < LISTA + 24:
            continue
        clubes[t], (ini, fim, cabe) = struct.unpack_from("<Q", x, CLUBE_DO_TIME)[0], struct.unpack_from("<3Q", x, LISTA)
        if not (0x10000 < ini < fim <= cabe and (fim - ini) % 8 == 0 and fim - ini <= 3200):
            continue
        itens = struct.unpack("<%dQ" % ((fim - ini) // 8), jogo.ler(ini, fim - ini).ljust(fim - ini, b"\0"))
        if any(p in comeco for p in itens):
            listas.append((t, itens, cabe > fim))
    marcador = {p: um(p) for _, itens, _ in listas for p in itens}
    quantos = collections.Counter(marcador.values())
    especies = sorted(m for m, n in quantos.items() if n >= MINIMO_DA_ESPECIE and b <= m < b + jogo.tamanho)
    for t, itens, sobra in listas:
        if all(marcador[p] in especies for p in itens):
            times[t] = itens
            folga += sobra
            for p in itens:
                donos.setdefault(p, set()).add(t)
    provas.append("Especies de item nas listas: %s" % ", ".join("%s (%d)" % (hex(m - b), quantos[m]) for m in especies))
    if not 1 <= len(especies) <= 4 or len({um(p) for p in comeco}) != 1 or um(next(iter(comeco))) not in especies:
        erros.append("os jogadores comuns nao tem um marcador so")

    ligados = na_lista = de_volta = iguais = mesmo = emprestados = fora = com_emprestimo = 0
    bons = []
    for o, (indice, time, contrato, emprestimo) in jogadores.items():
        if not contrato or time not in clubes:
            continue
        x = jogo.ler(contrato, 32)
        if len(x) < 32 or struct.unpack_from("<Q", x)[0] != tipo_contrato:
            continue
        ligados += 1
        volta, t1, t2 = struct.unpack_from("<Q", x, JOGADOR_NO_CONTRATO)[0], *struct.unpack_from("<Q", x, TIME_NO_CONTRATO), *struct.unpack_from("<Q", x, OUTRO_TIME)
        esta = time in donos.get(o - OBJETO, ())
        na_lista += esta
        de_volta += volta == o
        iguais += t1 == t2
        if t1 in clubes and clubes[t1] == clubes[time]:
            mesmo += 1
            com_emprestimo += emprestimo != 0
            if esta and not emprestimo and t1 == t2 and volta == o:
                bons.append((indice, clubes[time]))
        else:
            fora += 1
            emprestados += emprestimo != 0
    provas.append("%d jogadores com contrato e time, %d times com elenco, %d com lugar sobrando" % (ligados, len(times), folga))
    provas.append("O contrato aponta de volta para o jogador: %d. Os dois times do contrato iguais: %d" % (de_volta, iguais))
    provas.append("O jogador esta na lista do time dele: %d" % na_lista)
    provas.append("Time e contrato em clubes diferentes: %d, dos quais %d com emprestimo; no mesmo clube, %d com emprestimo" % (fora, emprestados, com_emprestimo))
    if ligados < 5000 or min(de_volta, iguais, na_lista) < 0.97 * ligados or len(bons) < 0.8 * ligados or not folga:
        erros.append("as pontas nao contam a mesma historia (%d ligados, %d de volta, %d iguais, %d na lista, %d bons)" % (ligados, de_volta, iguais, na_lista, len(bons)))
    if emprestados < 0.9 * fora:
        erros.append("o ponteiro de emprestimo so aparece em %d de %d" % (emprestados, fora))
    random.seed(9)
    amostra = random.sample(bons, min(120, len(bons)))
    r = perguntar(["pessoa:%d/ContractClub/UniqueId" % i for i, _ in amostra])
    pares = [(struct.unpack("<I", jogo.ler(clube + c["uid"], 4))[0], r.get("pessoa:%d/ContractClub/UniqueId" % i, "")) for i, clube in amostra]
    pares = [(x, int(y)) for x, y in pares if y.isdigit()]
    certos = sum(x == y for x, y in pares)
    provas.append("Clube do contrato: %d de %d iguais ao que o jogo responde" % (certos, len(pares)))
    if len(pares) < 80 or certos != len(pares):
        erros.append(provas[-1])
    meu = [t for t in times if um(clubes[t]) == tipo_clube and um(um(clubes[t] + TIMES)) == t]
    provas.append("Times principais com elenco: %d" % len(meu))
    if len(meu) < 100:
        erros.append(provas[-1])

    if not erros:
        (saida / "mapa-transferencia.json").write_text(json.dumps(
            {"build": c["build"], "tipo_time": inst["tipo_time"], "objeto": OBJETO, "time": TIME, "contrato": CONTRATO,
             "emprestimo": EMPRESTIMO, "jogador_no_contrato": JOGADOR_NO_CONTRATO, "time_no_contrato": TIME_NO_CONTRATO,
             "itens": [hex(m - b) for m in especies], "outro_time_no_contrato": OUTRO_TIME, "clube_do_time": CLUBE_DO_TIME, "lista": LISTA, "times": TIMES},
            indent=1) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-transferencia.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
