#!/usr/bin/env python3
"""Acha as posicoes em campo, os atributos ocultos e a personalidade no objeto do jogador.

Uso: python -I _tools/mapear_extras.py PASTA_DE_SAIDA
Com o FM aberto, o save carregado e o mod instalado (ele responde as perguntas). Leva cerca de 1 minuto.
Le mapa.json da PASTA_DE_SAIDA e escreve mapa-extra.json e check-extra.md. So le a memoria do jogo.

O jogo responde as posicoes, mas esconde os ocultos. As provas:
1. Posicoes: cada posicao tem de bater, sem nenhum erro, com as duas mascaras que o jogo responde.
2. Os atributos ficam numa ordem fixa (ORDEM). Os 36 ja mapeados e os 11 de goleiro, que o jogo mostra
   nos goleiros do seu time, tem de cair no lugar previsto.
3. Ocultos: para cada frase do relatorio do treinador (consistencia, jogos grandes, lesoes, jogo sujo),
   o lugar previsto tem de separar quem recebeu a frase melhor que qualquer outro byte do objeto.
   A versatilidade nao tem frase propria: vale por ser a unica vaga que sobra na ORDEM.
4. Pes: o pe preferido que o jogo responde tem de sair dos dois numeros previstos, sem nenhum erro.
5. Altura, condicao, ritmo e cansaco: iguais ao que o jogo mostra. A altura em jogadores de todo lado; o resto
   so no elenco, porque dos outros o jogo mostra um valor aproximado.
   A data de nascimento, em jogadores de todo lado, tem de ser a que o jogo responde, dia e ano.
6. Nomes: em 280 jogadores sorteados, o nome lido da memoria tem de ser igual ao que o jogo mostra. Em alguns
   paises o jogo poe o sobrenome na frente; as mesmas palavras nessa ordem tambem valem.
7. Contrato: no elenco inteiro, o tipo do objeto tem de ser um so, e o salario e a data do fim iguais aos do jogo.
8. Moral: o jogo nao responde. O lugar foi achado pelas cores da tela Plantel em 24/12/2026 (30 jogadores) e aqui so se
   confere que todos os jogadores tem de 1 a 20, com os 20 valores presentes. Num FM novo, compare de novo com a tela.
9. Lesao: em jogadores sorteados, a lista de lesoes so pode ter item em quem o jogo diz que esta lesionado, e a duracao
   minima nunca passa da maxima.
10. Personalidade: 8 numeros seguidos de 1 a 20, conferidos com o texto de personalidade do jogo.
"""
import json
import random
import re
import struct
import subprocess
import sys
import tempfile
import time
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(RAIZ / "_tools"))
from mapear_estadio import EXISTE, PASTA, Jogo, times_do_clube  # noqa: E402  (le a memoria do jogo)
UID = 400          # posicao do uid no registro do despejo
REGISTRO = 808

ORDEM = """Crossing Dribbling Finishing Heading LongShots Marking Movement Passing PenaltyTaking Tackling Vision
Handling AerialReach CommandOfArea Communication Kicking Throwing Anticipation Decisions OneOnOnes Positioning
Reflexes FirstTouch Technique PeEsquerdo PeDireito Flair Corners Teamwork WorkRate LongThrows Eccentricity
RushingOut TendencyToPunch Acceleration FreeKicks Strength Stamina Pace JumpingReach Leadership Dirtiness Balance
Bravery Consistency Aggression Agility ImportantMatches InjuryProneness Versatility NaturalFitness Determination
Composure Concentration""".split()
GOLEIRO = """Handling AerialReach CommandOfArea Communication Kicking Throwing OneOnOnes Reflexes Eccentricity
RushingOut TendencyToPunch""".split()
OCULTOS = ["Consistency", "ImportantMatches", "Versatility", "InjuryProneness", "Dirtiness"]
PERSONALIDADE = """Adaptability Ambition Loyalty Pressure Professionalism Sportsmanship Temperament
Controversy""".split()
# Bit da mascara do jogo -> posicao em campo.
BITS = {0: "PosGK", 2: "PosDR", 3: "PosDL", 4: "PosDC", 5: "PosWBR", 6: "PosWBL", 7: "PosDM", 8: "PosMR",
        9: "PosML", 10: "PosMC", 11: "PosAMR", 12: "PosAML", 13: "PosAMC", 14: "PosST"}
