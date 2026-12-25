#!/usr/bin/env python3
"""Acha os estadios na memoria do FM e confere com o jogo. So le.

Uso: python -I _tools/mapear_estadio.py PASTA_DE_SAIDA
Com o FM aberto, um save com clube carregado e o mod instalado (ele responde as perguntas). Leva cerca de 40 segundos.
Le mapa.json da PASTA_DE_SAIDA (para saber a versao do FM) e escreve mapa-estadio.json e check-estadio.md.

Como acha: procura a capacidade do seu estadio e, 28 bytes depois, as duas medidas do campo. O comeco do objeto tem
o ponteiro de tipo, igual em todos os estadios. A prova e comparar 60 estadios sorteados com o que o jogo mostra.
"""
import ctypes
import json
import os
import random
import re
import struct
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

# O app diz onde o FM esta. Sem ele, vale o lugar padrao da Steam.
PASTA = Path(os.environ.get("EDITOR_FM_PASTA") or r"C:\Program Files (x86)\Steam\steamapps\common\Football Manager 27") / "BepInEx" / "editoringame"
# Nome -> (posicao a partir do comeco do objeto, formato).
CAMPOS = {"Capacidade": (124, "<i"), "Sentados": (128, "<i"), "Limite": (132, "<i"), "Expansao": (140, "<i"),
          "Comprimento": (152, "<h"), "Largura": (154, "<h"), "Gramado": (168, "<h")}
INDICE, NOME, TAMANHO = 8, 64, 192
PEDIDOS = ["Name", "TotalCapacity", "PitchLength", "PitchWidth", "PitchCondition"]

k = ctypes.WinDLL("kernel32", use_last_error=True)
k.OpenProcess.restype = wintypes.HANDLE
k.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
k.ReadProcessMemory.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k.VirtualQueryEx.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]
k.VirtualQueryEx.restype = ctypes.c_size_t


class Regiao(ctypes.Structure):
    _fields_ = [("base", ctypes.c_ulonglong), ("a", ctypes.c_ulonglong), ("b", wintypes.DWORD), ("c", wintypes.DWORD),
                ("tamanho", ctypes.c_ulonglong), ("estado", wintypes.DWORD), ("protecao", wintypes.DWORD),
                ("tipo", wintypes.DWORD), ("d", wintypes.DWORD)]


class Modulo(ctypes.Structure):
    _fields_ = [("dwSize", wintypes.DWORD), ("a", wintypes.DWORD), ("pid", wintypes.DWORD), ("b", wintypes.DWORD),
                ("c", wintypes.DWORD), ("base", ctypes.c_void_p), ("tamanho", wintypes.DWORD), ("h", ctypes.c_void_p),
                ("nome", ctypes.c_char * 256), ("arquivo", ctypes.c_char * 260)]


k.Module32First.argtypes = k.Module32Next.argtypes = [wintypes.HANDLE, ctypes.POINTER(Modulo)]


# O numero de ordem de quem existe no save. Memoria ja solta passa pela varredura com numeros absurdos: vi 1666526584 num save de 209 mil jogadores.
EXISTE = range(10_000_000)


