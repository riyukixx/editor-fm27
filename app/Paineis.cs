// O que cada tela do app mostra, pronto para virar JSON. As contas sao as de mod\Analise.cs.
using System;
using System.Collections.Generic;

namespace EditorInGame
{
    internal static class Paineis
    {
        /// Um objeto para o JSON: nome, valor, nome, valor...
        public static Dictionary<string, object> D(params object[] pares)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i < pares.Length; i += 2) d[(string)pares[i]] = pares[i + 1];
            return d;
        }

        /// "TÉCNICOS" vira "Técnicos".
        public static string Titulo(string t) { return t.Substring(0, 1) + t.Substring(1).ToLowerInvariant(); }

        private static string[] L(string nome, string valor) { return new[] { nome, valor }; }

        private static string F(double v, int casas) { return Analise.F(v, casas); }

        // ---------- tela Time ----------

        public static object Time(Retrato r)
        {
            int jogados = r.N("GamesPlayedThisSeason"), jogos = Math.Max(1, jogados), pos = r.N("LeaguePosition");
            List<Ficha> t = r.DoTime;
            double gols = Analise.Soma(t, "Gols"), xg = Analise.Soma(t, "xG"), sofridos = Analise.Soma(t, "Sofridos"), passes = Analise.Soma(t, "PasseT"), minGol = 0;
            foreach (Ficha f in t) if (f.Grupo == 0) minGol += f.Min;
            var forma = new List<string>();
            foreach (int n in r.Ultimos) forma.Add(Analise.Resultado(n));
            var leitura = Analise.Leitura(t, jogados, pos, r.N("MediaExpectedPosition"));
            leitura.AddRange(Analise.Cobertura(t, jogados));
            if (r.Faltam > 0) leitura.Add("O jogo não respondeu os números de " + r.Faltam + (r.Faltam == 1 ? " jogador; ele ficou fora." : " jogadores; eles ficaram fora."));
            List<string[]> destaques = Destaques(t); // os 5 primeiros sao totais da temporada
            if (r.SemFuncao != null) leitura.Add("Não consegui ver a função de cada jogador: " + r.SemFuncao + ". Sem ela, falta a comparação entre colegas e a parte do goleiro.");
            return D(
                "clube", r.T("Club/Name"), "liga", r.T("Division/Name"), "posicao", pos, "formacao", r.T("MostUsedFormation"), "forma", forma,
                "proximo", r.T("NextMatchOpponent/Name") == "-" ? "" : r.T("NextMatchOpponent/Name") + ", " + r.T("NextMatchLocationString").ToLowerInvariant() + ", " + r.T("NextMatchDaysText").ToLowerInvariant(),
                "blocos", new object[] {
                    D("titulo", "Temporada", "linhas", new[] {
                        L("Posição", pos > 0 ? pos + "º (esperado: " + r.T("MediaExpectedPosition") + "º)" : "-"),
                        L("Jogos", r.T("GamesPlayedThisSeason")),
                        L("Formação mais usada", r.T("MostUsedFormation").Split(' ')[0]),
                        L("Último jogo", r.T("LastFixture/HomeTeam/Name") + " " + r.T("LastFixture/Result") + " " + r.T("LastFixture/AwayTeam/Name")),
                        L("Próximo jogo", r.T("NextMatchOpponent/Name") + ", " + r.T("NextMatchLocationString").ToLowerInvariant() + ", " + r.T("NextMatchDaysText").ToLowerInvariant()) }),
                    D("titulo", "Ataque", "linhas", new[] {
                        L("Gols", F(gols, 0) + " (" + F(gols / jogos, 1) + " por jogo)"),
                        L("Gols esperados (xG)", F(xg, 1) + " (" + F(xg / jogos, 1) + " por jogo)"),
                        L("Chutes", F(Analise.Soma(t, "Chutes") / jogos, 1) + " por jogo, " + F(Analise.Soma(t, "NoGol") / jogos, 1) + " no gol"),
                        L("Passes certos", passes > 0 ? F(100 * Analise.Soma(t, "PasseOk") / passes, 0) + "%" : "-") }),
                    D("titulo", "Defesa", "linhas", new[] {
                        L("Gols sofridos", F(sofridos, 0) + (minGol > 0 ? " (" + F(sofridos * 90 / minGol, 1) + " por jogo)" : "")),
                        L("Jogos sem sofrer gol", F(Analise.Soma(t, "SemSofrer"), 0)),
                        L("Bolas recuperadas", F(Analise.Soma(t, "Recup") / jogos, 0) + " por jogo"),
                        L("Pressões certas", F(Analise.Soma(t, "PressOk") / jogos, 0) + " por jogo"),
                        L("Faltas cometidas", F(Analise.Soma(t, "Faltas") / jogos, 1) + " por jogo"),
                        L("Faltas sofridas", F(Analise.Soma(t, "FaltasSofridas") / jogos, 1) + " por jogo"),
                        L("Cartões", Analise.Cartoes(Analise.Soma(t, "Amarelos"), Analise.Soma(t, "Vermelhos"))) }) },
                "destaques", destaques.GetRange(0, 5), "por90", destaques.GetRange(5, destaques.Count - 5),
                "nota", "Só entra quem jogou " + F(Analise.MinimoDeMinutos, 0) + " minutos ou mais, menos em gols, assistências, minutos e melhor em campo.",
                "leitura", leitura);
        }

        private static List<string[]> Destaques(List<Ficha> t)
        {
            var r = new List<string[]>();
            Action<string, int, string, bool, Func<Ficha, double>> um = delegate(string nome, int casas, string sufixo, bool exige, Func<Ficha, double> valor)
            {
                Ficha f = Analise.Melhor(t, valor, exige);
                r.Add(new[] { nome, f == null ? "-" : f.Nome, f == null ? "" : F(valor(f), casas) + sufixo });
            };
            um("Melhor nota", 2, "", true, delegate(Ficha f) { return Analise.Corta(f.V("Nota")); });
            um("Artilheiro", 0, "", false, delegate(Ficha f) { return f.V("Gols"); });
            um("Assistências", 0, "", false, delegate(Ficha f) { return f.V("Assist"); });
            um("Mais minutos", 0, "", false, delegate(Ficha f) { return f.Min; });
            um("Melhor em campo", 0, " vezes", false, delegate(Ficha f) { return f.V("MelhorEmCampo"); });
            um("Participa em gols", 1, "", true, delegate(Ficha f) { return f.Por90("Gols") + f.Por90("Assist"); });
            um("Chances (xG)", 2, "", true, delegate(Ficha f) { return f.Por90("xG"); });
            um("Passes decisivos", 1, "", true, delegate(Ficha f) { return f.Por90("PassesChave"); });
            um("Chances criadas", 1, "", true, delegate(Ficha f) { return f.Por90("Chances"); });
            um("Passes que avançam", 1, "", true, delegate(Ficha f) { return f.Por90("Progressivos"); });
            um("Dribles certos", 1, "", true, delegate(Ficha f) { return f.Por90("Dribles"); });
            um("Chutes", 1, "", true, delegate(Ficha f) { return f.Por90("Chutes"); });
            um("Faltas sofridas", 1, "", true, delegate(Ficha f) { return f.Por90("FaltasSofridas"); });
            um("Desarmes", 1, "", true, delegate(Ficha f) { return f.Por90("DesarmeOk"); });
            um("Interceptações", 1, "", true, delegate(Ficha f) { return f.Por90("Intercep"); });
            um("Bolas recuperadas", 1, "", true, delegate(Ficha f) { return f.Por90("Recup"); });
            um("Pressões certas", 1, "", true, delegate(Ficha f) { return f.Por90("PressOk"); });
            um("Cortes", 1, "", true, delegate(Ficha f) { return f.Por90("Cortes"); });
            um("Piques", 1, "", true, delegate(Ficha f) { return f.V("Piques"); });
            um("Passes certos", 0, "%", true, delegate(Ficha f) { return f.Pct("PasseOk", "PasseT"); });
            return r;
        }

        // ---------- tela Jogadores ----------

        private class Coluna
        {
            public string Nome, Dica;
            public int Casas;
            public bool Taxa, SemZero; // Taxa: so vale com 90 minutos. SemZero: zero quer dizer que nao ha valor
            public Func<Ficha, double> Valor;
        }

        private static readonly Coluna[] Colunas =
        {
            new Coluna { Nome = "Jogos", Valor = delegate(Ficha f) { return f.V("J"); } },
            new Coluna { Nome = "Minutos", Valor = delegate(Ficha f) { return f.Min; } },
            new Coluna { Nome = "Gols", Valor = delegate(Ficha f) { return f.V("Gols"); } },
            new Coluna { Nome = "Assist.", Dica = "Assistências", Valor = delegate(Ficha f) { return f.V("Assist"); } },
            new Coluna { Nome = "Nota", Casas = 2, SemZero = true, Valor = delegate(Ficha f) { return Analise.Corta(f.V("Nota")); } },
            new Coluna { Nome = "xG", Dica = "Gols esperados pelas chances que teve", Casas = 1, Valor = delegate(Ficha f) { return f.V("xG"); } },
            new Coluna { Nome = "xA", Dica = "Assistências esperadas pelos passes que deu", Casas = 1, Valor = delegate(Ficha f) { return f.V("xA"); } },
            new Coluna { Nome = "Passes decisivos", Dica = "Deixam um colega para chutar. Por 90 minutos", Casas = 1, Taxa = true, Valor = delegate(Ficha f) { return f.Por90("PassesChave"); } },
            new Coluna { Nome = "Dribles", Dica = "Dribles certos por 90 minutos", Casas = 1, Taxa = true, Valor = delegate(Ficha f) { return f.Por90("Dribles"); } },
            new Coluna { Nome = "Desarmes", Dica = "Por 90 minutos", Casas = 1, Taxa = true, Valor = delegate(Ficha f) { return f.Por90("DesarmeOk"); } },
            new Coluna { Nome = "Bolas recuperadas", Dica = "Por 90 minutos", Casas = 1, Taxa = true, Valor = delegate(Ficha f) { return f.Por90("Recup"); } },
            new Coluna { Nome = "Passes certos %", Taxa = true, Valor = delegate(Ficha f) { return f.Pct("PasseOk", "PasseT"); } },
            new Coluna { Nome = "Chutes", Dica = "No total", Valor = delegate(Ficha f) { return f.V("Chutes"); } },
            new Coluna { Nome = "Faltas sofridas", Dica = "No total", Valor = delegate(Ficha f) { return f.V("FaltasSofridas"); } },
            new Coluna { Nome = "Melhor em campo", Dica = "Jogos em que foi o melhor em campo", Valor = delegate(Ficha f) { return f.V("MelhorEmCampo"); } },
            new Coluna { Nome = "Condição %", Dica = "Condição física hoje", SemZero = true, Valor = delegate(Ficha f) { return f.V("Condicao"); } }
        };

        public static object Jogadores(Retrato r)
        {
            var colunas = new List<object>();
            foreach (Coluna c in Colunas) colunas.Add(D("nome", c.Nome, "dica", c.Dica, "casas", c.Casas));
            var linhas = new List<object>();
            for (int i = 0; i < r.Fichas.Count; i++)
            {
                Ficha f = r.Fichas[i];
                var v = new List<object>();
                foreach (Coluna c in Colunas) v.Add((c.Taxa && f.Min < 90) || (c.SemZero && c.Valor(f) <= 0) ? null : (object)c.Valor(f));
                linhas.Add(D("id", i, "pessoa", r.Pessoas[i], "uid", r.Uids[i], "nome", f.Nome, "funcao", f.EmprestadoAo != null ? "Emprestado" : f.Grupo < 0 ? "-" : Funcao(f),
                    "fraco", f.Min < Analise.MinimoDeMinutos || f.EmprestadoAo != null, "v", v));
            }
            return D("colunas", colunas, "linhas", linhas, "nota", "Em cinza: menos de " + F(Analise.MinimoDeMinutos, 0) + " minutos, amostra pequena, ou emprestado, que joga em outro clube e não conta para o time.");
        }

        // ---------- ficha de um jogador ----------

        private const int Ofensivos = 4, Laterais = 5;

        /// Com quem ele se compara: a funcao, com os meias e os defensores separados em dois tipos.
        private static int Tipo(Ficha f) { return f.Ofensivo ? Ofensivos : f.Lateral ? Laterais : f.Grupo; }

        private static string Funcao(Ficha f) { return new[] { "Goleiro", "Zagueiro", "Volante ou meia", "Atacante", "Meia ofensivo", "Lateral" }[Tipo(f)]; }

        /// f: alguem do elenco, ou de fora dele (ai os numeros foram lidos agora).
        /// grupo: com quem comparar (1 zagueiros, 2 volantes e meias, 3 atacantes, 4 meias ofensivos, 5 laterais); -1 para a funcao dele.
        /// liga: compara com quem joga nela, e nao com os colegas. Null para os colegas.
        public static object Jogador(Retrato r, Ficha f, int grupo, LigaLida liga)
        {
            bool deFora = !r.Fichas.Contains(f), daLiga = liga != null;
            if (f.Grupo <= 0 || grupo < 1 || grupo > Laterais) grupo = Tipo(f);
            string nota = f.V("Nota") > 0 ? F(Analise.Corta(f.V("Nota")), 2) : "-";
            var frases = new List<string>();
            var medidas = new List<object>();
            if (f.EmprestadoAo != null) frases.Add("Emprestado: ele joga no " + f.EmprestadoAo + ". Estes números são de lá.");
            if (f.Min > 0)
            {
                if (f.Min < Analise.MinimoDeMinutos) frases.Add("Amostra pequena: só " + F(f.Min, 0) + " minutos. Não tire conclusões ainda.");
                List<Ficha> todos = r.Fichas;
                double minimo = Analise.MinimoDeMinutos;
                if (daLiga)
                {
                    todos = liga.Fichas;
                    minimo = Analise.MinimoDaLiga(liga.Jogos);
                }
                int funcao = grupo == Ofensivos ? 2 : grupo == Laterais ? 1 : grupo;
                // Alguem de fora pode estar entre os da liga: nao se compara com ele mesmo.
                todos = todos.FindAll(delegate(Ficha o) { return o.Pessoa != f.Pessoa && Tipo(o) == grupo; });
                List<Ficha> colegas = Analise.Colegas(f, funcao, todos, minimo);
                List<Comparacao> cs = Analise.Comparar(f, funcao, todos, minimo);
                foreach (Comparacao c in cs)
                {
                    int casas = c.M.Pct ? 0 : 2;
                    string s = c.M.Pct ? "%" : "";
                    bool tem = colegas.Count > 0 && c.Media > 0;
                    double dif = !tem ? 0 : c.M.Pct ? c.Valor - c.Media : 100 * (c.Valor / c.Media - 1);
                    int lugar = Analise.Posicao(c.M, f, colegas);
                    // De cada 100 colegas, quantos ele supera ou iguala. Uma porcentagem sem nenhuma tentativa nao diz nada.
                    bool vale = colegas.Count > 0 && (!c.M.Pct || f.V(c.M.Peso) > 0);
                    medidas.Add(D("nome", c.M.Nome, "dele", F(c.Valor, casas) + s, "media", colegas.Count == 0 ? "-" : F(c.Media, casas) + s,
                        "ordem", vale ? lugar : 0, "supera", vale ? 100 * (colegas.Count + 1 - lugar) / colegas.Count : -1, "menorMelhor", c.M.MenorMelhor,
                        "dif", tem ? (dif >= 0 ? "+" : "") + F(dif, 0) + (c.M.Pct ? " pontos" : "%") : "", "juizo", c.Juizo,
                        "lugar", daLiga && tem ? lugar + "º de " + (colegas.Count + 1) : "",
                        "parte", tem ? Math.Max(0, Math.Min(1, c.Valor / (2 * c.Media))) : -1));
                }
                if (colegas.Count == 0) frases.Add("Ninguém mais desta função jogou " + F(minimo, 0) + " minutos. Não há com quem comparar.");
                else
                {
                    var nomes = new List<string>();
                    foreach (Ficha o in colegas) nomes.Add(o.Nome);
                    List<string> bons = Analise.Extremos(cs, 1, 4), ruins = Analise.Extremos(cs, -1, 4);
                    frases.Add("Melhor que a média em: " + (bons.Count > 0 ? string.Join(", ", bons.ToArray()) : "nada claro") + ".");
                    frases.Add("Pior que a média em: " + (ruins.Count > 0 ? string.Join(", ", ruins.ToArray()) : "nada claro") + ".");
                    frases.Add(daLiga
                        ? "A média é de " + colegas.Count + " " + new[] { "goleiros", "zagueiros", "volantes e meias", "atacantes", "meias ofensivos", "laterais" }[Math.Max(0, grupo)] + " " + (liga.Nome.Length == 0 ? "da liga" : "desta liga: " + liga.Nome + ",") + " com pelo menos " + F(minimo, 0) + " minutos."
                        : (deFora ? "A média é destes do seu elenco: " : "A média é destes colegas: ") + string.Join(", ", nomes.ToArray()) + ".");
                }
                if (f.Grupo > 0 && f.Min >= Analise.MinimoDeMinutos && Math.Abs(f.V("Gols") - f.V("xG")) >= 1)
                    frases.Add("Fez " + F(f.V("Gols"), 0) + " gols em chances que valiam " + F(f.V("xG"), 1) + (f.V("Gols") > f.V("xG") ? ": está finalizando muito bem." : ": está desperdiçando."));
            }
            else frases.Add("Ainda não jogou nesta temporada.");
            return D("nome", f.Nome, "funcao", f.Grupo < 0 ? "" : Funcao(f), "grupo", grupo, "nota", f.V("Nota") > 0 ? (object)Analise.Corta(f.V("Nota")) : null,
                "resumo", F(f.V("J"), 0) + " jogos (" + F(f.V("Tit"), 0) + " como titular), " + F(f.Min, 0) + " minutos, nota " + nota + ", " + Analise.Cartoes(f.V("Amarelos"), f.V("Vermelhos")) + Analise.Erros(f.V("Erros")),
                "medidas", medidas, "frases", frases, "numeros", f.N, "pouco", f.Min < Analise.MinimoDeMinutos, "lugares", deFora ? new List<object>() : Lugares(r, f));
        }

        /// O lugar dele no elenco nas contas que todo mundo olha: nome, lugar, valor e, se nao e o primeiro, quem e e quanto tem.
        private static List<object> Lugares(Retrato r, Ficha f)
        {
            var linhas = new List<object>();
            if (f.EmprestadoAo != null) return linhas;
            Action<string, int, bool, Func<Ficha, double>> um = delegate(string nome, int casas, bool exige, Func<Ficha, double> valor)
            {
                if (exige && f.Min < Analise.MinimoDeMinutos) return;
                Ficha primeiro = Analise.Melhor(r.DoTime, valor, exige);
                int lugar = 1;
                foreach (Ficha o in r.DoTime) if ((!exige || o.Min >= Analise.MinimoDeMinutos) && valor(o) > valor(f)) lugar++;
                if (primeiro != null) linhas.Add(D("nome", nome, "lugar", lugar, "valor", F(valor(f), casas), "primeiro", lugar == 1 ? "" : primeiro.Nome + ", " + F(valor(primeiro), casas)));
            };
            um("Nota média", 2, true, delegate(Ficha x) { return Analise.Corta(x.V("Nota")); });
            if (f.Grupo != 0)
            {
                um("Gols", 0, false, delegate(Ficha x) { return x.V("Gols"); });
                um("Assistências", 0, false, delegate(Ficha x) { return x.V("Assist"); });
            }
            um("Melhor em campo", 0, false, delegate(Ficha x) { return x.V("MelhorEmCampo"); });
            um("Minutos", 0, false, delegate(Ficha x) { return x.Min; });
            return linhas;
        }
    }
}