# Numero da frase no relatorio -> (oculto, sinal de quem recebe como elogio).
FRASES = {15: ("Consistency", 1), 14: ("ImportantMatches", 1), 16: ("InjuryProneness", -1), 25: ("Dirtiness", -1)}
# Dado fisico -> (lugar previsto, formato, propriedade do jogo, divisor).
MEDIDAS = {"Altura": (-102, "<B", "Height", 1), "Condicao": (-56, "<h", "Condition", 100),
           "Ritmo": (-60, "<h", "Sharpness", 100), "Cansaco": (-58, "<h", "Fatigue", 1)}
# Dia do ano (nos 9 bits de baixo) e ano em que nasceu, 16 bits cada.
NASCIMENTO = {"NascDia": 124, "NascAno": 126}
# Ponteiros para o nome, a partir do uid.
NOMES = {"Primeiro": 68, "Sobrenome": 76, "Conhecido": 84}
# O contrato: onde fica o ponteiro, a partir do uid, e os campos dentro dele.
CONTRATO = {"Ponteiro": 156, "Salario": 32, "InicioDia": 68, "InicioAno": 70, "FimDia": 72, "FimAno": 74}
MORAL = -40
# A lista de lesoes em aberto: ponteiro a partir do uid, e os campos de cada lesao.
LESAO = {"Ponteiro": -412, "Inicio": 32, "Dias": 40}
# Texto de personalidade, com o FM em portugues ou em ingles -> (traco, minimo, maximo).
TEXTOS = {"Ambicioso": ("Ambition", 15, 20), "Temperamental": ("Temperament", 1, 4),
          "Cheio de energia": ("Pressure", 15, 20), "Razoavelmente profissional": ("Professionalism", 15, 20),
          "Ambitious": ("Ambition", 15, 20), "Spirited": ("Pressure", 15, 20), "Fairly Professional": ("Professionalism", 15, 20)}


def perguntar(linhas):
    """Manda as perguntas ao mod (mod/Perguntas.cs) e devolve {pergunta: resposta}."""
    r, saida = {}, PASTA / "respostas.txt"
    for i in range(0, len(linhas), 290):
        saida.unlink(missing_ok=True)
        (PASTA / "perguntas.txt").write_text("\n".join(linhas[i:i + 290]), encoding="utf-8")
        fim = time.time() + 25
        while not saida.exists():
            if time.time() > fim:
                raise RuntimeError("o mod nao respondeu; o FM esta aberto com o save carregado?")
            time.sleep(0.2)
        time.sleep(0.2)
        for linha in saida.read_text(encoding="utf-8").splitlines():
            a, _, b = linha.partition(" = ")
            r[a] = b.split("] ", 1)[-1]
    return r


def despejar(mapa):
    with tempfile.TemporaryDirectory() as t:
        arquivo, texto = Path(t) / "jogadores.bin", Path(t) / "nomes.txt"
        subprocess.run([str(RAIZ / ".build" / "Despejar.exe"), str(mapa), str(arquivo), str(texto)] +
                       [str(NOMES[n]) for n in ("Primeiro", "Sobrenome", "Conhecido")], check=True)
        d = arquivo.read_bytes()
        nomes = dict(linha.split("\t", 1) for linha in texto.read_text(encoding="utf-8").splitlines() if "\t" in linha)
    jogadores = {}
    for o in range(0, len(d), REGISTRO):
        uid, indice = struct.unpack_from("<Ii", d, o)
        if indice in EXISTE:
            jogadores[uid] = (indice, d[o + 8:o + REGISTRO])
    return jogadores, {int(u): n for u, n in nomes.items()}


