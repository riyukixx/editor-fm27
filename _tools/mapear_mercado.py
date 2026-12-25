#!/usr/bin/env python3
"""Confere na memoria do FM o sexo, o valor, o preco pedido, a situacao de transferencia e de emprestimo, o comeco do contrato e os premios. So le.

Uso: py -3.12 -I _tools/mapear_mercado.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube recem-carregado, sem edicao, e o mod instalado. Leva cerca de 40 segundos.
Le mapa.json, mapa-extra.json, mapa-transferencia.json, mapa-veteranos.json e mapa-contrato.json da PASTA_DE_SAIDA e escreve
mapa-mercado.json e check-mercado.md.

A situacao e um byte do contrato em que cada bit e uma chave: 1 e 8, a venda (pelo clube ou a pedido dele); 2, para emprestimo; 64,
fora de emprestimo. Os premios ficam em duas listas: a dos titulos (32 bytes por item, o valor no 24) e a dos trofeus individuais (16
bytes por item, o valor no 8). O jogo diz os nomes deles na mesma ordem, depois dos bonus que ja estao no mapa-contrato.
"""
import collections
import json
import random
import re
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_contrato import BONUS, LISTA, inteiro, pedir  # noqa: E402
from mapear_estadio import EXISTE, Jogo  # noqa: E402

SEXO, BIT_MULHER = 13, 4            # a partir do uid
VALOR, PRECO, FORA = -96, -92, 300000000   # a partir do uid; antes do ponteiro de tipo, entao recuam no veterano
CONTRATO = {"Situacao": 87, "Lista": 80, "MotivoLista": 88, "MotivoEmprestimo": 89, "DataInicio": 68}
TITULOS, TROFEUS, TAMANHO = 128, 152, 200
NA_VENDA, EMPRESTA, NAO_EMPRESTA = 9, 2, 64


def todos_os_jogadores(jogo, mapa, extra, veteranos):
    """{indice: (memoria a partir do uid, veterano, valor, preco, bytes do contrato ou b"")}."""
    hexa = lambda v: int(v, 16) if isinstance(v, str) else v
    r, do_uid = {}, mapa["distancia_do_tipo"]
    contrato = struct.pack("<Q", jogo.base + hexa(extra["contrato"]["tipo"]))
    for tipo, recuo in ((mapa["tipo_no_modulo"], 0), (veteranos["tipo_veterano"], veteranos["recuo"])):
        for o in jogo.varrer(struct.pack("<Q", jogo.base + hexa(tipo)), 8):
            uid = o + do_uid
            b, a = jogo.ler(uid - 4, 180), jogo.ler(uid + VALOR - recuo, 8)
            if len(b) < 180 or len(a) < 8:
                continue
            indice, u = struct.unpack_from("<iI", b)
            if not u or indice not in EXISTE:
                continue
            (c,) = struct.unpack_from("<Q", b, 4 + extra["contrato"]["Ponteiro"])
            d = jogo.ler(c, TAMANHO) if c else b""
            r[indice] = (b[4:], recuo != 0, *struct.unpack("<2i", a), d if len(d) == TAMANHO and d[:8] == contrato else b"")
    return r


def data(texto):
    n = re.search(r"Data1 = (\d+)", texto or "")
    return (int(n.group(1)) >> 17, int(n.group(1)) >> 8 & 511) if n else None


