#!/usr/bin/env python3
"""Monta uma copia pequena do Python e do numpy deste PC, para o botao dos mapas funcionar onde nao ha Python.

Uso: py -3.12 _tools/pacote/python_solto.py PASTA_NOVA     (nao baixa nada; leva poucos segundos)
Copia o python.exe, a biblioteca padrao compilada num zip, as extensoes que as medidas podem usar e o numpy sem os testes.
"""
import py_compile
import shutil
import sys
import tempfile
import zipfile
from pathlib import Path

import numpy

FORA = {"site-packages", "test", "tests", "idlelib", "tkinter", "turtledemo", "ensurepip", "lib2to3", "venv", "pydoc_data", "__pycache__", "distutils"}
EXTENSOES = ["_ctypes", "_decimal", "_bz2", "_lzma", "_socket", "_queue", "_uuid", "_zoneinfo", "_overlapped", "_multiprocessing", "select", "unicodedata", "pyexpat", "_elementtree"]


def biblioteca(lib, arquivo):
    with zipfile.ZipFile(arquivo, "w", zipfile.ZIP_DEFLATED) as z, tempfile.TemporaryDirectory() as t:
        for a in sorted(lib.rglob("*.py")):
            r = a.relative_to(lib)
            if FORA & set(r.parts):
                continue
            c = Path(t) / "x.pyc"
            # O nome dentro do .pyc e o curto: sem isso iria a pasta do usuario deste PC.
            py_compile.compile(str(a), cfile=str(c), dfile=r.as_posix(), doraise=True)
            z.write(c, r.with_suffix(".pyc").as_posix())


def main():
    if len(sys.argv) != 2 or Path(sys.argv[1]).exists():
        print(__doc__)
        return 2
    casa, para = Path(sys.base_prefix), Path(sys.argv[1])
    para.mkdir(parents=True)
    v = "python%d%d" % sys.version_info[:2]
    for n in ("python.exe", v + ".dll", "python3.dll", "vcruntime140.dll", "vcruntime140_1.dll"):
        shutil.copy2(casa / n, para / n)
    shutil.copy2(casa / "LICENSE.txt", para / "LICENCA do Python.txt")
    for n in EXTENSOES:
        shutil.copy2(casa / "DLLs" / (n + ".pyd"), para)
    shutil.copy2(casa / "DLLs" / "libffi-8.dll", para)
    biblioteca(casa / "Lib", para / (v + ".zip"))
    # Com este arquivo o Python so olha para esta pasta, e nada do PC da pessoa entra na conta.
    (para / (v + "._pth")).write_text("%s.zip\n.\npacotes\n" % v, encoding="ascii")
    np, pacotes = Path(numpy.__file__).parent, para / "pacotes"
    shutil.copytree(np, pacotes / "numpy", ignore=shutil.ignore_patterns("tests", "__pycache__", "*.pyi", "*.lib", "*.a", "include", "f2py"))
    shutil.copytree(np.parent / "numpy.libs", pacotes / "numpy.libs")
    shutil.copytree(next(np.parent.glob("numpy-*.dist-info")) / "licenses", para / "LICENCAS do numpy")
    return 0


if __name__ == "__main__":
    sys.exit(main())