class Jogo:
    def __init__(self):
        lista = subprocess.run(["tasklist", "/FI", "IMAGENAME eq fm.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
        if '","' not in lista:
            raise RuntimeError("o FM nao esta aberto")
        pid = int(lista.split('","')[1])
        self.acesso = k.OpenProcess(0x0410, False, pid)
        foto, m = k.CreateToolhelp32Snapshot(0x18, pid), Modulo()
        m.dwSize = ctypes.sizeof(Modulo)
        ok = k.Module32First(foto, ctypes.byref(m))
        while ok and m.nome.lower() != b"game_plugin.dll":
            ok = k.Module32Next(foto, ctypes.byref(m))
        if not ok:
            raise RuntimeError("game_plugin.dll nao esta carregado")
        self.base, self.tamanho = m.base, m.tamanho

    def ler(self, onde, quanto):
        b, n = ctypes.create_string_buffer(quanto), ctypes.c_size_t()
        return b.raw[:n.value] if k.ReadProcessMemory(self.acesso, onde, b, quanto, ctypes.byref(n)) else b""

    def varrer(self, padrao, passo):
        achados, onde, r, bloco = [], 0x10000, Regiao(), 16 << 20
        while onde < 0x7FFFFFFF0000 and k.VirtualQueryEx(self.acesso, onde, ctypes.byref(r), ctypes.sizeof(r)):
            if r.estado == 0x1000 and r.tipo != 0x1000000 and r.protecao == 4:
                for o in range(0, r.tamanho, bloco):
                    b = self.ler(r.base + o, min(bloco, r.tamanho - o))
                    i = b.find(padrao)
                    while i >= 0:
                        if (r.base + o + i) % passo == 0:
                            achados.append(r.base + o + i)
                        i = b.find(padrao, i + 1)
            onde = r.base + r.tamanho
        return achados

    def nome(self, objeto):
        (p,) = struct.unpack_from("<Q", objeto, NOME)
        t = self.ler(p, 204) if 0x10000 < p < 0x7FFFFFFFFFFF else b""
        n = struct.unpack_from("<i", t)[0] if len(t) > 4 else 0
        return t[4:4 + n].decode("utf-8", "replace") if 0 < n <= 200 else ""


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


def pelo_canal(linhas, espera=2):
    """Pergunta pelo canal do app (mod/Ponte.cs), bem mais rapido que por arquivo. Ele atende um por vez: None se estiver ocupado."""
    fim = time.time() + espera
    while True:
        try:
            canal = open(r"\\.\pipe\EditorInGameFM27", "r+b", buffering=0)
            break
        except OSError:
            if time.time() > fim:
                return None
            time.sleep(0.05)
    with canal:
        canal.write(("\n".join(linhas) + "\n\n").encode())
        b = b""
        while not (b == b"fim\n" or b.endswith(b"\nfim\n")):
            parte = canal.read(65536)
            if not parte:
                raise RuntimeError("o canal com o mod caiu")
            b += parte
    return {a: v for a, tem, v in (linha.partition("\t") for linha in b.decode("utf-8", "replace").split("\n")) if tem}


def times_do_clube():
    """O time principal, os da base e o time B, como "time:12". So o canal da esses numeros: com o app aberto, fica so o principal."""
    meu = "jogo/GameCurrentManagerClubTeam"
    r = pelo_canal([meu + "/Club/Teams|UniqueId"]) or {}
    return [v for k, v in r.items() if re.search(r"Teams#\d+$", k) and v.startswith("time:")] or [meu]

def valores(objeto):
    return {c: struct.unpack_from(f, objeto, o)[0] for c, (o, f) in CAMPOS.items()}


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    saida = Path(sys.argv[1])
    build = json.loads((saida / "mapa.json").read_text(encoding="utf-8"))["build"]
    jogo, meu = Jogo(), "jogo/GameCurrentManagerClubTeam/Stadium/"
    r = perguntar([meu + p for p in PEDIDOS])
    metros = lambda t: int(re.sub(r"\D", "", t) or 0)
    capacidade, a, b = (metros(r.get(meu + p, "")) for p in ("TotalCapacity", "PitchLength", "PitchWidth"))
    erros, provas, tipos = [], [], set()
    medidas = struct.pack("<2h", a * 10, b * 10)
    for campo in ("Capacidade", "Limite"):  # o jogo mostra o limite, se houver
        for onde in jogo.varrer(struct.pack("<i", capacidade), 4):
            o = jogo.ler(onde - CAMPOS[campo][0], TAMANHO)
            if len(o) == TAMANHO and o[152:156] == medidas:
                (t,) = struct.unpack_from("<Q", o)
                if jogo.base <= t < jogo.base + jogo.tamanho:
                    tipos.add(t)
        if tipos:
            break
    if len(tipos) != 1:
        erros.append("achei %d tipos de objeto para o seu estadio" % len(tipos))
    else:
        (tipo,) = tipos
        estadios = {}
        for onde in jogo.varrer(struct.pack("<Q", tipo), 8):
            o = jogo.ler(onde, TAMANHO)
            if len(o) == TAMANHO:
                estadios.setdefault(struct.unpack_from("<i", o, INDICE)[0], []).append(o)
        unicos = {i: v[0] for i, v in estadios.items() if len(v) == 1 and i >= 0}
        random.seed(6)
        # Parte da amostra tem medida quebrada (68,5 m), para provar que o jogo corta em vez de arredondar.
        quebrados = [i for i, o in unicos.items() if valores(o)["Comprimento"] % 10 or valores(o)["Largura"] % 10]
        amostra = random.sample([i for i, o in unicos.items() if valores(o)["Capacidade"] > 3000 and i not in set(quebrados)], 40)
        amostra += random.sample(quebrados, min(20, len(quebrados)))
        r = perguntar(["estadio:%d/%s" % (i, p) for i in amostra for p in PEDIDOS])
        certos = dict.fromkeys(PEDIDOS, 0)
        for i in amostra:
            v, resposta = valores(unicos[i]), lambda p: r.get("estadio:%d/%s" % (i, p), "")
            certos["Name"] += resposta("Name") == jogo.nome(unicos[i]) or "{" in resposta("Name")
            certos["TotalCapacity"] += resposta("TotalCapacity") == str(v["Limite"] or v["Capacidade"])
            certos["PitchLength"] += metros(resposta("PitchLength")) == v["Comprimento"] // 10
            certos["PitchWidth"] += metros(resposta("PitchWidth")) == v["Largura"] // 10
            certos["PitchCondition"] += resposta("PitchCondition") == str(v["Gramado"])
        provas.append("%d estadios na memoria, %d com indice repetido" % (len(unicos), len(estadios) - len(unicos)))
        for p, n in certos.items():
            provas.append("%s: %d de %d iguais ao que o jogo mostra" % (p, n, len(amostra)))
            if n < len(amostra):
                erros.append("%s: %d de %d iguais" % (p, n, len(amostra)))
        if not erros:
            mapa = {"build": build, "tipo_estadio": hex(tipo - jogo.base), "indice": INDICE, "nome": NOME,
                    "campos": {c: o for c, (o, _) in CAMPOS.items()}}
            (saida / "mapa-estadio.json").write_text(json.dumps(mapa, indent=2) + "\n", encoding="utf-8")
    texto = "pass" if not erros else "fail: " + "; ".join(erros)
    (saida / "check-estadio.md").write_text(texto + "\n\n" + "".join("- %s\n" % p for p in provas), encoding="utf-8")
    print(texto, *provas, sep="\n")
    return 1 if erros else 0


if __name__ == "__main__":
    sys.exit(main())