def mesmo_nome(jogo, memoria):
    """Igual, ou com o sobrenome na frente, como o jogo mostra os chineses."""
    a, b = jogo.split(), (memoria or "").split()
    return jogo == memoria or any(a == b[i:] + b[:i] for i in range(1, len(b)))


def conferir_nomes(j, nomes):
    random.seed(3)
    amostra = random.sample(list(j), 280)
    r = perguntar(["pessoa:%d/Name" % j[u][0] for u in amostra])
    limpo = lambda t: re.sub(r"\{0001\}.*?\{0002\}|\{0001\}|\\", "", t)
    # O tira-duvidas troca letras de outros alfabetos por {codigo}; esses nomes nao servem de prova.
    vistos = [u for u in amostra if "{" not in limpo(r.get("pessoa:%d/Name" % j[u][0], "{"))]
    certos = sum(mesmo_nome(limpo(r["pessoa:%d/Name" % j[u][0]]), nomes.get(u)) for u in vistos)
    erros = [] if certos == len(vistos) and certos >= 200 else ["nomes: %d de %d iguais" % (certos, len(vistos))]
    return "Nomes: %d de %d iguais ao que o jogo mostra, %d lidos ao todo" % (certos, len(vistos), len(nomes)), erros


def erros_do_corte(dentro, fora):
    """Menor numero de erros de um corte em que 'dentro' fica acima de 'fora'."""
    return min(sum(v < t for v in dentro) + sum(v >= t for v in fora) for t in range(-101, 102))


def achar_posicoes(j, faixa):
    """Compara cada byte antes dos atributos com as mascaras do jogo. Devolve (posicoes, jogadores, erros)."""
    random.seed(1)
    ca = lambda u: j[u][1][UID - 48] + 256 * j[u][1][UID - 47]
    amostra = random.sample([u for u in j if ca(u) > 100], 280)
    r = perguntar(["pessoa:%d/%s" % (j[u][0], x) for u in amostra for x in ("Position", "NaturalPositionMask")])
    mascaras = {}
    for u in amostra:
        a, b = (r.get("pessoa:%d/%s" % (j[u][0], x), "") for x in ("Position", "NaturalPositionMask"))
        if a.isdigit() and b.isdigit():
            mascaras[u] = (int(a), int(b))
    achadas, erros = {}, []
    for bit, nome in BITS.items():
        certos = [o for o in faixa if all(
            (j[u][1][UID + o] >= 15) == bool(a >> bit & 1) and (j[u][1][UID + o] >= 18) == bool(b >> bit & 1)
            for u, (a, b) in mascaras.items())]
        if len(certos) == 1 and any(a >> bit & 1 for a, _ in mascaras.values()):
            achadas[nome] = certos[0]
        else:
            erros.append("%s tem %d candidatos" % (nome, len(certos)))
    if len(mascaras) < 200:
        erros.append("so %d jogadores com resposta de posicao" % len(mascaras))
    return achadas, len(mascaras), erros


def pe_preferido(esquerdo, direito):
    """A mesma regra de Memoria.PePreferido: 0 so esquerdo, 1 esquerdo, 2 so direito, 3 direito, 4 os dois."""
    if min(esquerdo, direito) >= 88:
        return 4
    return (0 if direito < 38 else 1) if esquerdo > direito else (2 if esquerdo < 38 else 3)


