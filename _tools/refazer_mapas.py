#!/usr/bin/env python3
"""Refaz os mapas que faltam para a versao aberta do FM. So le a memoria do jogo. O botao da tela Conexao do app chama este comando.

Uso: py -3.12 _tools/refazer_mapas.py [--app] [PASTA_DE_SAIDA]    (sem a pasta: stages/01_mapear/output, e instala o que passar)
Mapa que ja passou nesta versao nao e refeito. Para medir todos de novo, de uma pasta vazia: o resultado fica so nela.
--app: escreve o andamento em linhas "@ TAB mapa TAB estado TAB motivo" e para quando a entrada fechar (o app fechou ou cancelou).
Antes: mod compilado e instalado, FM aberto com um save SEU recem-carregado, sem nenhuma edicao. Leva de 7 a 15 minutos, conforme o tamanho do save.
Precisa do numpy so para o aviso de CA. No pacote (_tools/empacotar.ps1) o Python e o numpy vao junto, na pasta medidor.

Cada mapa tem a sua checagem, e so vale se ela disser pass. Se os atributos falharem, para ali: os outros dependem deles.
O aviso de CA compara dois saves. Na primeira vez este comando guarda os jogadores deste save; carregue outro save e
rode de novo para fechar a conta.
Comece pelo save do clube maior: os ocultos sao provados pelas frases dos treinadores, e os de clube pequeno erram muito.
"""
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import traceback
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(RAIZ / "_tools"))
from mapear_estadio import PASTA, pelo_canal, perguntar, times_do_clube  # noqa: E402

BUILD = RAIZ / ".build"
PLUGIN = PASTA.parent / "plugins" / "EditorInGame"
TIME = "jogo/GameCurrentManagerClubTeam/"
# Os 36 que o jogo mostra de qualquer jogador de linha.
ATRIBUTOS = """Acceleration Aggression Agility Anticipation Balance Bravery Composure Concentration Corners Crossing Decisions
Determination Dribbling Finishing FirstTouch Flair FreeKicks Heading JumpingReach Leadership LongShots LongThrows Marking Movement
NaturalFitness Pace Passing PenaltyTaking Positioning Stamina Strength Tackling Teamwork Technique Vision WorkRate""".split()

NO_APP, filho = "--app" in sys.argv[1:], None
# Nome, mapa, checagem, script e os mapas de que depende. Na ordem de fazer.
PASSOS = [
    ("Atributos, CA e PA", "mapa.json", "check.md", "correlacionar.py", []),
    ("Dinheiro do clube", "mapa-clube.json", "check-clube.md", "mapear_clube.py", ["mapa.json"]),
    ("Ocultos, fisico e contrato", "mapa-extra.json", "check-extra.md", "mapear_extras.py", ["mapa.json"]),
    ("Estadio", "mapa-estadio.json", "check-estadio.md", "mapear_estadio.py", ["mapa.json"]),
    ("Caracteristicas", "mapa-caracteristicas.json", "check-caracteristicas.md", "mapear_caracteristicas.py", ["mapa.json"]),
    ("Comissao tecnica", "mapa-comissao.json", "check-comissao.md", "mapear_comissao.py", ["mapa.json"]),
    ("Reputacao e instalacoes", "mapa-instalacoes.json", "check-instalacoes.md", "mapear_instalacoes.py", ["mapa-clube.json"]),
    ("Transferencia", "mapa-transferencia.json", "check-transferencia.md", "mapear_transferencia.py", ["mapa-instalacoes.json", "mapa-extra.json"]),
    # So passa se faltar pouco para a fornada neste save, e o dos veteranos so depois da primeira virada de temporada.
    ("Fornada da base", "mapa-fornada.json", "check-fornada.md", "mapear_fornada.py", ["mapa-transferencia.json"]),
    ("Veteranos", "mapa-veteranos.json", "check-veteranos.md", "mapear_veteranos.py", ["mapa-transferencia.json"]),
    ("Bonus e clausulas", "mapa-contrato.json", "check-contrato.md", "mapear_contrato.py", ["mapa-transferencia.json"]),
    ("Situacao, valor e premios", "mapa-mercado.json", "check-mercado.md", "mapear_mercado.py", ["mapa-transferencia.json"]),
    ("Aviso de CA", "mapa-ca.json", "check-ca.md", "medir_ca.py", ["mapa-extra.json"]),
]

PRECISAM_DO_CA = ("mapa-veteranos.json", "mapa-ca.json")


def avisar(mapa, estado, motivo=""):
    if NO_APP:
        print("@\t%s\t%s\t%s" % (mapa, estado, " ".join(motivo.split())), flush=True)


