#!/usr/bin/env python3
"""Confere na memoria do FM os detalhes do contrato: premio de lealdade, camisa, tempo de jogo, felicidade, bonus e clausulas. So le.

Uso: py -3.12 -I _tools/mapear_contrato.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube recem-carregado, sem edicao, e o mod instalado. Leva cerca de 40 segundos.
Le mapa.json, mapa-extra.json e mapa-transferencia.json da PASTA_DE_SAIDA e escreve mapa-contrato.json e check-contrato.md.

O contrato guarda uma lista de bonus e clausulas. Cada item tem 8 bytes: um valor em libras (ou -1), um extra (percentual, numero
de jogos, ou os dias ate a clausula vencer) e o tipo. Para cada tipo o jogo tem uma propriedade com o numero exato: a prova e
comparar as duas em centenas de jogadores. Os nomes dos tipos saem do proprio jogo.
"""
import collections
import json
import random
import re
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from mapear_estadio import EXISTE, Jogo, pelo_canal  # noqa: E402

CAMPOS = {"Lealdade": 56, "EntrouDia": 76, "EntrouAno": 78, "Tempo": 84, "TempoAntes": 85, "Felicidade": 90, "Satisfacao": 92,
          "Camisa": 93, "TempoFuturo": 184, "AnoDoFuturo": 188}
SALARIO, LISTA, TAMANHO = 32, 104, 200
# Tipo -> (forma, propriedade do numero principal, propriedade do segundo numero).
# dinheiro: so o valor. porcento, jogos e anos: so o extra. valor+N: os dois.
ITENS = {
    0: ("dinheiro", "MinimumFeeReleaseClauseValue", ""), 1: ("dinheiro", "RelegationMinimumFeeReleaseClauseValue", ""),
    2: ("dinheiro", "NonPromotionMinimumFeeReleaseClauseValue", ""), 3: ("porcento", "YearlyWageIncrease", ""),
    4: ("porcento", "PromotionWageIncrease", ""), 5: ("porcento", "RelegationWageDecrease", ""),
    8: ("porcento", "SellingOnFeePercentage", ""), 10: ("valor+gols", "SeasonalLandmarkGoalsBonus", "SeasonalLandmarkGoalsBonusNumber"),
    11: ("jogos", "Automatic1YearExtensionNumberLeagueGames", ""),
    13: ("valor+jogos", "WeeklyWageAfterLeagueGames", "WeeklyWageAfterLeagueGamesNumberGames"),
    14: ("porcento", "TopDivisionPromotionWageIncrease", ""), 15: ("porcento", "TopDivisionRelegationWageDecrease", ""),
    16: ("dinheiro", "ForeignMinimumFeeReleaseClauseValue", ""), 18: ("dinheiro", "DomesticMinimumFeeReleaseClauseValue", ""),
    19: ("valor+jogos", "WeeklyWageAfterInternationals", "WeeklyWageAfterInternationalsNumberGames"),
    22: ("anos", "AutomaticContractExtentionOptionForClub", ""), 25: ("jogos", "Automatic1YearExtentionNumberLeagueGamesPromotion", ""),
    26: ("jogos", "Automatic1YearExtensionNumberLeagueGamesAvoidRelegation", ""),
    27: ("dinheiro", "MajorContinentalCompetitionMinimumFeeReleaseClauseValue", ""), 32: ("dinheiro", "AppearanceBonus", ""),
    33: ("dinheiro", "GoalBonus", ""), 34: ("dinheiro", "CleanSheetBonus", ""), 37: ("dinheiro", "InternationalCapBonus", ""),
    38: ("dinheiro", "UnusedSubBonus", ""), 39: ("dinheiro", "AssistBonus", ""),
    40: ("valor+assistencias", "SeasonalLandmarkAssistsBonus", "SeasonalLandmarkAssistsBonusNumber"),
    41: ("valor+gols e assistencias", "SeasonalLandmarkGoalsAndAssistsBonus", "SeasonalLandmarkGoalsAndAssistsBonusNumber")}
