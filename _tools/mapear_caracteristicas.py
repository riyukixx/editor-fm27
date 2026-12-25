#!/usr/bin/env python3
"""Confere onde ficam as caracteristicas do jogador ("Tenta Fintar", "Remata com Força"...) e o nome de cada uma. So le.

Uso: py -3.12 -I _tools/mapear_caracteristicas.py PASTA_DE_SAIDA
Com o FM aberto, um save carregado ha pouco e o mod instalado. Leva cerca de 1 minuto.
Le mapa.json da PASTA_DE_SAIDA e escreve mapa-caracteristicas.json e check-caracteristicas.md.

Sao 64 chavinhas (bits) em 8 bytes. A prova: em todo jogador observado, os textos que o jogo mostra tem de ser, sem
nenhum erro, os das chavinhas ligadas. Os nomes sao os do FM em portugues, medidos em 24/12/2026 ligando uma chavinha por
jogador no save de teste. O jogo esconde as caracteristicas de quem nao foi observado, e guarda a resposta de cada
jogador ate o dia passar: rode antes de editar.
"""
import json
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(RAIZ / "_tools"))
from mapear_estadio import perguntar  # noqa: E402

UID, REGISTRO = 400, 808
LUGAR = 180
# O jogo nao mostra nem conta estas; o editor nunca mexe nelas.
OCULTAS = {48, 49, 53, 61, 62}
NOMES = {
    0: "Corre com a Bola pela Esquerda", 1: "Corre com a Bola pela Direita", 2: "Corre com a Bola pelo Meio",
    3: "Entra na Grande Área Adversária", 4: "Explora os Espaços", 5: "Chega à Frente Sempre que Possível",
    6: "Joga Curto e Simples", 7: "Tenta Desmarcar Colegas Regularmente", 8: "Remates de Longe", 9: "Remata com Força",
    10: "Remata Colocado", 11: "Remata com Efeito", 12: "Gosta de Fintar o Guarda-Redes",
    13: "Gosta de Jogar no Limite do Fora-de-Jogo", 14: "Usa a Parte de Fora do Pé", 15: "Faz Marcação Cerrada",
    16: "Provoca Adversários", 17: "Discute com os Árbitros", 18: "Joga de Costas para a Baliza",
    19: "Vem Atrás Buscar Jogo", 20: "Procura fazer Tabelinhas", 21: "Gosta de Fazer Chapéus ao GR",
    22: "Gere o Ritmo de Jogo", 23: "Tenta Pontapés de Bicicleta", 24: "Procura o Passe em vez de Tentar o Golo",
    25: "Não faz Passes a Rasgar", 26: "Pára o Jogo", 27: "Mete a Bola Por um Lado e Vai Buscar Pelo Outro",
    28: "Coloca a Bola no Pé Direito Antes de ir Para a Finta", 29: "Coloca a Bola no Pé Esquerdo Antes de ir Para a Finta",
    30: "Lento com a Bola nos Pés", 31: "Chega Tarde à Área Adversária", 32: "Tenta Sair com a Bola Controlada",
    33: "Fica sempre Atrás", 34: "Evita Utilizar Pé Mais Fraco", 35: "Tenta Fintar", 36: "Tenta Pontapés Livres de Longe",
    37: "Faz Entradas de Carrinho", 38: "Não faz Entradas de Carrinho",
    39: "Corta Para o Interior a Partir de Ambas as Alas", 40: "Vai à Linha", 41: "Puxa Pelos Adeptos",
    42: "Tenta Chutar de Primeira", 43: "Tenta Fazer Passes Longos", 44: "Gosta da Bola no Pé",
    45: "Marca Livres com Força", 46: "Gosta de bater repetidamente o adversário",
    47: "Gosta de colocar a bola nos espaços abertos", 50: "Tem Lançamento Longo e Tenso",
    51: "Corre Frequentemente com a Bola", 52: "Raramente Corre com a Bola", 54: "Não se move para os espaços",
    55: "Usa Lançamento Longo para Iniciar Contra-Ataques", 56: "Evita Rematar a Longa Distância",
    57: "Flecte Para o Centro Desde a Ala Esquerda", 58: "Flecte Para o Centro Desde a Ala Direita", 59: "Cruza Cedo",
    60: "Conduz a bola para longe da zona defensiva", 63: "Joga Com Os Pés",
}
# Os mesmos com o FM em ingles. O mapa guarda sempre os em portugues, e o app traduz (app/tela/ingles.js).
EM_INGLES = {
    0: "Runs With Ball Down Left", 1: "Runs With Ball Down Right", 2: "Runs With Ball Through Center",
    3: "Gets Into Opposition Area", 4: "Moves Into Channels", 5: "Gets Forward Whenever Possible",
    6: "Plays Short Simple Passes", 7: "Tries Killer Balls Often", 8: "Shoots From Distance", 9: "Shoots With Power",
    10: "Places Shots", 11: "Curls Ball", 12: "Likes To Round Keeper",
    13: "Likes To Try To Beat Offside Trap", 14: "Uses Outside Of Foot", 15: "Marks Opponent Tightly",
    16: "Winds Up Opponents", 17: "Argues With Officials", 18: "Plays With Back To Goal",
    19: "Comes Deep To Get Ball", 20: "Plays One-Twos", 21: "Likes To Lob Keeper",
    22: "Dictates Tempo", 23: "Attempts Overhead Kicks", 24: "Looks For Pass Rather Than Attempting To Score",
    25: "Plays No Through Balls", 26: "Stops Play", 27: "Knocks Ball Past Opponent",
    28: "Moves Ball To Right Foot Before Dribble Attempt", 29: "Moves Ball To Left Foot Before Dribble Attempt",
    30: "Dwells On Ball", 31: "Arrives Late In Opponents' Area", 32: "Tries To Play Way Out Of Trouble",
    33: "Stays Back At All Times", 34: "Avoids Using Weaker Foot", 35: "Tries Tricks", 36: "Tries Long Range Free Kicks",
    37: "Dives Into Tackles", 38: "Does Not Dive Into Tackles",
    39: "Cuts Inside From Both Wings", 40: "Hugs Line", 41: "Gets Crowd Going",
    42: "Tries First Time Shots", 43: "Tries Long Range Passes", 44: "Likes Ball Played Into Feet",
    45: "Hits Free Kick With Power", 46: "Likes To Beat Opponent Repeatedly",
    47: "Likes To Switch Ball To Wide Areas", 50: "Possesses Long Flat Throw",
    51: "Runs With Ball Often", 52: "Runs With Ball Rarely", 54: "Does Not Move Into Channels",
    55: "Uses Long Throw To Start Counter Attacks", 56: "Refrains From Taking Long Shots",
    57: "Cuts Inside From Left Wing", 58: "Cuts Inside From Right Wing", 59: "Crosses Early",
    60: "Brings Ball Out of Defense", 63: "Plays With Feet",
}


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    build = json.loads((saida / "mapa.json").read_text(encoding="utf-8"))["build"]
    with tempfile.TemporaryDirectory() as t:
        arquivo = Path(t) / "jogadores.bin"
        subprocess.run([str(RAIZ / ".build" / "Despejar.exe"), str(saida / "mapa.json"), str(arquivo)], check=True)
        d = arquivo.read_bytes()
    j = []
    for o in range(0, len(d), REGISTRO):
        (indice,), b = struct.unpack_from("<i", d, o + 4), d[o + 8:o + REGISTRO]
        if indice >= 0:
            j.append((struct.unpack_from("<H", b, UID - 48)[0], indice, struct.unpack_from("<Q", b, UID + LUGAR)[0]))
    ligadas = lambda m: {k for k in range(64) if m >> k & 1} - OCULTAS
    com = [x for x in j if x[2]]
    # Quem o jogo mostra: os melhores do mundo e o elenco do usuario.
    pedido = "jogo/GameCurrentManagerClubTeam/Players"
    meus = perguntar([pedido + "|UniqueId"])
    uids = {int(v.split("=")[-1].strip(" }")) & 0xFFFFFFFF for p, v in meus.items() if p.endswith("/UniqueId") and v.split("=")[-1].strip(" }").lstrip("-").isdigit()}
    dono = {struct.unpack_from("<i", d, o + 4)[0]: struct.unpack_from("<I", d, o)[0] for o in range(0, len(d), REGISTRO)}
    grupo = [x for x in j if dono[x[1]] in uids]
    grupo += [x for x in sorted(j, reverse=True)[:1100] if x not in grupo]
    r = perguntar(["pessoa:%d/PlayerTraitsVisible" % i for _, i, _ in grupo])
    vistos = [x for x in grupo if r.get("pessoa:%d/PlayerTraitsVisible" % x[1]) == "True"]
    r = perguntar(["pessoa:%d/PlayerTraitsCount" % i for _, i, _ in vistos])
    contas = sum(r.get("pessoa:%d/PlayerTraitsCount" % i) == str(len(ligadas(m))) for _, i, m in vistos)
    certos, achadas, errados, lingua = 0, set(), [], None
    mostram = [x for x in vistos if r.get("pessoa:%d/PlayerTraitsCount" % x[1]) != "0"]
    for n in range(0, len(mostram), 40):
        parte = mostram[n:n + 40]
        q = perguntar(["pessoa:%d/PlayerTraits|Text" % i for _, i, _ in parte])
        for _, i, m in parte:
            # O ingles do Reino Unido escreve Centre e Defence.
            textos = {v.replace("Centre", "Center").replace("Defence", "Defense") for p, v in q.items() if p.startswith("pessoa:%d/PlayerTraits|Text#" % i) and p.endswith("/Text")}
            # A lingua e a da primeira pessoa que bate com uma das duas listas, e vale para todas.
            lingua = lingua or next((n for n in (NOMES, EM_INGLES) if textos & set(n.values())), None)
            if lingua and textos == {lingua[k] for k in ligadas(m)}:
                certos += 1
                achadas |= ligadas(m)
            else:
                errados.append(i)
    provas = ["%d jogadores no save, %d com alguma caracteristica" % (len(j), len(com)),
              "Quantidade igual a do jogo em %d de %d jogadores observados" % (contas, len(vistos)),
              "Textos iguais aos do jogo em %d de %d jogadores, com %d caracteristicas diferentes" % (certos, len(mostram), len(achadas))]
    erros = []
    if mostram and not lingua:
        erros.append("ponha o FM em portugues ou em ingles para refazer este")
    elif contas < len(vistos) or errados:
        erros.append("nao batem com o jogo: %s" % (errados[:5] or "quantidade"))
    if len(mostram) < 25 or len(achadas) < 25:
        erros.append("poucos jogadores observados para provar")
    if not erros:
        (saida / "mapa-caracteristicas.json").write_text(json.dumps(
            {"build": build, "lugar": LUGAR, "nomes": {str(k): v for k, v in NOMES.items()}}, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-caracteristicas.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
