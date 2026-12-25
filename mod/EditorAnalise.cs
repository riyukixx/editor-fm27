// A aba Analise: desempenho do time e dos jogadores na temporada. So le; nao grava nada.
// Pede os numeros ao jogo uma vez, guarda e solta os pedidos. As contas ficam em Analise.cs.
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
        private static readonly string[,] Numeros = Analise.Numeros;
        private const string OTime = Analise.OTime;
        private static readonly string[] DoTime = Analise.DoTime;
        private static readonly string DeQuem = "OnLoanFrom" + Bindings.Separator + "Name", PraQuem = "LoanClub" + Bindings.Separator + "Name";

        private class Coluna
        {
            public string Titulo;
            public float X, Largura;
            public Func<Ficha, double> Valor;
            public int Casas;
            public bool Taxa; // por 90 minutos ou porcentagem: so vale com 90 minutos ou mais
        }

        [HideFromIl2Cpp]
        private static Coluna Col(string titulo, float x, float largura, int casas, bool taxa, Func<Ficha, double> valor)
        {
            return new Coluna { Titulo = titulo, X = x, Largura = largura, Casas = casas, Taxa = taxa, Valor = valor };
        }

        private static readonly Coluna[] Colunas =
        {
            Col("Jogos", 362, 50, 0, false, delegate(Ficha f) { return f.V("J"); }),
            Col("Min", 416, 44, 0, false, delegate(Ficha f) { return f.Min; }),
            Col("Gols", 464, 44, 0, false, delegate(Ficha f) { return f.V("Gols"); }),
            Col("Ass.", 512, 44, 0, false, delegate(Ficha f) { return f.V("Assist"); }),
            Col("Nota", 560, 48, 2, false, delegate(Ficha f) { return Analise.Corta(f.V("Nota")); }),
            Col("xG", 612, 40, 1, false, delegate(Ficha f) { return f.V("xG"); }),
            Col("xA", 656, 40, 1, false, delegate(Ficha f) { return f.V("xA"); }),
            Col("Passes decisivos", 700, 126, 1, true, delegate(Ficha f) { return f.Por90("PassesChave"); }),
            Col("Dribles", 830, 62, 1, true, delegate(Ficha f) { return f.Por90("Dribles"); }),
            Col("Desarmes", 896, 76, 1, true, delegate(Ficha f) { return f.Por90("DesarmeOk"); }),
            Col("Recup.", 976, 60, 1, true, delegate(Ficha f) { return f.Por90("Recup"); }),
            Col("Passe %", 1040, 64, 0, true, delegate(Ficha f) { return f.Pct("PasseOk", "PasseT"); }),
            Col("Cond. %", 1108, 64, 0, false, delegate(Ficha f) { return f.V("Condicao"); })
        };
        private const int LinhasPorPagina = 17;

        private enum Fase { Parada, Pedindo, Esperando, Pronta }

        private bool naAnalise;
        private Fase fase;
        private int pedidos, telaAnalise, ordem = 4, paginaAnalise, compararCom;
        private float analiseDesde, completaEm;
        private string avisoAnalise;
        private readonly List<Jogador> alvos = new List<Jogador>();
        private readonly List<Ficha> fichas = new List<Ficha>(); // todos, tambem os emprestados
        private readonly List<Ficha> doTime = new List<Ficha>(); // so quem joga aqui: e daqui que saem os numeros do time
        private readonly Dictionary<Ficha, Jogador> donos = new Dictionary<Ficha, Jogador>();
        private readonly Dictionary<string, string> time = new Dictionary<string, string>();
        private readonly List<int> ultimos = new List<int>();
        private List<string> leitura = new List<string>();
        private Ficha aberta;

        private static string CaminhoDoNumero(int i)
        {
            return Analise.Pergunta(i).Replace('/', Bindings.Separator);
        }

        private static string CaminhoDoTime(string s) { return OTime + Bindings.Separator + s.Replace('/', Bindings.Separator); }

        // ---------- dados ----------

        private void PassoAnalise()
        {
            if (!naAnalise || dados == null || caminhoDoJogo == null || memoria == null) return;
            if (fase == Fase.Pronta) { PassoLiga(); PassoFicha(); return; }
            if (fase == Fase.Parada)
            {
                if (avisoAnalise != null) return;
                if (!elencoLido)
                {
                    if (verTodos) avisoAnalise = "O jogo não informou o seu elenco. A análise precisa de um clube.";
                    return;
                }
                // A funcao de cada um vem das posicoes na memoria.
                if (!memoria.Terminou) return;
                alvos.Clear();
                foreach (Jogador j in todos) if (j.DoElenco) alvos.Add(j);
                foreach (string s in DoTime) Ligacao.Ligar(dados, this, caminhoDoJogo, CaminhoDoTime(s));
                pedidos = 0;
                fase = Fase.Pedindo;
            }
            else if (fase == Fase.Pedindo)
            {
                // Aos poucos, para o jogo nao travar.
                for (int n = 0; n < 2 && pedidos < alvos.Count; n++, pedidos++)
                {
                    for (int i = 0; i < Numeros.GetLength(0); i++) Ligacao.Ligar(dados, this, alvos[pedidos].Caminho, CaminhoDoNumero(i));
                    Ligacao.Ligar(dados, this, alvos[pedidos].Caminho, DeQuem);
                    Ligacao.Ligar(dados, this, alvos[pedidos].Caminho, PraQuem);
                }
                if (pedidos < alvos.Count) return;
                analiseDesde = Time.realtimeSinceStartup;
                completaEm = 0;
                fase = Fase.Esperando;
            }
            else if (fase == Fase.Esperando && Time.frameCount % 15 == 0)
            {
                float agora = Time.realtimeSinceStartup;
                if (completaEm == 0 && Responderam()) completaEm = agora;
                if ((completaEm > 0 && agora - completaEm > 0.7f) || agora - analiseDesde > 8f) Colher();
            }
        }

        private bool Responderam()
        {
            double v;
            foreach (Jogador j in alvos)
                if (j.Uid == 0 || j.Nome == null || !Ligacao.Decimal(dados, j.Caminho, "Minutes" + Bindings.Separator + "PropertyValue", out v)) return false;
            return true;
        }

        private void Colher()
        {
            fichas.Clear();
            doTime.Clear();
            donos.Clear();
            time.Clear();
            ultimos.Clear();
            int faltam = 0;
            foreach (string s in DoTime)
            {
                string t = Ligacao.Texto(dados, caminhoDoJogo, CaminhoDoTime(s));
                time[s] = t == null ? "" : Ligacao.Limpar(t);
            }
            foreach (Jogador j in alvos)
            {
                var f = new Ficha();
                double v;
                for (int i = 0; i < Numeros.GetLength(0); i++)
                    if (Ligacao.Decimal(dados, j.Caminho, CaminhoDoNumero(i), out v)) f.N[Numeros[i, 0]] = v;
                if (!f.N.ContainsKey("Min")) { faltam++; continue; }
                f.Nome = Rotulo(j);
                f.Grupo = Analise.GrupoDe(j.Onde != 0 && memoria.AindaEh(j.Uid, j.Onde) ? memoria.LerAtributos(j.Onde) : null);
                string deQuem = Ligacao.Texto(dados, j.Caminho, DeQuem), praQuem = Ligacao.Texto(dados, j.Caminho, PraQuem);
                if (deQuem != null) deQuem = Ligacao.Limpar(deQuem);
                if (!string.IsNullOrEmpty(deQuem) && (deQuem == time["Club/Name"] || deQuem == time["Name"]))
                    f.EmprestadoAo = praQuem == null ? "outro clube" : Ligacao.Limpar(praQuem);
                fichas.Add(f);
                if (f.EmprestadoAo == null) doTime.Add(f);
                donos[f] = j;
            }
            var forma = Ligacao.Itens(dados, caminhoDoJogo, CaminhoDoTime("RecentFormValuesAllComps"));
            int n;
            if (forma != null)
                for (int i = 0; i < forma.Count; i++)
                    if (forma[i] != null && !forma[i].IsNull && int.TryParse(forma[i].AsString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) ultimos.Add(n);
            SoltarAnalise();
            fase = Fase.Pronta;
            avisoAnalise = fichas.Count == 0 ? "O jogo não respondeu os números do elenco. Clique em Atualizar." : null;
            leitura = Analise.Leitura(doTime, Inteiro("GamesPlayedThisSeason"), Inteiro("LeaguePosition"), Inteiro("MediaExpectedPosition"));
            leitura.AddRange(Analise.Cobertura(doTime, Inteiro("GamesPlayedThisSeason")));
            if (faltam > 0) leitura.Add("O jogo não respondeu os números de " + faltam + " jogadores; eles ficaram fora.");
            Ordenar();
            Plugin.Registro.LogInfo("Analise: " + fichas.Count + " jogadores, " + (fichas.Count - doTime.Count) + " emprestados, " + faltam + " sem resposta, " + Analise.F(Time.realtimeSinceStartup - analiseDesde, 1) + " s");
        }

        private void SoltarAnalise()
        {
            if (fase != Fase.Pedindo && fase != Fase.Esperando) return;
            for (int k = 0; k < pedidos && k < alvos.Count; k++)
            {
                for (int i = 0; i < Numeros.GetLength(0); i++) Ligacao.Desligar(dados, alvos[k].Caminho, CaminhoDoNumero(i));
                Ligacao.Desligar(dados, alvos[k].Caminho, DeQuem);
                Ligacao.Desligar(dados, alvos[k].Caminho, PraQuem);
            }
            foreach (string s in DoTime) Ligacao.Desligar(dados, caminhoDoJogo, CaminhoDoTime(s));
        }

        private void ZerarAnalise()
        {
            RecomecarAnalise();
            avisoAnalise = null;
            naAnalise = false;
            paginaAnalise = 0;
            alvos.Clear();
            fichas.Clear();
            doTime.Clear();
            donos.Clear();
        }

        private void RecomecarAnalise()
        {
            FecharFicha();
            SoltarLiga();
            rivais.Clear();
            comLiga = false;
            fase = Fase.Parada;
        }

        private int Inteiro(string s)
        {
            string t;
            int n;
            return time.TryGetValue(s, out t) && int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private string DoJogo(string s)
        {
            string t;
            return time.TryGetValue(s, out t) && t.Length > 0 ? t : "-";
        }

        private void Ordenar()
        {
            Coluna c = ordem < 0 ? null : Colunas[ordem];
            fichas.Sort(delegate(Ficha a, Ficha b)
            {
                int r = c == null ? 0 : ParaOrdenar(c, b).CompareTo(ParaOrdenar(c, a));
                return r != 0 ? r : string.Compare(a.Nome, b.Nome, StringComparison.CurrentCultureIgnoreCase);
            });
        }

        [HideFromIl2Cpp]
        private static double ParaOrdenar(Coluna c, Ficha f) { return c.Taxa && f.Min < 90 ? -1 : c.Valor(f); }

        // ---------- desenho ----------

        private void DesenharAnalise()
        {
            string[] telas = { "Time", "Jogadores" };
            for (int i = 0; i < 2; i++)
            {
                GUI.color = telaAnalise == i ? Color.yellow : Color.white;
                if (Botao(80 + i * 130, 112, 120, telas[i])) { telaAnalise = i; FecharFicha(); }
            }
            GUI.color = Color.white;
            if (fase != Fase.Pronta || avisoAnalise != null)
            {
                GUI.Label(new Rect(80, 160, 800, 24), avisoAnalise ?? "Lendo os números da temporada...");
                if (avisoAnalise != null && elencoLido && Botao(1070, 112, 100, "Atualizar")) { avisoAnalise = null; RecomecarAnalise(); }
                return;
            }
            if (Botao(1070, 112, 100, "Atualizar")) { RecomecarAnalise(); return; }
            if (telaAnalise == 0) DesenharTime();
            else if (aberta != null) DesenharFicha(aberta);
            else DesenharTabela();
        }

        private static void Linha(float x, float y, string nome, string valor)
        {
            GUI.Label(new Rect(x, y, 175, 24), nome);
            GUI.Label(new Rect(x + 178, y, 170, 24), valor);
        }

        private void DesenharTime()
        {
            int jogos = Math.Max(1, Inteiro("GamesPlayedThisSeason"));
            double gols = Analise.Soma(doTime, "Gols"), xg = Analise.Soma(doTime, "xG"), sofridos = Analise.Soma(doTime, "Sofridos"), minGol = 0;
            foreach (Ficha g in doTime) if (g.Grupo == 0) minGol += g.Min;
            string forma = "";
            foreach (int n in ultimos) forma += Analise.Resultado(n) + "  ";
            int pos = Inteiro("LeaguePosition");
            float x = 80, y = 156;
            GUI.Label(new Rect(x, y, 300, 24), "TEMPORADA");
            Linha(x, y += 27, DoJogo("Division/Name"), pos > 0 ? pos + "º (esperado: " + DoJogo("MediaExpectedPosition") + "º)" : "-");
            Linha(x, y += 27, "Jogos", DoJogo("GamesPlayedThisSeason"));
            Linha(x, y += 27, "Últimos jogos", forma.Length > 0 ? forma : "-");
            Linha(x, y += 27, "Formação mais usada", DoJogo("MostUsedFormation").Split(' ')[0]);
            GUI.Label(new Rect(x, y += 27, 350, 24), "Último: " + DoJogo("LastFixture/HomeTeam/Name") + " " + DoJogo("LastFixture/Result") + " " + DoJogo("LastFixture/AwayTeam/Name"));
            GUI.Label(new Rect(x, y += 27, 350, 24), "Próximo: " + DoJogo("NextMatchOpponent/Name") + ", " + DoJogo("NextMatchLocationString").ToLowerInvariant() + ", " + DoJogo("NextMatchDaysText").ToLowerInvariant());

            GUI.Label(new Rect(x, y += 42, 300, 24), "ATAQUE");
            Linha(x, y += 27, "Gols", Analise.F(gols, 0) + "  (" + Analise.F(gols / jogos, 1) + " por jogo)");
            Linha(x, y += 27, "Gols esperados (xG)", Analise.F(xg, 1) + "  (" + Analise.F(xg / jogos, 1) + " por jogo)");
            Linha(x, y += 27, "Chutes no gol", Analise.F(Analise.Soma(doTime, "NoGol") / jogos, 1) + " por jogo");
            double pt = Analise.Soma(doTime, "PasseT");
            Linha(x, y += 27, "Passes certos", pt > 0 ? Analise.F(100 * Analise.Soma(doTime, "PasseOk") / pt, 0) + "%" : "-");

            GUI.Label(new Rect(x, y += 42, 300, 24), "DEFESA");
            Linha(x, y += 27, "Gols sofridos", Analise.F(sofridos, 0) + (minGol > 0 ? "  (" + Analise.F(sofridos * 90 / minGol, 1) + " por jogo)" : ""));
            Linha(x, y += 27, "Jogos sem sofrer gol", Analise.F(Analise.Soma(doTime, "SemSofrer"), 0));
            Linha(x, y += 27, "Bolas recuperadas", Analise.F(Analise.Soma(doTime, "Recup") / jogos, 0) + " por jogo");
            Linha(x, y += 27, "Pressões certas", Analise.F(Analise.Soma(doTime, "PressOk") / jogos, 0) + " por jogo");
            Linha(x, y += 27, "Faltas cometidas", Analise.F(Analise.Soma(doTime, "Faltas") / jogos, 1) + " por jogo");
            Linha(x, y += 27, "Cartões", Analise.Cartoes(Analise.Soma(doTime, "Amarelos"), Analise.Soma(doTime, "Vermelhos")));

            x = 450;
            y = 156;
            GUI.Label(new Rect(x, y, 300, 24), "DESTAQUES");
            Destaque(x, y += 27, "Melhor nota", 2, "", true, delegate(Ficha f) { return Analise.Corta(f.V("Nota")); });
            Destaque(x, y += 27, "Artilheiro", 0, "", false, delegate(Ficha f) { return f.V("Gols"); });
            Destaque(x, y += 27, "Assistências", 0, "", false, delegate(Ficha f) { return f.V("Assist"); });
            Destaque(x, y += 27, "Mais minutos", 0, "", false, delegate(Ficha f) { return f.Min; });
            GUI.Label(new Rect(x, y += 42, 330, 24), "POR 90 MINUTOS");
            Destaque(x, y += 27, "Participa em gols", 1, "", true, delegate(Ficha f) { return f.Por90("Gols") + f.Por90("Assist"); });
            Destaque(x, y += 27, "Chances (xG)", 2, "", true, delegate(Ficha f) { return f.Por90("xG"); });
            Destaque(x, y += 27, "Passes decisivos", 1, "", true, delegate(Ficha f) { return f.Por90("PassesChave"); });
            Destaque(x, y += 27, "Chances criadas", 1, "", true, delegate(Ficha f) { return f.Por90("Chances"); });
            Destaque(x, y += 27, "Passes que avançam", 1, "", true, delegate(Ficha f) { return f.Por90("Progressivos"); });
            Destaque(x, y += 27, "Dribles certos", 1, "", true, delegate(Ficha f) { return f.Por90("Dribles"); });
            Destaque(x, y += 27, "Desarmes", 1, "", true, delegate(Ficha f) { return f.Por90("DesarmeOk"); });
            Destaque(x, y += 27, "Interceptações", 1, "", true, delegate(Ficha f) { return f.Por90("Intercep"); });
            Destaque(x, y += 27, "Bolas recuperadas", 1, "", true, delegate(Ficha f) { return f.Por90("Recup"); });
            Destaque(x, y += 27, "Pressões certas", 1, "", true, delegate(Ficha f) { return f.Por90("PressOk"); });
            Destaque(x, y += 27, "Cortes", 1, "", true, delegate(Ficha f) { return f.Por90("Cortes"); });
            Destaque(x, y += 27, "Piques", 1, "", true, delegate(Ficha f) { return f.V("Piques"); });
            Destaque(x, y += 27, "Passes certos", 0, "%", true, delegate(Ficha f) { return f.Pct("PasseOk", "PasseT"); });
            GUI.Label(new Rect(x, y += 32, 330, 40), "Só entra quem jogou " + Analise.F(Analise.MinimoDeMinutos, 0) + " minutos ou mais, menos em gols, assistências e minutos.");

            x = 820;
            y = 156;
            GUI.Label(new Rect(x, y, 300, 24), "O QUE OS NÚMEROS DIZEM");
            y += 27;
            foreach (string s in leitura)
            {
                int linhas = 1 + s.Length / 50;
                if (y + linhas * 18 > 725) break;
                GUI.Label(new Rect(x, y, 350, linhas * 18 + 8), s);
                y += linhas * 18 + 14;
            }
        }

        [HideFromIl2Cpp]
        private void Destaque(float x, float y, string nome, int casas, string sufixo, bool exigeMinutos, Func<Ficha, double> valor)
        {
            Ficha f = Analise.Melhor(doTime, valor, exigeMinutos);
            GUI.Label(new Rect(x, y, 140, 24), nome);
            GUI.Label(new Rect(x + 143, y, 155, 24), f == null ? "-" : f.Nome);
            if (f != null) GUI.Label(new Rect(x + 302, y, 50, 24), Analise.F(valor(f), casas) + sufixo);
        }

        private void DesenharTabela()
        {
            GUI.color = ordem < 0 ? Color.yellow : Color.white;
            if (Botao(80, 150, 180, "Jogador")) { ordem = -1; paginaAnalise = 0; Ordenar(); }
            GUI.color = Color.white;
            GUI.Label(new Rect(272, 150, 90, 24), "Função");
            for (int i = 0; i < Colunas.Length; i++)
            {
                GUI.color = ordem == i ? Color.yellow : Color.white;
                if (Botao(Colunas[i].X, 150, Colunas[i].Largura, Colunas[i].Titulo)) { ordem = i; paginaAnalise = 0; Ordenar(); }
            }
            int paginas = Math.Max(1, (fichas.Count + LinhasPorPagina - 1) / LinhasPorPagina);
            paginaAnalise = Math.Min(paginaAnalise, paginas - 1);
            for (int k = paginaAnalise * LinhasPorPagina; k < Math.Min(fichas.Count, (paginaAnalise + 1) * LinhasPorPagina); k++)
            {
                Ficha f = fichas[k];
                float y = 180 + (k % LinhasPorPagina) * 27;
                GUI.color = Color.white;
                if (Botao(80, y, 180, f.Nome)) AbrirFicha(f);
                GUI.color = f.Min >= Analise.MinimoDeMinutos && f.EmprestadoAo == null ? Color.white : new Color(0.75f, 0.75f, 0.75f);
                GUI.Label(new Rect(272, y, 90, 24), f.EmprestadoAo != null ? "Emprestado" : f.Grupo < 0 ? "-" : Analise.Grupos[f.Grupo]);
                for (int i = 0; i < Colunas.Length; i++)
                {
                    Coluna c = Colunas[i];
                    bool vazio = (c.Taxa && f.Min < 90) || ((i == 4 || i == Colunas.Length - 1) && c.Valor(f) <= 0);
                    GUI.Label(new Rect(c.X + 8, y, c.Largura, 24), vazio ? "-" : Analise.F(c.Valor(f), c.Casas));
                }
            }
            GUI.color = Color.white;
            if (paginas > 1)
            {
                if (Botao(80, 655, 50, "<") && paginaAnalise > 0) paginaAnalise--;
                GUI.Label(new Rect(145, 655, 60, 24), (paginaAnalise + 1) + " de " + paginas);
                if (Botao(210, 655, 50, ">") && paginaAnalise < paginas - 1) paginaAnalise++;
            }
            GUI.Label(new Rect(290, 648, 880, 40), "Clique no título para ordenar e no nome para abrir. Passes decisivos (deixam um colega para chutar), dribles, desarmes e bolas recuperadas são por 90 minutos. Em cinza: menos de " + Analise.F(Analise.MinimoDeMinutos, 0) + " minutos, amostra pequena, ou emprestado: joga em outro clube e não conta para o time.");
        }

        [HideFromIl2Cpp]
        private void DesenharFicha(Ficha f)
        {
            if (Botao(80, 150, 90, "Voltar")) { FecharFicha(); return; }
            GUI.Label(new Rect(190, 150, 815, 24), f.Nome + "   " + (f.Grupo < 0 ? "" : Analise.Grupos[f.Grupo]) + "   " + Analise.F(f.V("J"), 0) + " jogos (" + Analise.F(f.V("Tit"), 0) + " como titular), " +
                Analise.F(f.Min, 0) + " minutos, nota " + (f.V("Nota") > 0 ? Analise.F(Analise.Corta(f.V("Nota")), 2) : "-") + ", " + Analise.Cartoes(f.V("Amarelos"), f.V("Vermelhos")) + Analise.Erros(f.V("Erros")));
            Jogador dono = donos[f];
            if (Botao(1010, 150, 160, "Editar jogador")) { naAnalise = comparando = nosReforcos = false; mensagem = Dica(); Escolher(dono); return; }

            if (f.Min <= 0) { GUI.Label(new Rect(80, 200, 600, 24), "Ainda não jogou nesta temporada."); return; }
            if (f.Grupo > 0)
            {
                GUI.Label(new Rect(80, 186, 110, 24), "Comparar com:");
                for (int g = 1; g < Analise.Grupos.Length; g++)
                {
                    GUI.color = compararCom == g ? Color.yellow : Color.white;
                    if (Botao(190 + (g - 1) * 120, 186, 112, g == 1 ? "Defensores" : g == 2 ? "Meias" : "Atacantes")) compararCom = g;
                }
                GUI.color = Color.white;
            }
            DesenharEscolhaDaLiga(570);
            bool daLiga = comLiga && passoLiga == PassoDaLiga.Pronta;
            double minimo = daLiga ? Analise.MinimoDaLiga(Inteiro("GamesPlayedThisSeason")) : Analise.MinimoDeMinutos;
            List<Ficha> comparados = BaseDaComparacao();
            List<Ficha> colegas = Analise.Colegas(f, compararCom, comparados, minimo);
            List<Comparacao> cs = Analise.Comparar(f, compararCom, comparados, minimo);
            GUI.Label(new Rect(80, 220, 250, 24), "POR 90 MINUTOS");
            GUI.Label(new Rect(310, 220, 60, 24), "Ele");
            GUI.Label(new Rect(375, 220, 60, 24), "Média");
            GUI.Label(new Rect(440, 220, 60, 24), "Dif.");
            if (daLiga) GUI.Label(new Rect(520, 220, 200, 24), "Posição na liga");
            for (int i = 0; i < cs.Count; i++)
            {
                Comparacao c = cs[i];
                float y = 246 + i * Math.Min(28f, 465f / cs.Count);
                Color cor = c.Juizo > 0 ? Color.green : c.Juizo < 0 ? new Color(1f, 0.45f, 0.4f) : Color.white;
                int casas = c.M.Pct ? 0 : 2;
                string s = c.M.Pct ? "%" : "";
                GUI.Label(new Rect(80, y, 225, 24), c.M.Nome);
                GUI.color = cor;
                GUI.Label(new Rect(310, y, 60, 24), Analise.F(c.Valor, casas) + s);
                GUI.color = Color.white;
                GUI.Label(new Rect(375, y, 60, 24), colegas.Count == 0 ? "-" : Analise.F(c.Media, casas) + s);
                if (colegas.Count == 0 || c.Media <= 0) continue;
                double dif = c.M.Pct ? c.Valor - c.Media : 100 * (c.Valor / c.Media - 1);
                GUI.color = cor;
                GUI.Label(new Rect(440, y, 64, 24), (dif >= 0 ? "+" : "") + Analise.F(dif, 0) + (c.M.Pct ? " pts" : "%"));
                if (daLiga) GUI.Label(new Rect(520, y, 200, 24), Analise.Posicao(c.M, f, colegas) + "º de " + (colegas.Count + 1));
                else Barra(508, y, c.Valor / (2 * c.Media), cor);
                GUI.color = Color.white;
            }

            float yy = 220;
            if (f.EmprestadoAo != null) yy = Texto(yy, "Emprestado: ele joga no " + f.EmprestadoAo + ". Estes números são de lá.");
            if (f.Min < Analise.MinimoDeMinutos) yy = Texto(yy, "Amostra pequena: só " + Analise.F(f.Min, 0) + " minutos. Não tire conclusões ainda.");
            if (colegas.Count == 0)
                yy = Texto(yy, "Ninguém mais desta função jogou " + Analise.F(minimo, 0) + " minutos. Não há com quem comparar.");
            else
            {
                var nomes = new List<string>();
                foreach (Ficha o in colegas) nomes.Add(o.Nome);
                List<string> bons = Analise.Extremos(cs, 1, 4), ruins = Analise.Extremos(cs, -1, 4);
                yy = Texto(yy, "Melhor que a média em: " + (bons.Count > 0 ? string.Join(", ", bons.ToArray()) : "nada claro") + ".");
                yy = Texto(yy, "Pior que a média em: " + (ruins.Count > 0 ? string.Join(", ", ruins.ToArray()) : "nada claro") + ".");
                if (daLiga) yy = Texto(yy, "A média é de " + colegas.Count + " " + new[] { "goleiros", "defensores", "meias", "atacantes" }[f.Grupo == 0 ? 0 : compararCom] + " da liga com pelo menos " + Analise.F(minimo, 0) + " minutos. Em bolas perdidas, faltas e gols sofridos, o 1º é quem tem menos.");
                else yy = Texto(yy, "A média é destes colegas: " + string.Join(", ", nomes.ToArray()) + ".");
                if (!daLiga) yy = Texto(yy, "O meio da barra é a média. Verde é melhor e vermelho é pior; em bolas perdidas, faltas e gols sofridos, menos é melhor.");
            }
            if (f.Grupo > 0 && f.Min >= Analise.MinimoDeMinutos && Math.Abs(f.V("Gols") - f.V("xG")) >= 1)
                yy = Texto(yy, f.V("Gols") > f.V("xG")
                    ? "Fez " + Analise.F(f.V("Gols"), 0) + " gols em chances que valiam " + Analise.F(f.V("xG"), 1) + ": está finalizando muito bem."
                    : "Fez " + Analise.F(f.V("Gols"), 0) + " gols em chances que valiam " + Analise.F(f.V("xG"), 1) + ": está desperdiçando.");
            DesenharCompeticoes(yy + 6);
        }

        private static float Texto(float y, string s)
        {
            int linhas = 1 + s.Length / 70;
            GUI.Label(new Rect(740, y, 430, linhas * 18 + 8), s);
            return y + linhas * 18 + 16;
        }

        // Feita de texto, porque o FM27 vem sem GUI.DrawTexture. A largura toda vale o dobro da media;
        // o cinza mais claro vai ate a media.
        private const int TamanhoDaBarra = 60;
        private static readonly string Riscos = new string('|', TamanhoDaBarra);

        private static void Barra(float x, float y, double parte, Color cor)
        {
            var r = new Rect(x, y, 230, 24);
            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.Label(r, Riscos);
            GUI.color = new Color(1f, 1f, 1f, 0.4f);
            GUI.Label(r, Riscos.Substring(0, TamanhoDaBarra / 2));
            GUI.color = cor;
            GUI.Label(r, Riscos.Substring(0, (int)Math.Round(TamanhoDaBarra * Math.Max(0, Math.Min(1, parte)))));
            GUI.color = Color.white;
        }
    }
}