# O jogo mostra estes na lista de bonus, junto com os premios por titulo, que ficam em outro lugar; os outros, na de clausulas.
# Cada lista vem na ordem da memoria.
BONUS = {32, 33, 34, 37, 38, 39}
# O mapa guarda os nomes em portugues, seja qual for a lingua do FM, e o app traduz (app/tela/ingles.js). Tipo novo fica com o nome que o jogo mostrar.
EM_PORTUGUES = {
    0: "Cláusula de Rescisão",
    1: "Cláusula de Dispensa por Despromoção",
    2: "Cláusula de Dispensa por Falhar Promoção",
    3: "Aumento Salarial Anual",
    4: "Aumento salarial por promoção",
    5: "Redução salarial por despromoção",
    8: "Percentagem de Comissão de Venda",
    10: "Prémio de Golo após atingir Marca na Época",
    11: "Extensão de 1 Ano Após Jogos na Liga (Última Época)",
    13: "Salário após alcançar os jogos da liga de clube",
    14: "Aumento salarial por subida à Divisão de Topo",
    15: "Redução salarial por descida da Divisão de Topo",
    16: "Cláusula de Rescisão (Clubes Estrangeiros)",
    18: "Cláusula de Rescisão (Clubes Nacionais)",
    19: "Salário Após Internacionalizações",
    22: "Opção de Extensão de Contrato pelo Clube",
    25: "Extensão de 1 Ano Após Jogos na Liga (Promovido Última Época)",
    26: "Extensão de 1 Ano Após Jogos na Liga (Evitou Descida na Última Época)",
    27: "Cláusula de Rescisão (Clubes na UEFA Champions League)",
    30: "Cláusula Rescisão Por Lesão",
    32: "Bónus por Presença",
    33: "Bónus por Golo marcado",
    34: "Jogo sem sofrer Golos",
    37: "Prémio Por Internacionalização",
    38: "Bónus de Suplente Não Utilizado",
    39: "Prémio por assistências",
    40: "Bónus de Época Por Assistências",
    41: "Bónus de Época Combinado de Golos e Assistências",
    55: "Cláusula de Rescisão Activa de Descida",
    56: "Cláusula de Rescisão por Falhar Promoção Activa",
}
TEMPOS = {
    1: "Estrela",
    2: "Jogador Importante",
    3: "Titular Regular",
    4: "Jogador de Plantel",
    5: "Arma Secreta",
    7: "Jogador Secundário",
    9: "Reserva de Emergência",
    10: "Promessa em Ascensão",
    11: "Promessa de Futuro",
    13: "Jogador Jovem",
    14: "Titular do Equipa B",
    15: "Guarda-redes Titular",
    16: "Guarda-redes de Taças",
    17: "Guarda-redes de Taças Nacionais",
    20: "Guarda-redes Suplente",
    22: "Jogador Excedentário",
}
POR_TIPO, MINIMO, NADA = 14, 8, 0xFFFF


def pedir(linhas):
    r = {}
    for i in range(0, len(linhas), 1500):
        parte = pelo_canal(linhas[i:i + 1500], 20)
        if parte is None:
            raise RuntimeError("o mod nao respondeu; o FM esta aberto com o save carregado, e o app fechado?")
        r.update(parte)
    return r

def inteiro(t):
    return int(float(t)) if t and re.fullmatch(r"-?\d+(\.\d+)?", t) else None


