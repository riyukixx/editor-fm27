#!/usr/bin/env python3
"""Testa correlacionar.py com memoria inventada, em que as posicoes certas sao conhecidas.

Uso: python _tools/test_correlacionar.py
"""
import json
import random
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).with_name("correlacionar.py")
ANTES, TAMANHO, ALVO = 512, 2560, 768
NOMES = [f"Atributo{i}" for i in range(36)]
MODULO = 0x7FF810000000
TIPO = MODULO + 0x2345678


def criar(pasta, jogadores, via_ponteiro, sem_dados=False, semente=1):
    r = random.Random(semente)
    posicoes = r.sample(range(40, 140), len(NOMES))
    pessoas, saida = [], bytearray(b"EIGMEM02" + struct.pack("<3i2Q", ANTES, TAMANHO, ALVO, MODULO, 0x18000000))
    for j in range(jogadores):
        uid = 2_000_000_000 + j * 977
        brutos = [r.randint(1, 100) for _ in NOMES]
        pessoas.append({"uid": uid, "atributos": {n: max(1, (b + 2) // 5) for n, b in zip(NOMES, brutos)}})
        # Um trecho falso por jogador (o uid tambem aparece em tabelas) e depois o verdadeiro.
        for verdadeiro in (False, True):
            direto, alvo = bytearray(r.randbytes(TAMANHO)), bytearray(r.randbytes(ALVO))
            if verdadeiro:
                struct.pack_into("<Q", direto, ANTES - 16, TIPO)
                ca = min(190, 20 + int(sum(brutos) / len(brutos) * 2) + r.randint(-2, 2))
                struct.pack_into("<2h", direto, ANTES - 48, ca, r.randint(ca, 200))
                if not sem_dados:
                    for p, b in zip(posicoes, brutos):
                        if via_ponteiro:
                            alvo[p] = b
                        else:
                            direto[ANTES + p] = b
            saida += struct.pack("<IQ", uid, 0x20000000 + j * 0x1000) + direto
            saida += struct.pack("<ii", 1, 24) + alvo
    Path(pasta, "pessoas.json").write_text(json.dumps({"build": "teste", "pessoas": pessoas}), encoding="utf-8")
    Path(pasta, "memoria.bin").write_bytes(saida)
    return dict(zip(NOMES, posicoes))


def rodar(pasta):
    saida = Path(pasta, "saida")
    codigo = subprocess.run([sys.executable, "-I", str(SCRIPT), str(pasta), str(saida)], capture_output=True).returncode
    mapa = saida / "mapa.json"
    return codigo, (saida / "check.md").read_text(encoding="utf-8"), json.loads(mapa.read_text(encoding="utf-8")) if mapa.exists() else None


class Teste(unittest.TestCase):
    def conferir(self, via_ponteiro):
        with tempfile.TemporaryDirectory() as pasta:
            certo = criar(pasta, 25, via_ponteiro)
            codigo, check, mapa = rodar(pasta)
        self.assertEqual((codigo, check.splitlines()[0]), (0, "pass"))
        self.assertEqual(mapa["atributos"], certo)
        self.assertEqual(mapa["ponteiro_a_partir_do_uid"], 24 if via_ponteiro else None)
        self.assertEqual(mapa["tipo_no_modulo"], hex(TIPO - MODULO))
        habilidade = mapa["habilidade"]
        if via_ponteiro:
            self.assertIsNone(habilidade)
        else:
            self.assertEqual((habilidade["CA"], habilidade["PA"]), (-48, -46))

    def test_atributos_perto_do_uid(self):
        self.conferir(False)

    def test_atributos_atras_de_ponteiro(self):
        self.conferir(True)

    def test_poucos_jogadores_reprova(self):
        with tempfile.TemporaryDirectory() as pasta:
            criar(pasta, 6, False)
            codigo, check, _ = rodar(pasta)
        self.assertEqual(codigo, 1)
        self.assertTrue(check.startswith("fail:"))

    def test_sem_atributos_na_memoria_reprova(self):
        with tempfile.TemporaryDirectory() as pasta:
            criar(pasta, 25, False, sem_dados=True)
            codigo, check, _ = rodar(pasta)
        self.assertEqual(codigo, 1)
        self.assertTrue(check.startswith("fail:"))


if __name__ == "__main__":
    unittest.main()
