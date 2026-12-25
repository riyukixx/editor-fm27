#!/usr/bin/env python3
"""Acha em que posicao da memoria fica cada atributo, comparando varios jogadores.

Uso: python -I _tools/correlacionar.py PASTA_DA_AMOSTRA PASTA_DE_SAIDA
Escreve mapa.json e check.md. So biblioteca padrao.

1. Agrupa os trechos que sao o mesmo tipo de objeto: tem o mesmo ponteiro para game_plugin.dll
   na mesma distancia antes do UID, em quase todos os jogadores.
2. Em cada grupo, testa cada posicao contra cada atributo. Vale a posicao em que o byte,
   convertido para a escala 1-20, bate com o que o jogo mostrou em todos os jogadores.
3. CA e PA o jogo nao mostra. Procura dois numeros de 16 bits seguidos, de 1 a 200, com PA nunca
   menor que CA, em que o CA acompanha a media dos atributos do proprio jogador.
"""
import json
import struct
import sys
from collections import defaultdict
from pathlib import Path

MIN_JOGADORES = 10
MIN_ATRIBUTOS = 20
COBERTURA = 0.8
MIN_VALORES_DISTINTOS = 3
MIN_CORRELACAO = 0.6

ESCALAS = {
    "1-20": lambda b: b,
    "1-100 arredondado": lambda b: max(1, (b + 2) // 5) if b <= 100 else -1,
    "1-100 para cima": lambda b: (b + 4) // 5 if b <= 100 else -1,
    "1-100 para baixo": lambda b: max(1, b // 5) if b <= 100 else -1,
}


def ler_memoria(caminho):
    dados = memoryview(Path(caminho).read_bytes())
    if bytes(dados[:8]) != b"EIGMEM02":
        raise ValueError("memoria.bin nao esta no formato esperado")
    antes, tamanho, alvo = struct.unpack_from("<3i", dados, 8)
    modulo = struct.unpack_from("<2Q", dados, 20)
    pos, trechos = 36, []
    while pos < len(dados):
        uid, endereco = struct.unpack_from("<IQ", dados, pos)
        pos += 12
        direto = dados[pos:pos + tamanho]
        pos += tamanho
        (n,) = struct.unpack_from("<i", dados, pos)
        pos += 4
        ponteiros = {}
        for _ in range(n):
            (d,) = struct.unpack_from("<i", dados, pos)
            ponteiros[d] = dados[pos + 4:pos + 4 + alvo]
            pos += 4 + alvo
        trechos.append((uid, endereco, direto, ponteiros))
    return antes, modulo, trechos


def agrupar(antes, modulo, trechos, total):
    """Devolve {(distancia, valor): {uid: trecho}} para os tipos de objeto comuns a quase todos."""
    grupos = defaultdict(dict)
    for t in trechos:
        for d in range(4, 257, 4):
            (v,) = struct.unpack_from("<Q", t[2], antes - d)
            if modulo[0] <= v < modulo[0] + modulo[1]:
                grupos[(d, v)].setdefault(t[0], t)
    minimo = max(MIN_JOGADORES, int(total * COBERTURA))
    # Ponteiros diferentes do mesmo objeto formam grupos identicos: basta testar um.
    vistos, unicos = set(), {}
    for k, g in sorted(grupos.items()):
        marca = frozenset(t[1] for t in g.values())
        if len(g) >= minimo and marca not in vistos:
            vistos.add(marca)
            unicos[k] = g
    return unicos


def testar(blocos, esperado):
    """blocos: {uid: bytes}. Devolve {atributo: [(posicao, escala)]}."""
    achados = defaultdict(list)
    uids = list(blocos)
    if len(uids) < MIN_JOGADORES:
        return achados
    colunas = list(zip(*(bytes(blocos[u]) for u in uids)))
    nomes = set().union(*(esperado[u] for u in uids))
    alvos = {}
    for nome in nomes:
        pares = [(i, esperado[u][nome]) for i, u in enumerate(uids) if nome in esperado[u]]
        if len(pares) >= MIN_JOGADORES and len({v for _, v in pares}) >= MIN_VALORES_DISTINTOS:
            alvos[nome] = pares
    for posicao, coluna in enumerate(colunas):
        if len(set(coluna)) < MIN_VALORES_DISTINTOS:
            continue
        for escala, f in ESCALAS.items():
            convertido = [f(b) for b in coluna]
            for nome, pares in alvos.items():
                if all(convertido[i] == v for i, v in pares):
                    achados[nome].append((posicao, escala))
    return achados


def resumir(achados):
    """Fica com a escala que explica mais atributos e com as posicoes sem ambiguidade."""
    melhor = (None, {})
    for escala in ESCALAS:
        unicos = {}
        for nome, lista in achados.items():
            posicoes = [p for p, e in lista if e == escala]
            if len(posicoes) == 1:
                unicos[nome] = posicoes[0]
        if len(unicos) > len(melhor[1]):
            melhor = (escala, unicos)
    return melhor


def correlacionar(antes, modulo, trechos, pessoas):
    esperado = {p["uid"]: p["atributos"] for p in pessoas}
    trechos = [t for t in trechos if t[0] in esperado]
    melhor = None
    for (distancia, tipo), grupo in agrupar(antes, modulo, trechos, len(esperado)).items():
        candidatos = [(None, {u: t[2] for u, t in grupo.items()}, antes)]
        comuns = defaultdict(dict)
        for u, t in grupo.items():
            for d, bloco in t[3].items():
                comuns[d][u] = bloco
        candidatos += [(d, blocos, 0) for d, blocos in comuns.items()]
        for ponteiro, blocos, base in candidatos:
            escala, unicos = resumir(testar(blocos, esperado))
            if melhor is None or len(unicos) > len(melhor["atributos"]):
                melhor = {
                    "distancia_do_tipo": distancia,
                    "tipo_no_modulo": hex(tipo - modulo[0]),
                    "ponteiro_a_partir_do_uid": ponteiro,
                    "escala": escala,
                    "jogadores": len(blocos),
                    "atributos": {n: p - base for n, p in sorted(unicos.items(), key=lambda x: x[1])},
                }
    return melhor


def pearson(xs, ys):
    mx, my = sum(xs) / len(xs), sum(ys) / len(ys)
    sx, sy = sum((x - mx) ** 2 for x in xs), sum((y - my) ** 2 for y in ys)
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / (sx * sy) ** 0.5 if sx and sy else 0.0


def achar_habilidade(antes, modulo, trechos, mapa):
    """Posicoes de CA e PA a partir do UID, ou None se nao houver candidato claro."""
    if mapa["ponteiro_a_partir_do_uid"] is not None or not mapa["atributos"]:
        return None
    tipo = modulo[0] + int(mapa["tipo_no_modulo"], 16)
    objetos = {}
    for t in trechos:
        if struct.unpack_from("<Q", t[2], antes - mapa["distancia_do_tipo"])[0] == tipo:
            objetos.setdefault(t[0], t[2])
    blocos = list(objetos.values())
    medias = [sum(b[antes + p] for p in mapa["atributos"].values()) / len(mapa["atributos"]) for b in blocos]
    melhor = (MIN_CORRELACAO, None)
    for posicao in range(len(blocos[0]) - 3):
        pares = [struct.unpack_from("<2h", b, posicao) for b in blocos]
        if not all(1 <= ca <= pa <= 200 for ca, pa in pares):
            continue
        r = pearson([ca for ca, _ in pares], medias)
        if r > melhor[0]:
            melhor = (r, {"CA": posicao - antes, "PA": posicao + 2 - antes, "correlacao": round(r, 3)})
    return melhor[1]


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    amostra, saida = Path(sys.argv[1]), Path(sys.argv[2])
    saida.mkdir(parents=True, exist_ok=True)
    info = json.loads((amostra / "pessoas.json").read_text(encoding="utf-8"))
    pessoas = info["pessoas"]
    antes, modulo, trechos = ler_memoria(amostra / "memoria.bin")

    mapa, motivo = None, None
    if len(pessoas) < MIN_JOGADORES:
        motivo = f"so {len(pessoas)} jogadores na amostra, minimo {MIN_JOGADORES}"
    else:
        mapa = correlacionar(antes, modulo, trechos, pessoas)
        if mapa is None:
            motivo = f"nenhum tipo de objeto comum aos jogadores ({len(trechos)} trechos)"
        elif len(mapa["atributos"]) < MIN_ATRIBUTOS:
            motivo = f"so {len(mapa['atributos'])} atributos com posicao unica, minimo {MIN_ATRIBUTOS}"

    if mapa:
        atributos = mapa.pop("atributos")
        habilidade = achar_habilidade(antes, modulo, trechos, {**mapa, "atributos": atributos})
        mapa = {"build": info["build"], "amostra": amostra.name, **mapa, "habilidade": habilidade, "atributos": atributos}
        texto = json.dumps(mapa, indent=2, ensure_ascii=False) + "\n"
        (saida / "mapa.json").write_text(texto, encoding="utf-8")
    veredito = f"fail: {motivo}" if motivo else "pass"
    detalhe = f"\n\nAmostra: {amostra.name}. Jogadores: {len(pessoas)}. Trechos: {len(trechos)}.\n"
    (saida / "check.md").write_text(veredito + detalhe, encoding="utf-8")
    if mapa and mapa["habilidade"] is None:
        print("aviso: CA e PA nao encontrados; o editor abre sem eles")
    print(veredito)
    return 1 if motivo else 0


if __name__ == "__main__":
    sys.exit(main())