def rodar(comando, exigir=False):
    """Roda e devolve o que ele escreveu. A entrada nao vai junto: quem a le e parar_com_o_app."""
    global filho
    filho = subprocess.Popen([str(x) for x in comando], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    texto = filho.communicate()[0].decode("utf-8", "replace").strip()
    if exigir and filho.returncode:
        raise RuntimeError("%s: %s" % (Path(comando[0]).name, texto[-300:]))
    return texto


def parar_com_o_app():
    sys.stdin.buffer.read()
    if filho and filho.poll() is None:
        filho.kill()
    os._exit(3)


def build_do_jogo():
    """A mesma identificacao de Plugin.VersaoDoJogo."""
    achado = next((PASTA.parent.parent).rglob("game_plugin.dll"))
    b = achado.read_bytes()
    pe = int.from_bytes(b[0x3C:0x40], "little")
    return "gp-%08x-%d" % (int.from_bytes(b[pe + 8:pe + 12], "little"), len(b))


def numero(texto):
    m = re.search(r"-?\d+", (texto or "").split("=")[-1])
    return int(m.group()) if m else None


def elenco():
    r = perguntar([TIME + "Players|UniqueId"])
    return {p.rsplit("/", 1)[0]: numero(v) & 0xFFFFFFFF for p, v in r.items() if p.endswith("/UniqueId") and numero(v)}


def amostra(build, trabalho):
    """O mesmo que o F10 do mod: os atributos do clube inteiro e o pedaco de memoria em volta de cada um."""
    pasta = trabalho / "amostra"
    pasta.mkdir(parents=True, exist_ok=True)
    pessoas = {}
    # A lista e as respostas dos itens dividem o limite de 300 por pedido de arquivo.
    for t, i in [(t, i) for t in times_do_clube() for i in range(0, len(ATRIBUTOS), 6)]:
        pedidos = ["Attribute%s/PropertyValue" % a for a in ATRIBUTOS[i:i + 6]]
        linha = [t + "/Players|" + ",".join(["UniqueId"] + pedidos)]
        r = (pelo_canal(linha) if t.startswith("time:") else None) or perguntar(linha)
        itens = {}
        for p, v in r.items():
            m = re.match(r".*#(\d+)/(.+)$", p)
            if m:
                itens.setdefault(m.group(1), {})[m.group(2)] = numero(v)
        for x in itens.values():
            if x.get("UniqueId"):
                a = pessoas.setdefault(x["UniqueId"] & 0xFFFFFFFF, {})
                a.update({n: x[p] for n, p in zip(ATRIBUTOS[i:i + 6], pedidos) if x.get(p)})
    lista = [{"uid": u, "atributos": a} for u, a in pessoas.items() if len(a) == len(ATRIBUTOS)]
    (pasta / "pessoas.json").write_text(json.dumps({"build": build, "pessoas": lista}), encoding="utf-8")
    rodar([BUILD / "Coletar.exe", pasta], exigir=True)
    return pasta


def aprovado(saida, mapa, checagem, build):
    """Passou na checagem, e e desta versao do FM."""
    c, m = saida / checagem, saida / mapa
    return (c.exists() and m.exists() and c.read_text(encoding="utf-8-sig").splitlines()[:1] == ["pass"]
            and json.loads(m.read_text(encoding="utf-8-sig")).get("build") == build)


def parte_que_falta(saida, mapa):
    """O que ficou de fora de um mapa aprovado, por falta de prova neste save. Outro save pode completar."""
    d = json.loads((saida / mapa).read_text(encoding="utf-8-sig"))
    if mapa == "mapa.json" and not d.get("habilidade"):
        return "o CA e o PA"
    return "os ocultos e a personalidade" if d.get("sem_prova") else ""


def main():
    pastas = [a for a in sys.argv[1:] if a != "--app"]
    if len(pastas) > 1 or pastas[:1] in (["-h"], ["--help"]):
        print(__doc__)
        return 2
    if NO_APP:
        threading.Thread(target=parar_com_o_app, daemon=True).start()
    padrao = RAIZ / "stages" / "01_mapear" / "output"
    saida = Path(pastas[0]).resolve() if pastas else padrao
    saida.mkdir(parents=True, exist_ok=True)
    build, trabalho, falhas, partes, espera = build_do_jogo(), BUILD / "refazer", [], [], False
    print("Versao do FM:", build, flush=True)
    faltam = [p for p in PASSOS if not aprovado(saida, p[1], p[2], build) or parte_que_falta(saida, p[1])]
    if faltam and not elenco():
        print("O jogo nao informou o seu elenco. Carregue um save com clube.")
        avisar("", "erro", "O jogo não informou o seu elenco. Carregue um save com clube.")
        return 1
    for nome, mapa, checagem, script, depende in faltam:
        avisar(mapa, "fila")
    for nome, mapa, checagem, script, depende in faltam:
        falta = [p[0] for p in PASSOS if p[1] in depende and not aprovado(saida, p[1], p[2], build)]
        if not falta and mapa in PRECISAM_DO_CA and parte_que_falta(saida, "mapa.json"):
            falta = ["CA e PA"]
        if falta:
            falhas.append(nome)
            avisar(mapa, "pulou")
            print("%-28s pulado: depende de %s" % (nome, ", ".join(falta)), flush=True)
            continue
        avisar(mapa, "fazendo")
        inicio, arquivo = time.time(), saida / checagem
        # Um mapa aprovado com uma parte de fora so e trocado por um completo.
        guardado = [(a, a.read_bytes()) for a in (arquivo, saida / mapa)] if aprovado(saida, mapa, checagem, build) else []
        # A checagem velha sai antes: se o passo quebrar no meio, nao sobra um pass de outra versao.
        arquivo.unlink(missing_ok=True)
        try:
            if script == "correlacionar.py":
                detalhe = rodar([sys.executable, "-I", RAIZ / "_tools" / script, amostra(build, trabalho), saida])
            elif script == "medir_ca.py":
                saves = guardar_jogadores(build, saida)
                if len(saves) < 2:
                    espera = True
                    arquivo.write_text("fail: falta medir em outro save\n", encoding="utf-8")
                    avisar(mapa, "outro")
                    print("%-28s falta outro save: carregue um diferente e rode este comando de novo" % nome, flush=True)
                    continue
                # Mede no save com mais jogadores e confere no segundo.
                detalhe = rodar([sys.executable, RAIZ / "_tools" / script, saves[0], saves[1], saida])
            else:
                detalhe = rodar([sys.executable, "-I", RAIZ / "_tools" / script, saida])
        except Exception as e:  # um mapa que quebra nao impede os outros
            detalhe = str(e)
        certo = aprovado(saida, mapa, checagem, build)
        if not arquivo.exists():
            arquivo.write_text("fail: o passo quebrou\n\n%s\n" % detalhe[-1500:], encoding="utf-8")
        motivo = "" if certo else arquivo.read_text(encoding="utf-8-sig").splitlines()[0][:150]
        parte = parte_que_falta(saida, mapa) if certo else ""
        if guardado and (parte or not certo):
            for a, b in guardado:
                a.write_bytes(b)
            certo, parte, motivo = True, parte_que_falta(saida, mapa), ""
        if not certo:
            falhas.append(nome)
        partes += [parte] if parte else []
        avisar(mapa, "parte" if parte else "passou" if certo else "falhou", parte or motivo)
        print("%-28s %s  (%d s)  %s" % (nome, "passou, menos " + parte if parte else "passou" if certo else "FALHOU", time.time() - inicio, motivo), flush=True)

    if saida == padrao and PLUGIN.exists():
        for _, mapa, checagem, _, _ in PASSOS:
            if aprovado(saida, mapa, checagem, build):
                shutil.copy2(saida / mapa, PLUGIN / mapa)
        print("Mapas aprovados copiados para o mod. Feche e abra o FM para usar.")
    print("Falhou: %s. O motivo esta no check de cada um." % ", ".join(falhas) if falhas else "Ficou de fora: %s. Repita num save de um clube maior." % "; ".join(partes) if partes else "O aviso de CA ainda espera outro save." if espera else "Tudo passou.")
    return 1 if falhas else 0


def guardar_jogadores(build, saida):
    """Guarda os jogadores deste save para o aviso de CA e devolve os de todos os saves desta versao, do maior para o menor."""
    nome = re.sub(r'\W+', "_", (perguntar(["jogo/GameName"])["jogo/GameName"].split('"') + ["", ""])[1]) or "save"
    pasta = BUILD / "refazer" / build
    pasta.mkdir(parents=True, exist_ok=True)
    rodar([BUILD / "Despejar.exe", saida / "mapa.json", pasta / (nome + ".bin")], exigir=True)
    return sorted(pasta.glob("*.bin"), key=lambda a: -a.stat().st_size)


if __name__ == "__main__":
    if not NO_APP:
        sys.exit(main())
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        codigo = main()
    except Exception:
        traceback.print_exc()
        codigo = 1
    sys.stdout.flush()
    sys.stderr.flush()
    # Saida direta: parar_com_o_app ainda espera a entrada, e o fim normal do Python quebra com ela presa.
    os._exit(codigo)
