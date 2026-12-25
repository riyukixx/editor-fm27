#!/usr/bin/env python3
"""Acha os garotos da proxima fornada da base, que o jogo cria semanas antes de eles chegarem. So le.

Uso: python -I _tools/mapear_fornada.py PASTA_DE_SAIDA
Com o FM aberto, o mod instalado e um save em que falte pouco para a fornada: umas tres semanas, com o relatorio da base ja
na tela do clube. Antes disso o jogo ainda nao criou ninguem e esta checagem nao fecha. Leva cerca de 25 segundos.
Le mapa-extra.json, mapa-clube.json e mapa-transferencia.json da PASTA_DE_SAIDA e escreve mapa-fornada.json e check-fornada.md.

Como acha: cada garoto e um registro de TAMANHO bytes. O comeco dele (tipo, posicoes e atributos) e igual ao pedaco que
todo jogador comum tem dentro do objeto dele, na mesma ordem, entao os lugares saem do mapa-extra.json. O tipo sai de um
jogador do seu elenco. A prova: os registros do seu clube tem de ter data, altura, CA, PA, UID e atributos possiveis,
nome e pais legiveis, e cada frase do relatorio que diz que nao vem ninguem numa posicao tem de ser verdade.
"""
import json
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import Jogo, perguntar  # noqa: E402

CLUBE = "jogo/GameCurrentManagerClubTeam/Club"
PREVIA = CLUBE + "/YouthCandidatesPreview/YouthIntakePositionPreviews|YouthIntakeGrade,Position"
TAMANHO, FIM_DOS_ATRIBUTOS = 272, 77
CAMPOS = {"nascimento": 240, "altura": 244, "uid": 248, "ca": 254, "pa": 256, "time": 112, "nacao": 176, "cidade": 192,
          "primeiro": 200, "sobrenome": 208, "conhecido": 216, "nome_do_lugar": 24}
# O bit de cada posicao nas mascaras do jogo.
BITS = {"PosGK": 0, "PosDR": 2, "PosDL": 3, "PosDC": 4, "PosWBR": 5, "PosWBL": 6, "PosDM": 7, "PosMR": 8, "PosML": 9,
        "PosMC": 10, "PosAMR": 11, "PosAML": 12, "PosAMC": 13, "PosST": 14}


