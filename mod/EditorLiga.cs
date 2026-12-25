// A comparacao com a liga e os numeros por competicao, na ficha do jogador (aba Analise). So le.
// A liga so e lida quando o usuario pede: sao cerca de mil pessoas, perguntadas aos poucos para o jogo nao travar.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private enum PassoDaLiga { Parada, Times, Elencos, Minutos, Pedindo, Colhendo, Pronta, Falhou }

        private class TimeDaLiga { public string Caminho, Nome, Clube; public Bindings.Key Raiz; public bool Lido; }

        private class DaLiga { public string Caminho; public Bindings.Key Raiz; public TimeDaLiga Time; public bool ComNumeros; public bool Solto; }

        private static readonly string TimesDaLiga = (OTime + "/Club/Division/TeamList").Replace('/', Bindings.Separator);
        private static readonly string ClubeDoTime = "Club" + Bindings.Separator + "Name";
        private static readonly string Minutos = "Minutes" + Bindings.Separator + "PropertyValue";

        private PassoDaLiga passoLiga;
        private bool comLiga;
        private int cursorLiga, leiturasDaLiga;
        private float ligaDesde, ligaComecou;
        private readonly List<TimeDaLiga> timesDaLiga = new List<TimeDaLiga>();
        private readonly List<DaLiga> gente = new List<DaLiga>();
        private readonly List<Ficha> rivais = new List<Ficha>();

        private void PedirLiga()
        {
            SoltarLiga();
            rivais.Clear();
            leiturasDaLiga++;
            Ligacao.Ligar(dados, this, caminhoDoJogo, TimesDaLiga);
            passoLiga = PassoDaLiga.Times;
            ligaDesde = ligaComecou = Time.realtimeSinceStartup;
        }

        private void AvancarLiga(PassoDaLiga p)
        {
            passoLiga = p;
            cursorLiga = 0;
            ligaDesde = Time.realtimeSinceStartup;
        }

        private void PassoLiga()
        {
            if (passoLiga == PassoDaLiga.Parada || passoLiga == PassoDaLiga.Pronta || passoLiga == PassoDaLiga.Falhou) return;
            float espera = Time.realtimeSinceStartup - ligaDesde;
            if (passoLiga == PassoDaLiga.Times)
            {
                var itens = Ligacao.Itens(dados, caminhoDoJogo, TimesDaLiga);
                if (itens == null || itens.Count == 0) { if (espera > 8f) { SoltarLiga(); passoLiga = PassoDaLiga.Falhou; } return; }
                for (int i = 0; i < itens.Count; i++)
                {
                    if (itens[i] == null || itens[i].IsNull) continue;
                    var t = new TimeDaLiga { Caminho = "editoringame_l" + leiturasDaLiga.ToString(CultureInfo.InvariantCulture) + "_t" + i.ToString(CultureInfo.InvariantCulture) };
                    t.Raiz = Ligacao.Pendurar(dados, t.Caminho, itens[i].Get());
                    foreach (string s in new[] { "Players", "Name", ClubeDoTime }) Ligacao.Ligar(dados, this, t.Caminho, s);
                    timesDaLiga.Add(t);
                }
                AvancarLiga(PassoDaLiga.Elencos);
            }
            else if (passoLiga == PassoDaLiga.Elencos)
            {
                if (Time.frameCount % 15 != 0) return;
                bool todosLidos = true;
                foreach (TimeDaLiga t in timesDaLiga) if (!t.Lido) todosLidos &= LerTimeDaLiga(t);
                if (todosLidos || espera > 10f) AvancarLiga(PassoDaLiga.Minutos);
            }
            else if (passoLiga == PassoDaLiga.Minutos)
            {
                for (int n = 0; n < 20 && cursorLiga < gente.Count; n++, cursorLiga++)
                {
                    Ligacao.Ligar(dados, this, gente[cursorLiga].Caminho, "UniqueId");
                    Ligacao.Ligar(dados, this, gente[cursorLiga].Caminho, Minutos);
                    ligaDesde = Time.realtimeSinceStartup;
                }
                if (cursorLiga < gente.Count || espera < 1.5f) return;
                AvancarLiga(PassoDaLiga.Pedindo);
            }
            else if (passoLiga == PassoDaLiga.Pedindo)
            {
                for (int n = 0; n < 40 && cursorLiga < gente.Count; n++, cursorLiga++)
                {
                    DaLiga g = gente[cursorLiga];
                    double min;
                    if (!Ligacao.Decimal(dados, g.Caminho, Minutos, out min) || min < Analise.MinimoDeMinutos) { SoltarDaLiga(g); continue; }
                    g.ComNumeros = true;
                    for (int i = 0; i < Numeros.GetLength(0); i++) if (CaminhoDoNumero(i) != Minutos) Ligacao.Ligar(dados, this, g.Caminho, CaminhoDoNumero(i));
                    foreach (string s in Ligacao.Nomes) Ligacao.Ligar(dados, this, g.Caminho, s);
                    Ligacao.Ligar(dados, this, g.Caminho, DeQuem);
                    ligaDesde = Time.realtimeSinceStartup;
                    n += 9; // quem tem numeros custa muito mais: no maximo 4 por quadro
                }
                if (cursorLiga < gente.Count || espera < 2f) return;
                AvancarLiga(PassoDaLiga.Colhendo);
            }
            else
            {
                for (int n = 0; n < 8 && cursorLiga < gente.Count; n++, cursorLiga++) if (gente[cursorLiga].ComNumeros) ColherDaLiga(gente[cursorLiga]);
                if (cursorLiga < gente.Count) return;
                int times = timesDaLiga.Count;
                SoltarLiga();
                passoLiga = rivais.Count == 0 ? PassoDaLiga.Falhou : PassoDaLiga.Pronta;
                Plugin.Registro.LogInfo("Liga: " + times + " times, " + rivais.Count + " rivais com minutos, " + Analise.F(Time.realtimeSinceStartup - ligaComecou, 1) + " s");
            }
        }

        [HideFromIl2Cpp]
        private bool LerTimeDaLiga(TimeDaLiga t)
        {
            var itens = Ligacao.Itens(dados, t.Caminho, "Players");
            string nome = Ligacao.Texto(dados, t.Caminho, "Name"), clube = Ligacao.Texto(dados, t.Caminho, ClubeDoTime);
            if (itens == null || itens.Count == 0 || nome == null || clube == null) return false;
            t.Lido = true;
            t.Nome = Ligacao.Limpar(nome);
            t.Clube = Ligacao.Limpar(clube);
            var ja = new HashSet<int>();
            foreach (Jogador j in alvos) ja.Add(j.Indice); // os seus ja estao na analise
            for (int i = 0; i < itens.Count; i++)
            {
                var pessoa = Ligacao.Pessoa(itens[i]);
                if (pessoa == null || !ja.Add(pessoa.Index)) continue;
                var g = new DaLiga { Time = t, Caminho = "editoringame_l" + leiturasDaLiga.ToString(CultureInfo.InvariantCulture) + "_p" + gente.Count.ToString(CultureInfo.InvariantCulture) };
                g.Raiz = Ligacao.Pendurar(dados, g.Caminho, new FM.UI.PersonReference(pessoa.Index));
                gente.Add(g);
            }
            return true;
        }

        [HideFromIl2Cpp]
        private void ColherDaLiga(DaLiga g)
        {
            // Emprestado por este time a outro: os numeros dele sao de fora daqui.
            string deQuem = Ligacao.Texto(dados, g.Caminho, DeQuem);
            deQuem = deQuem == null ? "" : Ligacao.Limpar(deQuem);
            long uid;
            if ((deQuem.Length == 0 || (deQuem != g.Time.Nome && deQuem != g.Time.Clube)) && Ligacao.Numero(dados, g.Caminho, "UniqueId", out uid) && uid > 0 && uid <= uint.MaxValue)
            {
                var f = new Ficha();
                double v;
                for (int i = 0; i < Numeros.GetLength(0); i++)
                    if (Ligacao.Decimal(dados, g.Caminho, CaminhoDoNumero(i), out v)) f.N[Numeros[i, 0]] = v;
                ulong onde = memoria.Onde((uint)uid);
                f.Grupo = Analise.GrupoDe(onde != 0 && memoria.AindaEh((uint)uid, onde) ? memoria.LerAtributos(onde) : null);
                f.Nome = (Ligacao.Nome(dados, g.Caminho) ?? "?") + " (" + g.Time.Nome + ")";
                if (f.Grupo >= 0) rivais.Add(f);
            }
            SoltarDaLiga(g);
        }

        [HideFromIl2Cpp]
        private void SoltarDaLiga(DaLiga g)
        {
            if (g.Solto) return;
            g.Solto = true;
            Ligacao.Desligar(dados, g.Caminho, "UniqueId");
            Ligacao.Desligar(dados, g.Caminho, Minutos);
            if (g.ComNumeros)
            {
                for (int i = 0; i < Numeros.GetLength(0); i++) if (CaminhoDoNumero(i) != Minutos) Ligacao.Desligar(dados, g.Caminho, CaminhoDoNumero(i));
                foreach (string s in Ligacao.Nomes) Ligacao.Desligar(dados, g.Caminho, s);
                Ligacao.Desligar(dados, g.Caminho, DeQuem);
            }
            dados.Remove(ref g.Raiz);
        }

        /// Solta tudo o que a leitura da liga pediu ao jogo. O que ja foi colhido fica.
        private void SoltarLiga()
        {
            bool lendo = passoLiga != PassoDaLiga.Parada && passoLiga != PassoDaLiga.Pronta && passoLiga != PassoDaLiga.Falhou;
            passoLiga = PassoDaLiga.Parada;
            if (!lendo || dados == null || caminhoDoJogo == null) return;
            foreach (DaLiga g in gente) SoltarDaLiga(g);
            foreach (TimeDaLiga t in timesDaLiga)
            {
                foreach (string s in new[] { "Players", "Name", ClubeDoTime }) Ligacao.Desligar(dados, t.Caminho, s);
                dados.Remove(ref t.Raiz);
            }
            Ligacao.Desligar(dados, caminhoDoJogo, TimesDaLiga);
            gente.Clear();
            timesDaLiga.Clear();
        }

        /// Com quem comparar: os colegas, ou a liga inteira (os rivais e os seus).
        private List<Ficha> BaseDaComparacao()
        {
            if (!comLiga || passoLiga != PassoDaLiga.Pronta) return fichas;
            var r = new List<Ficha>(rivais);
            r.AddRange(doTime);
            return r;
        }

        private void DesenharEscolhaDaLiga(float x)
        {
            GUI.color = comLiga ? Color.white : Color.yellow;
            if (Botao(x, 186, 90, "No elenco")) comLiga = false;
            GUI.color = comLiga ? Color.yellow : Color.white;
            if (Botao(x + 96, 186, 90, "Na liga"))
            {
                comLiga = true;
                if (passoLiga == PassoDaLiga.Parada || passoLiga == PassoDaLiga.Falhou) PedirLiga();
            }
            GUI.color = Color.white;
            if (!comLiga || passoLiga == PassoDaLiga.Pronta) return;
            string s = passoLiga == PassoDaLiga.Falhou ? "O jogo não informou os times da liga. Comparando com o elenco."
                : passoLiga == PassoDaLiga.Minutos || passoLiga == PassoDaLiga.Pedindo || passoLiga == PassoDaLiga.Colhendo
                    ? "Lendo a liga: " + (passoLiga == PassoDaLiga.Minutos ? 1 : passoLiga == PassoDaLiga.Pedindo ? 2 : 3) + " de 3 (" + (gente.Count == 0 ? 0 : 100 * cursorLiga / gente.Count) + "%)"
                    : "Lendo os times da liga...";
            GUI.Label(new Rect(x + 196, 186, 420, 24), s);
        }

        // ---------- por competicao ----------

        private static readonly string Competicoes = "SeasonStatsList";
        // Nome curto na tela, propriedade do jogo.
        private static readonly string[,] DaCompeticao =
        {
            { "J", "Appearances" }, { "Gols", "Goals" }, { "Ass.", "Assists" }, { "Nota", "AverageRating" }, { "Am.", "YellowCards" }, { "Vm.", "RedCards" }
        };
        private static readonly string NomeDaCompeticao = "Competition" + Bindings.Separator + "Name";

        private class LinhaDaCompeticao { public string Caminho, Nome; public Bindings.Key Raiz; public readonly double?[] N = new double?[6]; }

        private string caminhoDaFicha;
        private int fichasAbertas;
        private readonly List<LinhaDaCompeticao> competicoes = new List<LinhaDaCompeticao>();

        [HideFromIl2Cpp]
        private void AbrirFicha(Ficha f)
        {
            FecharFicha();
            aberta = f;
            compararCom = f.Grupo;
            caminhoDaFicha = donos[f].Caminho;
            fichasAbertas++;
            Ligacao.Ligar(dados, this, caminhoDaFicha, Competicoes);
        }

        private void FecharFicha()
        {
            aberta = null;
            if (caminhoDaFicha != null && dados != null)
            {
                foreach (LinhaDaCompeticao c in competicoes)
                {
                    for (int i = 0; i < DaCompeticao.GetLength(0); i++) Ligacao.Desligar(dados, c.Caminho, DaCompeticao[i, 1]);
                    Ligacao.Desligar(dados, c.Caminho, NomeDaCompeticao);
                    dados.Remove(ref c.Raiz);
                }
                Ligacao.Desligar(dados, caminhoDaFicha, Competicoes);
            }
            competicoes.Clear();
            caminhoDaFicha = null;
        }

        private void PassoFicha()
        {
            if (caminhoDaFicha == null || Time.frameCount % 15 != 0) return;
            if (competicoes.Count == 0)
            {
                var itens = Ligacao.Itens(dados, caminhoDaFicha, Competicoes);
                if (itens == null) return;
                for (int i = 0; i < itens.Count; i++)
                {
                    if (itens[i] == null || itens[i].IsNull) continue;
                    var c = new LinhaDaCompeticao { Caminho = "editoringame_f" + fichasAbertas.ToString(CultureInfo.InvariantCulture) + "_" + i.ToString(CultureInfo.InvariantCulture) };
                    c.Raiz = Ligacao.Pendurar(dados, c.Caminho, itens[i].Get());
                    for (int k = 0; k < DaCompeticao.GetLength(0); k++) Ligacao.Ligar(dados, this, c.Caminho, DaCompeticao[k, 1]);
                    Ligacao.Ligar(dados, this, c.Caminho, NomeDaCompeticao);
                    competicoes.Add(c);
                }
                return;
            }
            foreach (LinhaDaCompeticao c in competicoes)
            {
                double v;
                if (c.Nome == null) { string t = Ligacao.Texto(dados, c.Caminho, NomeDaCompeticao); if (!string.IsNullOrEmpty(t)) c.Nome = Ligacao.Limpar(t); }
                for (int k = 0; k < c.N.Length; k++) if (c.N[k] == null && Ligacao.Decimal(dados, c.Caminho, DaCompeticao[k, 1], out v)) c.N[k] = v;
            }
        }

        private void DesenharCompeticoes(float y)
        {
            float[] xs = { 950, 985, 1025, 1062, 1104, 1138 };
            if (competicoes.Count == 0 || y > 690) return;
            GUI.Label(new Rect(740, y, 200, 24), "POR COMPETIÇÃO");
            for (int k = 0; k < xs.Length; k++) GUI.Label(new Rect(xs[k], y, 44, 24), DaCompeticao[k, 0]);
            foreach (LinhaDaCompeticao c in competicoes)
            {
                if (c.Nome == null || (c.N[0] ?? 0) <= 0) continue;
                if ((y += 24) > 710) break;
                GUI.Label(new Rect(740, y, 205, 24), c.Nome);
                for (int k = 0; k < xs.Length; k++)
                {
                    double v = c.N[k] ?? 0;
                    GUI.Label(new Rect(xs[k], y, 44, 24), c.N[k] == null || (k == 3 && v <= 0) ? "-" : k == 3 ? Analise.F(Analise.Corta(v), 2) : Analise.F(v, 0));
                }
            }
        }
    }
}