def quantia(texto):
    """O numero que o jogo escreve: "1,7M €" vira 1700000 e "825m €" vira 825000."""
    m = re.match(r"\D*([\d.,]+)\s*([mMkKbB]?)", texto or "")
    if not m:
        return None
    return float(m.group(1).replace(",", ".")) * {"": 1, "m": 1e3, "k": 1e3, "M": 1e6, "K": 1e3, "b": 1e9, "B": 1e9}[m.group(2)]


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida, erros, provas = Path(sys.argv[1]), [], []
    ler = lambda n: json.loads((saida / n).read_text(encoding="utf-8-sig"))
    mapa, jogo = ler("mapa.json"), Jogo()
    todos = todos_os_jogadores(jogo, mapa, ler("mapa-extra.json"), ler("mapa-veteranos.json"))
    com = [i for i, x in todos.items() if x[4]]
    provas.append("%d jogadores, %d com contrato, %d veteranos" % (len(todos), len(com), sum(x[1] for x in todos.values())))
    if len(com) < 5000:
        erros.append(provas[-1])
    J = lambda i, s: "pessoa:%d/%s" % (i, s)
    campo = lambda i, c, f="<B": struct.unpack_from(f, todos[i][4], CONTRATO[c])[0]
    mulher = lambda i: todos[i][0][SEXO] >> BIT_MULHER & 1 == 1
    random.seed(8)
    elenco = [int(v[7:]) for v in pedir(["jogo/GameCurrentManagerClubTeam/Players"]).values() if v.startswith("pessoa:")]
    elenco = [i for i in elenco if i in todos and todos[i][4]]

    # ---------- sexo ----------
    elas, eles = [i for i in todos if mulher(i)], [i for i in todos if not mulher(i)]
    alvo = random.sample(elas, min(300, len(elas))) + random.sample(eles, 700) + random.sample([i for i in todos if todos[i][1]], min(200, sum(x[1] for x in todos.values())))
    r = pedir([J(i, "IsPersonFemale") for i in alvo])
    certos = sum((r.get(J(i, "IsPersonFemale"), "").lower() == "true") == mulher(i) for i in alvo)
    provas.append("Sexo: %d de %d iguais (%d mulheres e %d homens no save)" % (certos, len(alvo), len(elas), len(eles)))
    if certos != len(alvo) or (elas and len(elas) < 50):
        erros.append(provas[-1])

    # ---------- situacao de transferencia e de emprestimo ----------
    grupos = collections.defaultdict(list)
    for i in com:
        grupos[campo(i, "Situacao")].append(i)
    alvo = sorted({i for g in grupos.values() for i in random.sample(g, min(60, len(g)))} | set(elenco))
    S = ("TransferStatusDetails/TransferStatusCategory", "LoanStatusDetails/TransferStatusCategory", "TransferValueRange/AskingPrice", "TransferValueRange/TransferValueRangeString")
    r = pedir([J(i, s) for i in alvo for s in S])
    ruins = [0, 0]
    for i in alvo:
        f = campo(i, "Situacao")
        espera = (0 if f & NA_VENDA else 2, 0 if f & EMPRESTA else 1 if f & NAO_EMPRESTA else 2)
        for k in (0, 1):
            ruins[k] += inteiro(r.get(J(i, S[k]))) != espera[k]
    provas.append("Situacao, em %d jogadores e %d combinacoes: %d de transferencia e %d de emprestimo diferentes do jogo" % (len(alvo), len(grupos), *ruins))
    vistos = {b for g in grupos for b in (1, 2, 8, 64) if g & b}
    if ruins != [0, 0] or len(vistos) < 4 or len(alvo) < 200:
        erros.append(provas[-1])
    sem_data = struct.unpack("<I", struct.pack("<2H", 1, 1900))[0]
    fora = sum((campo(i, "Lista", "<I") != sem_data) != bool(campo(i, "Situacao") & NA_VENDA) for i in com)
    provas.append("Data em que foi posto a venda: so de quem esta a venda, com %d excecoes em %d" % (fora, len(com)))
    if fora > 0.0005 * len(com):
        erros.append(provas[-1])

    # ---------- valor e preco pedido ----------
    venda = [i for i in alvo if campo(i, "Situacao") & NA_VENDA and i not in elenco and inteiro(r.get(J(i, S[2]))) not in (None, -1)]
    certos = sum(inteiro(r[J(i, S[2])]) == todos[i][2] for i in venda)
    provas.append("Valor: %d de %d a venda pelo valor que esta na memoria" % (certos, len(venda)))
    if len(venda) < 40 or certos < 0.95 * len(venda):
        erros.append(provas[-1])
    nao = random.sample([i for i in com if todos[i][2] == FORA], 60) + random.sample([i for i in com if 0 < todos[i][2] < FORA], 200)
    q = pedir([J(i, S[3]) for i in nao])
    textos = {i: q.get(J(i, S[3]), "") for i in nao}
    sem = [i for i in nao if textos[i] and not re.search(r"\d", textos[i])]
    com_preco = sum(todos[i][2] == FORA for i in nao if re.search(r"\d", textos[i]))
    provas.append("Valor %d quer dizer que nao esta a venda: %d de 60 sem preco no jogo, e %d com preco" % (FORA, sum(todos[i][2] == FORA for i in sem), com_preco))
    if com_preco > 3:
        erros.append(provas[-1])
    nosso = [i for i in elenco if todos[i][3] != -1]
    certos = sum(inteiro(r.get(J(i, S[2]))) == todos[i][3] for i in nosso)
    provas.append("Preco pedido: %d de %d iguais no elenco" % (certos, len(nosso)))
    if len(nosso) < 3 or certos != len(nosso):
        erros.append(provas[-1])

    # ---------- comeco do contrato ----------
    por_salario = sorted(com, key=lambda i: -struct.unpack_from("<i", todos[i][4], 32)[0])
    alvo = sorted(set(random.sample(por_salario[:20000], 300)) | set(elenco))
    # A data de entrada no clube (76) nao entra: o jogo a responde de outro lugar, e mudar o contrato nao a muda.
    r = pedir([J(i, "FullContract/StartDate") for i in alvo])
    pares = [((campo(i, "DataInicio", "<I") >> 16, campo(i, "DataInicio", "<I") & 511), data(r.get(J(i, "FullContract/StartDate")))) for i in alvo]
    pares = [p for p in pares if p[1] and p[1][0] > 1900]
    certos = sum(a == b for a, b in pares)
    provas.append("Comeco do contrato: %d de %d iguais" % (certos, len(pares)))
    if len(pares) < 100 or certos < 0.97 * len(pares):
        erros.append(provas[-1])

    # ---------- premios ----------
    def lista(i, onde, passo, valor):
        if onde == TROFEUS:
            (p,) = struct.unpack_from("<Q", todos[i][4], onde)
            b = jogo.ler(p, 16) if p else b""
        else:
            b = todos[i][4][onde:onde + 16]
        if len(b) < 16:
            return []
        ini, fim = struct.unpack("<2Q", b)
        n = fim - ini
        if ini == 0 or n % passo or not 0 < n <= 40 * passo:
            return []
        v = jogo.ler(ini, n)
        return [struct.unpack_from("<i", v, k + valor)[0] for k in range(0, n, passo)] if len(v) == n else []

    tipo_do_titulo = lambda i: [struct.unpack_from("<H", jogo.ler(struct.unpack_from("<Q", todos[i][4], TITULOS)[0], 4096), k * 32 + 30)[0] for k in range(len(lista(i, TITULOS, 32, 24)))]
    alvo = list(dict.fromkeys(elenco + por_salario[:500]))
    B = "FullContract/ContractBonuses/List"
    r = pedir([J(i, B) + "|AddOnNameString,AddOnValueString" for i in alvo])
    certos = total = com_titulo = com_trofeu = 0
    valores, tipos = [], collections.Counter()
    for i in alvo:
        n = inteiro(r.get(J(i, B))) or 0
        titulos, trofeus = lista(i, TITULOS, 32, 24), lista(i, TROFEUS, 16, 8)
        if not n or not titulos + trofeus:
            continue
        ini, fim = struct.unpack_from("<2Q", todos[i][4], LISTA)
        fixos = [struct.unpack_from("<H", jogo.ler(ini, fim - ini), k + 6)[0] for k in range(0, fim - ini, 8)] if ini else []
        outros = (struct.unpack_from("<i", todos[i][4], 56)[0] > 0) + sum(t in BONUS for t in fixos)
        total += 1
        for t in tipo_do_titulo(i):
            tipos[t] += 1
        com_titulo += bool(titulos)
        com_trofeu += bool(trofeus)
        # Na ordem do jogo: a lealdade, os bonus fixos, os titulos e os trofeus.
        if n != outros + len(titulos) + len(trofeus):
            erros.append("premios de %d: o jogo mostra %d, e a memoria tem %d" % (i, n, outros + len(titulos) + len(trofeus)))
            continue
        valores += zip(titulos + trofeus, (r.get("%s#%d/AddOnValueString" % (J(i, B), k)) for k in range(outros, n)))
        certos += 1
    # Na lista o jogo arredonda (814 mil vira 825 mil): vale o cambio com folga de 6%.
    cambio = float(pedir(["moeda\t50"])["info:cambio"])
    iguais = sum(abs((quantia(t) or 0) - v * cambio) <= max(1, 0.06 * v * cambio) for v, t in valores)
    provas.append("Premios: em %d de %d a lista do jogo tem o tamanho da memoria (%d com titulos, %d com trofeus); %d de %d valores iguais, com o arredondamento do jogo; tipos dos titulos %s" % (certos, total, com_titulo, com_trofeu, iguais, len(valores), dict(tipos)))
    if total < 20 or com_titulo < 5 or com_trofeu < 5 or certos != total or iguais != len(valores):
        erros.append(provas[-1])

    if not erros:
        (saida / "mapa-mercado.json").write_text(json.dumps(
            {"build": mapa["build"], "sexo": SEXO, "bit_mulher": BIT_MULHER, "valor": VALOR, "preco": PRECO, "fora_de_venda": FORA,
             "contrato": CONTRATO, "titulos": TITULOS, "tamanho_do_titulo": 32, "valor_no_titulo": 24, "trofeus": TROFEUS, "tamanho_do_trofeu": 16, "valor_no_trofeu": 8}, indent=1) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros[:8])
    (saida / "check-mercado.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