def main():
    if len(sys.argv) != 2 or sys.argv[1] in ("-h", "--help"):
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    ler_mapa = lambda n: json.loads((saida / n).read_text(encoding="utf-8-sig"))
    extra, clube, transf = ler_mapa("mapa-extra.json"), ler_mapa("mapa-clube.json"), ler_mapa("mapa-transferencia.json")
    do_uid = 8 - extra["posicoes"]["PosGK"]   # a primeira posicao vem logo depois do tipo
    j = Jogo()
    q = lambda a: struct.unpack("<Q", j.ler(a, 8) or bytes(8))[0]
    erros, provas = [], []

    r = perguntar([CLUBE + "/UniqueId", CLUBE + "/DaysUntilYouthIntake", PREVIA, "jogo/GameCurrentManagerClubTeam/Players|UniqueId"])
    inteiro = lambda t: int(t.split()[0])
    meu = inteiro(r[CLUBE + "/UniqueId"])
    uids = [inteiro(v) & 0xFFFFFFFF for p, v in r.items() if p.endswith("/UniqueId") and "#" in p]

    # O tipo: o ponteiro que fica nesse lugar em todos os jogadores do elenco.
    tipos = {}
    for u in uids[:2]:
        for a in j.varrer(struct.pack("<I", u), 4):
            t = q(a - do_uid) - j.base
            if 0 < t < j.tamanho:
                tipos[t] = tipos.get(t, 0) + 1
    tipo = max(tipos, key=tipos.get) if tipos else 0
    if tipos.get(tipo, 0) < 2:
        erros.append("o tipo do registro nao saiu dos jogadores do elenco")
    provas.append("Tipo: igual em %d dos 2 jogadores do elenco lidos" % tipos.get(tipo, 0))

    def texto(objeto, desvio=0):
        p = q(objeto + desvio) if 0x10000 < objeto < 0x7FFFFFFFFFFF else 0
        b = j.ler(p, 132) if 0x10000 < p < 0x7FFFFFFFFFFF else b""
        n = struct.unpack_from("<i", b)[0] if len(b) > 4 else 0
        return b[4:4 + n].decode("utf-8", "replace").strip() if 0 < n <= 128 else ""

    meus, outros, ruins = [], 0, 0
    for a in j.varrer(struct.pack("<Q", j.base + tipo), 8) if tipo else []:
        b = j.ler(a, TAMANHO)
        if len(b) < TAMANHO:
            continue
        dia, ano = struct.unpack_from("<HH", b, CAMPOS["nascimento"])
        uid, (ca, pa) = struct.unpack_from("<I", b, CAMPOS["uid"])[0], struct.unpack_from("<HH", b, CAMPOS["ca"])
        time = struct.unpack_from("<Q", b, CAMPOS["time"])[0]
        if not (1 <= dia <= 366 and 1990 <= ano < 2200 and 120 <= b[CAMPOS["altura"]] <= 230 and 1 <= ca <= pa <= 200 and uid):
            continue
        if not time or q(time) - j.base != int(transf["tipo_time"], 16):
            continue
        dono = struct.unpack("<i", j.ler(q(time + transf["clube_do_time"]) + clube["uid"], 4) or b"\xff" * 4)[0]
        if dono != meu:
            outros += 1
            continue
        p = lambda c: struct.unpack_from("<Q", b, CAMPOS[c])[0]
        nome = texto(p("conhecido")) or (texto(p("primeiro")) + " " + texto(p("sobrenome"))).strip()
        certo = all(1 <= v <= 20 for v in b[8:23]) and all(1 <= v <= 100 for v in b[23:FIM_DOS_ATRIBUTOS]) and nome and texto(p("nacao"), CAMPOS["nome_do_lugar"])
        ruins += not certo
        meus.append((uid, sum(1 << BITS[n] for n, o in extra["posicoes"].items() if b[o + do_uid] == 20)))
    provas.append("Garotos do seu clube: %d, com data, altura, CA, PA, atributos, nome e pais possiveis em %d (e %d de outros clubes)" % (len(meus), len(meus) - ruins, outros))
    if len(meus) < 5:
        erros.append("so %d garotos do seu clube; o jogo cria a fornada umas semanas antes de ela chegar (faltam %s dias)" % (len(meus), r.get(CLUBE + "/DaysUntilYouthIntake")))
    if ruins or len({u for u, _ in meus}) != len(meus):
        erros.append("registro com valor impossivel ou UID repetido")

    # O relatorio do jogo: nota -1 quer dizer que nao vem ninguem naquela posicao; as outras, que vem.
    # Ele conta so a posicao principal de cada um, a que vale 20.
    batem = frases = 0
    for i in range(20):
        nota, mascara = r.get(PREVIA + "#%d/YouthIntakeGrade" % i), r.get(PREVIA + "#%d/Position" % i)
        if nota is None or mascara is None:
            continue
        frases += 1
        batem += any(m & inteiro(mascara) for _, m in meus) == (inteiro(nota) > 0)
    provas.append("Relatorio do jogo: %d de %d posicoes batem com os garotos lidos" % (batem, frases))
    if frases < 5 or batem < frases:
        erros.append("os garotos nao batem com o relatorio da base")

    if not erros:
        mapa = {"build": extra["build"], "tipo": "0x%x" % tipo, "tamanho": TAMANHO, "do_uid": do_uid, "fim_dos_atributos": FIM_DOS_ATRIBUTOS}
        (saida / "mapa-fornada.json").write_text(json.dumps(dict(mapa, **CAMPOS), indent=1), encoding="utf-8")
    linhas = ["pass" if not erros else "fail: " + "; ".join(erros), "", "# Checagem do mapa da fornada", ""] + ["- " + p for p in provas]
    (saida / "check-fornada.md").write_text("\n".join(linhas) + "\n", encoding="utf-8")
    print("\n".join(linhas))
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())