def conferir_pes(j, esquerdo, direito):
    random.seed(2)
    grupos = {}
    for u, (_, b) in j.items():
        e, d = b[UID + esquerdo], b[UID + direito]
        grupos.setdefault((e > d, min(e, d) // 4), []).append(u)
    amostra = [u for g in grupos.values() for u in random.sample(g, min(11, len(g)))]
    r = perguntar(["pessoa:%d/Footedness/PreferredFoot" % j[u][0] for u in amostra])
    vistos, erros = [], 0
    for u in amostra:
        v = r.get("pessoa:%d/Footedness/PreferredFoot" % j[u][0], "")
        if v in ("0", "1", "2", "3", "4"):
            vistos.append(v)
            erros += int(v) != pe_preferido(j[u][1][UID + esquerdo], j[u][1][UID + direito])
    if erros or len(vistos) < 100 or len(set(vistos)) < 5:
        return len(vistos), ["pes: %d erros em %d jogadores" % (erros, len(vistos))]
    return len(vistos), []


def achar_elenco(j, times=("jogo/GameCurrentManagerClubTeam",)):
    """O elenco do seu time, dito pelo jogo. times: os outros do clube, se for para juntar."""
    uids = []
    for t in times:
        r = perguntar([t + "/Players|UniqueId"])
        uids += [re.search(r"-?\d+", v) for p, v in r.items() if p.endswith("/UniqueId")]
    return [u for u in dict.fromkeys(int(m.group()) & 0xFFFFFFFF for m in uids if m) if u in j]


def colunas(j):
    """Cada posicao do registro, de todos os jogadores, como um bloco de bytes."""
    junto = b"".join(b for _, b in j.values())
    return [junto[o::REGISTRO - 8] for o in range(REGISTRO - 8)]


def entre(coluna, a, z):
    """Se todos os bytes vao de a ate z."""
    return not coluna.strip(bytes(range(a, z + 1)))


def conferir_goleiros(j, elenco, lugar, gol):
    goleiros = [u for u in elenco if j[u][1][UID + gol] >= 15]
    r = perguntar(["pessoa:%d/Attribute%s/PropertyValue" % (j[u][0], a) for u in goleiros for a in GOLEIRO])
    iguais, erros = 0, []
    for u in goleiros:
        for a in GOLEIRO:
            v = r.get("pessoa:%d/Attribute%s/PropertyValue" % (j[u][0], a), "")
            if not v.isdigit() or v == "0":
                continue
            if max(1, (j[u][1][UID + lugar[a]] + 2) // 5) == int(v):
                iguais += 1
            else:
                erros.append("%s nao bate no goleiro %d" % (a, u))
    if iguais < 11:
        erros.append("so %d valores de goleiro conferidos" % iguais)
    return iguais, erros


def conferir_medidas(j, elenco):
    random.seed(4)
    provas, erros = [], []
    for nome, (o, formato, pedido, por) in MEDIDAS.items():
        grupo = random.sample(list(j), 140) if nome == "Altura" else elenco
        r = perguntar(["pessoa:%d/%s" % (j[u][0], x) for u in grupo for x in (pedido, "IsInjured")])
        vistos, certos = 0, 0
        for u in grupo:
            v = r.get("pessoa:%d/%s" % (j[u][0], pedido), "")
            # De quem esta lesionado o jogo responde -1 no lugar da condicao.
            lesionado = nome == "Condicao" and v == "-1" and r.get("pessoa:%d/IsInjured" % j[u][0], "") == "True"
            if re.fullmatch(r"-?\d+", v) and not lesionado:
                (x,) = struct.unpack_from(formato, j[u][1], UID + o)
                vistos += 1
                certos += int(v) == (x if por == 1 else (x + por // 2) // por)
        provas.append("%s: %d de %d iguais ao que o jogo mostra" % (nome, certos, vistos))
        if certos < vistos or vistos < 15:
            erros.append("%s: %d de %d iguais" % (nome, certos, vistos))
    return provas, erros


def conferir_nascimento(j):
    amostra = random.Random(7).sample(list(j), 140)
    r = perguntar(["pessoa:%d/DateOfBirth" % j[u][0] for u in amostra])
    vistos, certos = 0, 0
    for u in amostra:
        m = re.search(r"Data1 = (\d+)", r.get("pessoa:%d/DateOfBirth" % j[u][0], ""))
        if m:
            n, (dia, ano) = int(m.group(1)), struct.unpack_from("<2H", j[u][1], UID + NASCIMENTO["NascDia"])
            vistos += 1
            certos += (n >> 8 & 0x1FF, n >> 17) == (dia & 0x1FF, ano)
    prova = "Nascimento: %d de %d iguais ao que o jogo mostra" % (certos, vistos)
    return prova, [] if certos == vistos and vistos >= 100 else [prova]


def conferir_contratos(j, elenco):
    jogo, pedidos = Jogo(), ("ContextContractWeeklyWage/PropertyValue", "FullContract/EndDate")
    r = perguntar(["pessoa:%d/%s" % (j[u][0], x) for u in elenco for x in pedidos])
    tipos, vistos, salarios, fins = set(), 0, 0, 0
    for u in elenco:
        w, d = (r.get("pessoa:%d/%s" % (j[u][0], x), "") for x in pedidos)
        d = re.search(r"Data1 = (\d+)", d)
        if not w.isdigit() or not d:
            continue
        b = jogo.ler(struct.unpack_from("<Q", j[u][1], UID + CONTRATO["Ponteiro"])[0], 80)
        if len(b) < 80:
            continue
        vistos += 1
        tipos.add(struct.unpack_from("<Q", b)[0] - jogo.base)
        salarios += struct.unpack_from("<i", b, CONTRATO["Salario"])[0] == int(w)
        n = int(d.group(1))
        fins += struct.unpack_from("<2H", b, CONTRATO["FimDia"]) == (n >> 8 & 0x1FF, n >> 17)
    prova = "Contrato: %d jogadores, salario igual em %d, data do fim igual em %d" % (vistos, salarios, fins)
    certo = vistos >= 15 and salarios == fins == vistos and len(tipos) == 1 and 0 < min(tipos) < jogo.tamanho
    return prova, dict({"tipo": hex(min(tipos))}, **CONTRATO) if certo else None, [] if certo else [prova + ", %d tipos" % len(tipos)]


def conferir_lesoes(j, mapa):
    """A lista fica antes do pedaco despejado, entao aqui os jogadores sao procurados de novo."""
    jogo, random_ = Jogo(), random.Random(5)
    por_uid, tipo = {}, jogo.base + int(mapa["tipo_no_modulo"], 16)
    for onde in jogo.varrer(struct.pack("<Q", tipo), 8):
        b = jogo.ler(onde + mapa["distancia_do_tipo"], 4)
        if len(b) == 4:
            por_uid[struct.unpack("<I", b)[0]] = onde + mapa["distancia_do_tipo"]
    lesoes = {}
    for u in j:
        if u not in por_uid:
            continue
        (p,) = struct.unpack("<Q", jogo.ler(por_uid[u] + LESAO["Ponteiro"], 8).ljust(8, b"\0"))
        v = jogo.ler(p, 16) if p else b""
        ini, fim = struct.unpack("<2Q", v) if len(v) == 16 else (0, 0)
        lesoes[u] = [struct.unpack_from("<Q", jogo.ler(ini, fim - ini), o)[0] for o in range(0, fim - ini, 8)] if 0 < fim - ini <= 64 else []
    com, sem = [u for u in lesoes if lesoes[u]], [u for u in lesoes if not lesoes[u]]
    amostra = random_.sample(com, min(140, len(com))) + random_.sample(sem, min(140, len(sem)))
    r = perguntar(["pessoa:%d/IsInjured" % j[u][0] for u in amostra])
    certos = sum(r.get("pessoa:%d/IsInjured" % j[u][0]) == str(bool(lesoes[u])) for u in amostra)
    ruins = 0
    for u in com:
        for onde in lesoes[u]:
            b = jogo.ler(onde, 48)
            dia, ano, maximo, minimo = struct.unpack_from("<4H", b.ljust(48, b"\0"), LESAO["Inicio"])[:2] + struct.unpack_from("<2H", b.ljust(48, b"\0"), LESAO["Dias"])
            ruins += not (0 <= (dia & 0x1FF) <= 366 and 1900 <= ano <= 3000 and 0 <= minimo <= maximo and 1 <= maximo <= 2000)
    prova = "Lesao: %d de %d iguais ao que o jogo diz; %d lesionados no save, %d com data ou duracao absurda" % (certos, len(amostra), len(com), ruins)
    certo = certos == len(amostra) and len(com) >= 100 and ruins == 0
    return prova, [] if certo else [prova]


def conferir_frases(j, elenco, lugar, cols):
    listas = {(u, t): "pessoa:%d/ClubCoachReport/ScoutedProConsList/%s|ProConsID" % (j[u][0], t)
              for u in elenco for t in ("ProsList", "ConsList")}
    linhas, r = list(listas.values()), {}
    for i in range(0, len(linhas), 24):
        r.update(perguntar(linhas[i:i + 24]))
    grupos = {}
    for (u, t), base in listas.items():
        i = 0
        while base + "#%d" % i in r:
            grupos.setdefault((r.get(base + "#%d/ProConsID" % i), t), set()).add(u)
            i += 1
    faixa = [o for o, c in enumerate(cols) if entre(c, 1, 100)]
    provas, erros = [], []
    for numero, (nome, sinal) in FRASES.items():
        elogio, critica = grupos.get((str(numero), "ProsList"), set()), grupos.get((str(numero), "ConsList"), set())
        resto = set(elenco) - elogio - critica
        placar = []
        for o in faixa:
            v = lambda grupo: [sinal * j[u][1][o] for u in grupo]
            n = erros_do_corte(v(elogio), v(resto | critica)) if elogio else 0
            n += erros_do_corte([-x for x in v(critica)], [-x for x in v(resto | elogio)]) if critica else 0
            placar.append((n, o - UID))
        placar.sort()
        provas.append("%s: %d jogadores com a frase, %d erros no lugar previsto, %d no segundo melhor" % (
            nome, len(elogio | critica), dict((o, n) for n, o in placar)[lugar[nome]], placar[1][0]))
        if len(elogio | critica) < 5 or placar[0][1] != lugar[nome] or placar[0][0] == placar[1][0]:
            erros.append("a frase de %s nao aponta para o lugar previsto (os treinadores deste clube podem ser fracos; tente em outro save)" % nome)
    return provas, erros


def achar_personalidade(j, elenco, usados, cols):
    """8 bytes seguidos de 1 a 20, com os 20 valores presentes em cada um, que batam com os textos do jogo."""
    r = perguntar(["pessoa:%d/Personality" % j[u][0] for u in elenco])
    textos = {u: r.get("pessoa:%d/Personality" % j[u][0], "") for u in elenco}
    provas = [(u, *TEXTOS[t]) for u, t in textos.items() if t in TEXTOS]
    bom = [entre(c, 1, 20) and len(set(c)) == 20 for c in cols]
    achados = []
    for s in range(len(bom) - 7):
        if not all(bom[s:s + 8]) or any(s - UID + i in usados for i in range(8)):
            continue
        if all(a <= j[u][1][s + PERSONALIDADE.index(t)] <= z for u, t, a, z in provas):
            achados.append(s - UID)
    tracos = {t for _, t, _, _ in provas}
    if len(achados) != 1 or len(tracos) < 3:
        return None, len(provas), ["personalidade: %d lugares possiveis, %d tracos com texto" % (len(achados), len(tracos))]
    return achados[0], len(provas), []


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    mapa = json.loads((saida / "mapa.json").read_text(encoding="utf-8"))
    primeiro = mapa["atributos"][ORDEM[0]]
    lugar = {nome: primeiro + i for i, nome in enumerate(ORDEM)}
    erros = ["%s fora da ordem prevista" % a for a, p in mapa["atributos"].items() if lugar.get(a) != p]
    provas = ["Ordem: os %d atributos do mapa.json estao no lugar previsto" % len(mapa["atributos"])] if not erros else []

    j, nomes = despejar(saida / "mapa.json")
    prova, e = conferir_nascimento(j)
    provas.append(prova)
    erros += e
    prova, e = conferir_nomes(j, nomes)
    provas.append(prova)
    erros += e
    posicoes, n, e = achar_posicoes(j, range(primeiro - 40, primeiro))
    erros += e
    provas.append("Posicoes: %d de %d batem com o jogo em %d jogadores, sem nenhum erro" % (len(posicoes), len(BITS), n))
    n, e = conferir_pes(j, lugar["PeEsquerdo"], lugar["PeDireito"])
    erros += e
    provas.append("Pes: %d jogadores com o pe preferido igual ao do jogo" % n)
    elenco = achar_elenco(j)
    inicio, sem_prova, cols = None, [], colunas(j)
    if len(elenco) < 15 or "PosGK" not in posicoes:
        erros.append("o jogo so informou %d jogadores do seu elenco" % len(elenco))
    else:
        n, e = conferir_goleiros(j, elenco, lugar, posicoes["PosGK"])
        erros += e
        provas.append("Goleiros: %d valores iguais aos que o jogo mostra" % n)
        p, e = conferir_medidas(j, elenco)
        provas += p
        erros += e
        prova, contrato, e = conferir_contratos(j, elenco)
        provas.append(prova)
        erros += e
        # Os ocultos so tem estas provas, e elas dependem dos treinadores. Se faltarem, eles ficam de fora e o resto vale.
        clube = achar_elenco(j, times_do_clube())
        p, e = conferir_frases(j, clube, lugar, cols)
        provas += p
        sem_prova += e
        provas.append("Versatility: sem frase propria; e a unica vaga que sobra na ordem")
        inicio, n, e = achar_personalidade(j, clube, set(posicoes.values()), cols)
        sem_prova += e
        provas.append("Personalidade: %d jogadores com texto conferido" % n)

    morais = {b[UID + MORAL] for _, b in j.values()}
    provas.append("Moral: de %d a %d em %d jogadores; o jogo nao responde este numero" % (min(morais), max(morais), len(j)))
    if morais != set(range(1, 21)):
        erros.append("moral fora de 1 a 20")
    prova, e = conferir_lesoes(j, mapa)
    provas.append(prova)
    erros += e
    fora = [o for o in OCULTOS + GOLEIRO + ["PeEsquerdo", "PeDireito"] if not entre(cols[UID + lugar[o]], 1, 100)]
    erros += ["%s fora de 1 a 100" % o for o in fora]
    if not erros:
        mapa_extra = {
            "build": mapa["build"],
            "jogadores": len(j),
            "pes": {o: lugar[o] for o in ("PeEsquerdo", "PeDireito")},
            "sem_prova": ["ocultos"] if sem_prova else [],
            "ocultos": {} if sem_prova else {o: lugar[o] for o in OCULTOS},
            "personalidade": {} if sem_prova else {t: inicio + i for i, t in enumerate(PERSONALIDADE)},
            "posicoes": posicoes,
            "goleiro": {o: lugar[o] for o in GOLEIRO},
            "medidas": dict({m: v[0] for m, v in MEDIDAS.items()}, **NASCIMENTO),
            "nomes": NOMES,
            "contrato": contrato,
            "moral": {"Moral": MORAL},
            "lesao": LESAO,
        }
        (saida / "mapa-extra.json").write_text(json.dumps(mapa_extra, indent=2) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    if sem_prova:
        provas.insert(0, "Ocultos e personalidade de fora, por falta de prova: " + "; ".join(sem_prova))
    (saida / "check-extra.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