def contratos(jogo, mapa, extra, liga):
    """{indice: (bytes do contrato, itens, endereco da lista, se esta emprestado)} de quem e jogador e cujo contrato aponta de volta."""
    hexa = lambda v: int(v, 16) if isinstance(v, str) else v
    tipo, r = struct.pack("<Q", jogo.base + hexa(extra["contrato"]["tipo"])), {}
    for o in jogo.varrer(struct.pack("<Q", jogo.base + hexa(mapa["tipo_no_modulo"])), 8):
        x = jogo.ler(o + 8, liga["emprestimo"])
        if len(x) < liga["emprestimo"]:
            continue
        indice, uid = struct.unpack_from("<iI", x)
        (c,) = struct.unpack_from("<Q", x, liga["contrato"] - 8)
        b = jogo.ler(c, TAMANHO) if uid and indice in EXISTE and c else b""
        if len(b) < TAMANHO or b[:8] != tipo or struct.unpack_from("<Q", b, liga["jogador_no_contrato"])[0] != o:
            continue
        ini, fim, cabe = struct.unpack_from("<3Q", b, LISTA)
        n = fim - ini
        if n % 8 or n > 400 or cabe < fim or (ini == 0) != (n == 0):
            r[indice] = None
            continue
        v = jogo.ler(ini, n) if n else b""
        r[indice] = (b, [struct.unpack_from("<iHH", v, k) for k in range(0, n, 8)], ini, struct.unpack_from("<Q", x, liga["emprestimo"] - 8)[0] != 0)
    return r


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida, erros, provas = Path(sys.argv[1]), [], []
    ler = lambda n: json.loads((saida / n).read_text(encoding="utf-8-sig"))
    mapa, extra, liga = ler("mapa.json"), ler("mapa-extra.json"), ler("mapa-transferencia.json")
    todos = contratos(Jogo(), mapa, extra, liga)
    quebrados = sum(v is None for v in todos.values())
    todos = {i: v for i, v in todos.items() if v}
    provas.append("%d jogadores com contrato, %d com a lista de bonus e clausulas fora do formato" % (len(todos) + quebrados, quebrados))
    if len(todos) < 5000 or quebrados:
        erros.append(provas[-1])

    # As listas de 5 e de 6 itens ocupam blocos do mesmo tamanho, de 16 em 16 bytes: quem tem numero impar tem uma vaga.
    lugares = sorted((v[2], len(v[1])) for v in todos.values() if v[1])
    colados = collections.Counter()
    for (a, n), (z, m) in zip(lugares, lugares[1:]):
        if (n + 1) // 2 == (m + 1) // 2 and z - a == (n + 1) // 2 * 16:
            colados[(n + m) % 2] += 1   # 1: um par e um impar, vizinhos no mesmo bloco
    tortos = sum(a % 16 != 0 for a, _ in lugares)
    provas.append("Listas com numero par e impar de itens vizinhas nos mesmos blocos: %d; fora da conta de 16 bytes: %d" % (colados[1], tortos))
    vaga = colados[1] >= 200 and not tortos

    fmt = {"Lealdade": "<i", "Felicidade": "<b", "Satisfacao": "<b", "AnoDoFuturo": "<H", "EntrouDia": "<H", "EntrouAno": "<H"}
    campo = lambda i, c: struct.unpack_from(fmt.get(c, "<B"), todos[i][0], CAMPOS[c])[0]
    random.seed(12)
    por_salario = sorted(todos, key=lambda i: -struct.unpack_from("<i", todos[i][0], SALARIO)[0])
    amostra = set(por_salario[:120])
    quem = collections.defaultdict(list)
    for i in por_salario:
        for t in {x[2] for x in todos[i][1]}:
            quem[t].append(i)
    for t in quem:
        amostra.update(quem[t][:POR_TIPO])
    for t in {campo(i, "Tempo") for i in todos}:
        l = [i for i in por_salario if campo(i, "Tempo") == t]
        amostra.update(l[:25])
    elenco = [int(v[7:]) for v in pedir(["jogo/GameCurrentManagerClubTeam/Players"]).values() if v.startswith("pessoa:")]
    elenco = [i for i in elenco if i in todos]
    amostra = {i: None for i in sorted(amostra | set(elenco))}
    usa = sorted({p for _, p, q in ITENS.values()} | {q for _, p, q in ITENS.values() if q})
    J = lambda i, s: "pessoa:%d/%s" % (i, s)
    C = lambda i, s: J(i, "FullContract/" + s)
    base = ["AgreedPlayingTime/SortValue", "AgreedPlayingTime/DisplayValue", "FutureAgreedPlayingTime/SortValue", "LoyaltyBonus/SortValue"]
    r = pedir([C(i, s) for i in amostra for s in base] + [J(i, s) for i in amostra for s in ("SquadNumber", "HierarchyOverallHappinessLevel")])
    # Os bonus e as clausulas o jogo responde exatos ate de quem nao foi observado; o salario, nao.
    r.update(pedir([C(i, p + "/SortValue") for i in amostra for p in usa]))
    provas.append("%d jogadores perguntados" % len(amostra))

    # ---------- bonus e clausulas ----------
    provados = {}
    for t, (forma, p, q) in ITENS.items():
        certos = total = 0
        for i in amostra:
            meus = [x for x in todos[i][1] if x[2] == t]
            v, n = inteiro(r.get(C(i, p + "/SortValue"))), inteiro(r.get(C(i, q + "/SortValue"))) if q else None
            if v is None:
                continue
            if not meus:
                erros += ["%s responde %d em %d, que nao tem o tipo %d" % (p, v, i, t)] if v and p != "MajorContinentalCompetitionMinimumFeeReleaseClauseValue" else []
                continue
            total += 1
            certos += any((x[0] if forma == "dinheiro" or q else x[1]) == v and (not q or x[1] == n) for x in meus)
        if total and certos == total and total >= MINIMO:
            provados[t] = total
        elif total and certos != total:
            erros.append("tipo %d: %d de %d iguais a %s" % (t, certos, total, p))
    provas.append("Bonus e clausulas iguais a propriedade do jogo: %s" % ", ".join("tipo %d %d de %d" % (t, n, n) for t, n in sorted(provados.items())))
    if len(provados) < 20:
        erros.append("so %d tipos de bonus e clausula provados" % len(provados))

    # ---------- os nomes ----------
    detalhe = "|AddOnNameString"
    l = pedir([C(i, s + "/List" + detalhe) for t in quem for i in [x for x in quem[t] if x in amostra] for s in ("ContractBonuses", "ContractClauses")])
    achados, donos = collections.defaultdict(collections.Counter), collections.defaultdict(list)
    lista = lambda i, s: [v for _, v in sorted((int(re.search(r"#(\d+)/", a).group(1)), v) for a, v in l.items() if a.startswith(C(i, s + "/List") + "#") and a.endswith("NameString"))]
    for i in amostra:
        bonus, clausulas = lista(i, "ContractBonuses"), lista(i, "ContractClauses")
        if campo(i, "Lealdade") and bonus:
            bonus = bonus[1:]
        na = [x[2] for x in todos[i][1]]
        for n in clausulas:
            donos[n].append(set(na))
        for tipos, nomes in (([t for t in na if t in BONUS], bonus), ([t for t in na if t not in BONUS], clausulas)):
            if len(tipos) == len(nomes):
                for t, n in zip(tipos, nomes):
                    achados[t][n] += 1
    nomes, confusos = {}, []
    # Dos tipos sem propriedade para conferir fica so o nome: o editor mostra e nao mexe.
    for t in set(provados) | (set(quem) - set(ITENS)):
        if achados[t] and achados[t].most_common(1)[0][1] >= 0.9 * sum(achados[t].values()):
            nomes[t] = achados[t].most_common(1)[0][0]
        elif t in provados and achados[t]:
            confusos.append("%d %s" % (t, dict(achados[t])))
    # De quem foi pouco observado o jogo mostra so uma parte das clausulas. O nome que sobrou e do tipo que todos os donos dele tem.
    for t in set(provados) - set(nomes) - BONUS:
        sobra = [n for n, d in donos.items() if n not in nomes.values() and len(d) >= 3 and all(t in x for x in d) and sum(all(k in x for x in d) for k in set(provados) - set(nomes)) == 1]
        if len(sobra) == 1:
            nomes[t] = sobra[0]
    if len(set(nomes.values())) != len(nomes):
        erros.append("dois tipos com o mesmo nome")
    if confusos:
        erros.append("nomes que nao fecham: " + "; ".join(confusos))
    provas.append("Nomes vistos no jogo: %d tipos (%s)" % (len(nomes), ", ".join("%d %s" % (t, nomes[t]) for t in sorted(nomes))))

    # ---------- tempo de jogo ----------
    ordem = collections.defaultdict(collections.Counter)
    for i in amostra:
        v = inteiro(r.get(C(i, "AgreedPlayingTime/SortValue")))
        if v is not None and v > 2:   # 1: nao observado; 2: emprestado
            ordem[campo(i, "Tempo")][(v, r.get(C(i, "AgreedPlayingTime/DisplayValue"), ""))] += 1
    tempos, fora = {}, 0
    for t, c in ordem.items():
        (v, nome), n = c.most_common(1)[0]
        soma = sum(k for (x, _), k in c.items() if x == v)
        fora += sum(c.values()) - soma
        if n >= 2 and nome:
            tempos[t] = (v, nome)
    provas.append("Tempo de jogo: %d codigos (%s); fora do codigo: %d" % (len(tempos), ", ".join("%d %s" % (t, tempos[t][1]) for t in sorted(tempos)), fora))
    if len(tempos) < 14 or fora > 3 or len({v for v, _ in tempos.values()}) != len(tempos):
        erros.append(provas[-1])
    futuros = [(i, inteiro(r.get(C(i, "FutureAgreedPlayingTime/SortValue")))) for i in amostra]
    futuros = [(i, v) for i, v in futuros if v and not todos[i][3]]
    # Sao quatro temporadas seguidas a partir do ano; o jogo mostra a primeira que ainda nao comecou. Quase sempre e a primeira da lista.
    daqui = lambda i: [tempos[t][0] for t in todos[i][0][CAMPOS["TempoFuturo"]:CAMPOS["TempoFuturo"] + 4] if t in tempos]
    bons = sum(v in daqui(i) for i, v in futuros)
    provas.append("Tempo de jogo futuro: %d de %d estao nas quatro temporadas; %d na primeira" % (bons, len(futuros), sum(v == (daqui(i) or [0])[0] for i, v in futuros)))
    if len(futuros) < 5 or bons != len(futuros):
        erros.append(provas[-1])

    # ---------- camisa, felicidade e lealdade ----------
    no_elenco, nossos = [i for i in elenco if not todos[i][3]], [i for i in amostra if not todos[i][3]]
    for nome, c, s, minimo, onde in (("Camisa", "Camisa", "SquadNumber", 100, nossos), ("Felicidade", "Felicidade", "HierarchyOverallHappinessLevel", 10, no_elenco)):
        pares = [(campo(i, c), inteiro(r.get(J(i, s)))) for i in onde]
        pares = [(a, b) for a, b in pares if b is not None and (c != "Camisa" or b > 0)]
        certos = sum(a == b for a, b in pares)
        if c == "Felicidade" and certos != len(pares):
            # O jogo refaz este numero as vezes, e a memoria foi lida antes da resposta dele: le e pergunta de novo.
            r.update(pedir([J(i, s) for i in onde]))
            agora = contratos(Jogo(), mapa, extra, liga)
            pares = [(struct.unpack_from("<b", agora[i][0], CAMPOS[c])[0], inteiro(r.get(J(i, s)))) for i in onde if agora.get(i)]
            pares = [(a, b) for a, b in pares if b is not None]
            certos = sum(a == b for a, b in pares)
        provas.append("%s: %d de %d iguais" % (nome, certos, len(pares)))
        if len(pares) < minimo or certos < 0.97 * len(pares) or (c == "Felicidade" and certos != len(pares)):
            erros.append(provas[-1])
    pares = [(campo(i, "Lealdade"), inteiro(r.get(C(i, "LoyaltyBonus/SortValue")))) for i in amostra]
    pares = [(a, b) for a, b in pares if b is not None and (a or b)]
    certos = sum(bool(a and b % a == 0) for a, b in pares)
    provas.append("Premio de lealdade: em %d de %d o total que o jogo mostra e o valor semanal vezes um numero inteiro de semanas" % (certos, len(pares)))
    if len(pares) < 30 or certos < 0.97 * len(pares):
        erros.append(provas[-1])
    # A satisfacao com o tempo de jogo o jogo nao diz em numero. Ela tem de ser alta em quem joga mais que o combinado e cair em quem joga menos.
    alvo = random.sample([i for i in por_salario[:12000] if campo(i, "Tempo") in (1, 2, 3, 4) and not todos[i][3]], 900)
    real, grupos = pedir([C(i, "ActualPlayingTime/SortValue") for i in alvo]), collections.defaultdict(list)
    for i in alvo:
        v = inteiro(real.get(C(i, "ActualPlayingTime/SortValue")))
        if v is not None and campo(i, "Tempo") in tempos:
            d = v - tempos[campo(i, "Tempo")][0]
            grupos["mais" if d > 0 else "o combinado" if d == 0 else "menos" if d < -2 else "um pouco menos"].append(campo(i, "Satisfacao"))
    medias = [sum(grupos[g]) / max(1, len(grupos[g])) for g in ("mais", "o combinado", "um pouco menos", "menos")]
    provas.append("Satisfacao media de quem joga mais que o combinado, o combinado, um pouco menos e menos: %s" % ", ".join("%.0f" % x for x in medias))
    if min(len(grupos[g]) for g in ("mais", "o combinado", "um pouco menos", "menos")) < 25 or medias != sorted(medias, reverse=True) or medias[0] - medias[3] < 60:
        erros.append(provas[-1])

    if not erros:
        itens = ["%d|%s|%s|%s|%s" % (t, *(ITENS[t] if t in provados else ("fixo", "", "")), EM_PORTUGUES.get(t, nomes[t])) for t in sorted(nomes)]
        (saida / "mapa-contrato.json").write_text(json.dumps(
            {"build": mapa["build"], "campos": CAMPOS, "lista": LISTA, "vaga": vaga, "itens": itens,
             "tempos": ["%d|%d|%s" % (t, tempos[t][0], TEMPOS.get(t, tempos[t][1])) for t in sorted(tempos)]}, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros[:8])
    (saida / "check-contrato.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
