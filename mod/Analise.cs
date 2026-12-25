// As contas da analise de desempenho. Nao usa nada do jogo, para poder ser testada fora dele.
// Tudo sai dos totais da temporada; o "por 90 minutos" e calculado aqui.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EditorInGame
{
    /// Os numeros de um jogador na temporada.
    internal class Ficha
    {
        public string Nome = "?";
        public int Grupo = -1; // indice em Analise.Grupos; -1 = desconhecido
        public bool Ofensivo;  // dos meias, quem joga na frente ou aberto; o app compara os dois tipos separados
        public bool Lateral;   // dos defensores, quem joga pelos lados; o app compara separado dos zagueiros
        public int Pessoa = -1;    // o numero dele no jogo, quando se sabe
        public string EmprestadoAo; // clube onde esta emprestado; os numeros dele sao de la, nao do time
        public readonly Dictionary<string, double> N = new Dictionary<string, double>();

        public double V(string campo)
        {
            double v;
            return N.TryGetValue(campo, out v) ? v : 0;
        }

        public double Min { get { return V("Min"); } }

        public double Por90(string campo) { return Min > 0 ? V(campo) * 90 / Min : 0; }

        public double Pct(string certo, string total) { return V(total) > 0 ? 100 * V(certo) / V(total) : 0; }
    }

    /// Uma linha da comparacao de um jogador com os colegas de funcao.
    internal class Medida
    {
        public string Nome;
        public Func<Ficha, double> Valor;
        public string Peso;      // o total que da peso a media: Min, ou as tentativas numa porcentagem
        public bool Pct, MenorMelhor;
        public double Corte;     // diferenca que conta: em pontos se Pct, senao em fracao da media
    }

    internal class Comparacao
    {
        public Medida M;
        public double Valor, Media, Forca; // Forca: quantos cortes acima (ou abaixo) da media; positivo e bom
        public int Juizo { get { return Forca >= 1 ? 1 : Forca <= -1 ? -1 : 0; } }
    }

    internal static class Analise
    {
        public static readonly string[] Grupos = { "Goleiro", "Defensor", "Meia", "Atacante" };
        public const double MinimoDeMinutos = 180;

        // Nome na ficha, propriedade do jogo. As que comecam com "=" respondem direto; as outras, em PropertyValue.
        public static readonly string[,] Numeros =
        {
            { "J", "=ClubAppearancesThisSeason" }, { "Gols", "=ClubGoalsThisSeason" }, { "Assist", "=ClubAssistsThisSeason" },
            { "Nota", "=ClubAverageRatingThisSeason" }, { "Condicao", "=Condition" },
            { "Tit", "StartingAppearances" }, { "Min", "Minutes" }, { "xG", "ExpectedGoals" }, { "xA", "ExpectedAssists" },
            { "NoGol", "ShotsOnTarget" }, { "PassesChave", "KeyPasses" }, { "Progressivos", "ProgressivePasses" },
            { "PasseOk", "PassCompleted" }, { "PasseT", "PassAttempts" }, { "Dribles", "DribblesMade" },
            { "DesarmeOk", "TackleCompleted" }, { "Intercep", "Interceptions" }, { "Recup", "PossessionWon" }, { "Perdas", "PossessionLost" },
            { "CabecaOk", "HeaderCompleted" }, { "CabecaT", "HeaderAttempts" },
            { "Sofridos", "Conceded" }, { "SemSofrer", "CleanSheets" }, { "Defesas", "TotalSaves" },
            { "DefesaPct", "TotalSavePercentage" }, { "Evitados", "ExpectedGoalsPrevented" },
            { "Amarelos", "YellowCards" }, { "Vermelhos", "RedCards" }, { "Faltas", "FoulsMade" }, { "PressOk", "PressuresCompleted" }, { "PressT", "PressuresAttempted" },
            { "Cortes", "Clearances" }, { "Bloqueios", "Blocks" }, { "Chances", "ChancesCreated" }, { "Km", "DistanceRan" }, { "Piques", "SprintsPer90" }, { "Erros", "GoalMistakes" },
            { "Chutes", "ShotAttempts" }, { "FaltasSofridas", "FoulsAgainst" }, { "MelhorEmCampo", "ManOfMatch" }
        };

        /// O que perguntar sobre a pessoa para ter o numero i.
        public static string Pergunta(int i)
        {
            string s = Numeros[i, 1];
            return s[0] == '=' ? s.Substring(1) : s + "/PropertyValue";
        }

        public const string OTime = "GameCurrentManagerClubTeam";
        public static readonly string[] DoTime =
        {
            "LeaguePosition", "MediaExpectedPosition", "GamesPlayedThisSeason", "Division/Name", "MostUsedFormation",
            "NextMatchOpponent/Name", "NextMatchDaysText", "NextMatchLocationString",
            "LastFixture/HomeTeam/Name", "LastFixture/Result", "LastFixture/AwayTeam/Name", "RecentFormValuesAllComps", "Club/Name", "Name"
        };

        private static readonly string[][] PosicoesDoGrupo =
        {
            new[] { "PosGK" },
            new[] { "PosDL", "PosDC", "PosDR", "PosWBL", "PosWBR" },
            new[] { "PosDM", "PosML", "PosMC", "PosMR", "PosAMC" },
            new[] { "PosAML", "PosAMR", "PosST" }
        };

        private static Medida Taxa(string nome, string campo, bool menor)
        {
            return new Medida { Nome = nome, Valor = delegate(Ficha f) { return f.Por90(campo); }, Peso = "Min", MenorMelhor = menor, Corte = 0.2 };
        }

        private static Medida Porcento(string nome, string certo, string total, double corte)
        {
            return new Medida { Nome = nome, Valor = delegate(Ficha f) { return f.Pct(certo, total); }, Peso = total, Pct = true, Corte = corte };
        }

        private static readonly Medida[] DeLinha =
        {
            Taxa("Gols", "Gols", false), Taxa("Gols esperados (xG)", "xG", false),
            Taxa("Assistências", "Assist", false), Taxa("Assistências esperadas (xA)", "xA", false),
            Taxa("Chutes", "Chutes", false), Taxa("Chutes no gol", "NoGol", false), Porcento("Chutes que vão no gol", "NoGol", "Chutes", 6), Taxa("Passes decisivos", "PassesChave", false), Taxa("Chances criadas", "Chances", false),
            Taxa("Passes que avançam o time", "Progressivos", false), Porcento("Passes certos", "PasseOk", "PasseT", 4),
            Taxa("Dribles certos", "Dribles", false), Taxa("Desarmes", "DesarmeOk", false),
            Taxa("Interceptações", "Intercep", false), Taxa("Bolas recuperadas", "Recup", false), Taxa("Pressões certas", "PressOk", false),
            Taxa("Cortes", "Cortes", false), Taxa("Bloqueios", "Bloqueios", false),
            Porcento("Disputas de cabeça ganhas", "CabecaOk", "CabecaT", 12), Taxa("Bolas perdidas", "Perdas", true), Taxa("Faltas cometidas", "Faltas", true), Taxa("Faltas sofridas", "FaltasSofridas", false),
            new Medida { Nome = "Km corridos", Valor = delegate(Ficha f) { return f.Por90("Km"); }, Peso = "Min", Corte = 0.1 }, // todos correm perto da mesma distancia
            new Medida { Nome = "Piques", Valor = delegate(Ficha f) { return f.V("Piques"); }, Peso = "Min", Corte = 0.2 }        // o jogo ja da por 90 minutos; o total ele nao tem
        };

        private static readonly Medida[] DeGoleiro =
        {
            Taxa("Gols sofridos", "Sofridos", true), Taxa("Defesas", "Defesas", false),
            new Medida { Nome = "Chutes defendidos", Valor = delegate(Ficha f) { return f.V("DefesaPct"); }, Peso = "Min", Pct = true, Corte = 5 },
            Taxa("Gols evitados", "Evitados", false), Porcento("Passes certos", "PasseOk", "PasseT", 4)
        };

        public static Medida[] Medidas(int grupo) { return grupo == 0 ? DeGoleiro : DeLinha; }

        /// A funcao principal: onde ele tem mais posicoes naturais (18 ou mais); no empate, a soma maior e depois o meio.
        public static int GrupoDe(Dictionary<string, int> memoria)
        {
            if (memoria == null || !memoria.ContainsKey("PosST")) return -1;
            int melhor = -1;
            double nota = 0;
            foreach (int g in new[] { 2, 1, 3, 0 })
            {
                int naturais = 0, soma = 0, maior = 0, v;
                foreach (string p in PosicoesDoGrupo[g])
                {
                    if (!memoria.TryGetValue(p, out v)) continue;
                    if (v >= 18) naturais++;
                    if (v >= 15) soma += v;
                    maior = Math.Max(maior, v);
                }
                double n = naturais * 10000 + soma * 20 + maior;
                if (n > nota) { nota = n; melhor = g; }
            }
            return melhor;
        }

        /// A funcao; nos meias, se e dos ofensivos: melhor na frente ou aberto do que de volante ou no meio; nos defensores, se e lateral: melhor pelos lados do que no centro.
        public static void Classificar(Ficha f, Dictionary<string, int> memoria)
        {
            f.Grupo = GrupoDe(memoria);
            f.Ofensivo = f.Grupo == 2 && Maior(memoria, "PosAMC", "PosML", "PosMR") > Maior(memoria, "PosDM", "PosMC");
            f.Lateral = f.Grupo == 1 && Maior(memoria, "PosDL", "PosDR", "PosWBL", "PosWBR") > Maior(memoria, "PosDC");
        }

        private static int Maior(Dictionary<string, int> memoria, params string[] posicoes)
        {
            int maior = 0, v;
            foreach (string p in posicoes) if (memoria.TryGetValue(p, out v)) maior = Math.Max(maior, v);
            return maior;
        }

        /// Quem serve de comparacao: mesma funcao, minutos suficientes, sem o proprio jogador.
        public static List<Ficha> Colegas(Ficha f, int grupo, List<Ficha> todos, double minimo = MinimoDeMinutos)
        {
            var r = new List<Ficha>();
            foreach (Ficha o in todos) if (o != f && o.EmprestadoAo == null && o.Grupo == grupo && o.Min >= minimo) r.Add(o);
            return r;
        }

        /// Media pesada: quem jogou mais conta mais.
        public static double Media(Medida m, List<Ficha> fichas)
        {
            double soma = 0, peso = 0;
            foreach (Ficha f in fichas) { soma += m.Valor(f) * f.V(m.Peso); peso += f.V(m.Peso); }
            return peso > 0 ? soma / peso : 0;
        }

        /// Na liga, quem jogou pouco puxaria a posicao para os extremos: vale um quarto dos jogos do time.
        public static double MinimoDaLiga(int jogos) { return Math.Max(MinimoDeMinutos, jogos * 90 / 4); }

        /// O lugar dele numa medida, do melhor para o pior; empatados dividem o lugar.
        public static int Posicao(Medida m, Ficha f, List<Ficha> colegas)
        {
            double dele = m.Valor(f);
            int n = 1;
            foreach (Ficha o in colegas) if (m.MenorMelhor ? m.Valor(o) < dele : m.Valor(o) > dele) n++;
            return n;
        }

        public static string Cartoes(double amarelos, double vermelhos)
        {
            return F(amarelos, 0) + (amarelos == 1 ? " amarelo e " : " amarelos e ") + F(vermelhos, 0) + (vermelhos == 1 ? " vermelho" : " vermelhos");
        }

        /// Erros que viraram gol: poucos por temporada, entao vale o total. Vazio se nao houve nenhum.
        public static string Erros(double n) { return n <= 0 ? "" : ", " + F(n, 0) + (n == 1 ? " erro que virou gol" : " erros que viraram gol"); }

        public static List<Comparacao> Comparar(Ficha f, int grupo, List<Ficha> todos, double minimo = MinimoDeMinutos)
        {
            List<Ficha> colegas = Colegas(f, grupo, todos, minimo);
            var r = new List<Comparacao>();
            foreach (Medida m in Medidas(f.Grupo))
            {
                var c = new Comparacao { M = m, Valor = m.Valor(f), Media = Media(m, colegas) };
                // Porcentagem sem nenhuma tentativa, ou media zero, nao diz nada.
                if (colegas.Count > 0 && c.Media != 0 && (!m.Pct || f.V(m.Peso) > 0))
                {
                    double dif = m.Pct ? c.Valor - c.Media : (c.Valor - c.Media) / Math.Abs(c.Media);
                    c.Forca = (m.MenorMelhor ? -dif : dif) / m.Corte;
                }
                r.Add(c);
            }
            return r;
        }

        /// Os nomes das medidas em que ele mais se destaca (sinal 1) ou mais fica devendo (sinal -1).
        public static List<string> Extremos(List<Comparacao> cs, int sinal, int quantos)
        {
            var bons = cs.FindAll(delegate(Comparacao c) { return c.Juizo == sinal; });
            bons.Sort(delegate(Comparacao a, Comparacao b) { return -sinal * a.Forca.CompareTo(b.Forca); });
            var r = new List<string>();
            for (int i = 0; i < Math.Min(quantos, bons.Count); i++) r.Add(bons[i].M.Nome.ToLowerInvariant().Replace("(xg)", "(xG)").Replace("(xa)", "(xA)"));
            return r;
        }

        /// Um resultado recente como o jogo o guarda: 3 vitoria, 2 empate com gols, 1 empate sem gols, 0 derrota.
        public static string Resultado(int n) { return n == 3 ? "V" : n == 2 || n == 1 ? "E" : n == 0 ? "D" : "?"; }

        /// Avisos quando a soma do elenco de hoje nao cobre os jogos do time (quem ja saiu nao aparece na lista).
        public static List<string> Cobertura(List<Ficha> doTime, int jogos)
        {
            var r = new List<string>();
            if (jogos <= 0) return r;
            double linha = 0, gol = 0;
            foreach (Ficha f in doTime) if (f.Grupo == 0) gol += f.Min; else linha += f.Min;
            double partes = linha / (900.0 * jogos), doGol = gol / 90;
            if (partes < 0.95) r.Add("Os totais do time contam só quem está no elenco hoje: " + F(100 * partes, 0) + "% dos minutos da temporada. O resto é de quem não está nesta lista.");
            if (partes > 1.05) r.Add("Os totais do time passam do que ele jogou. Algum jogador deve trazer números de outro clube.");
            if (doGol <= jogos - 1) r.Add("Os números de defesa contam " + F(doGol, 0) + " dos " + jogos + " jogos. Nos outros jogou um goleiro que não está nesta lista.");
            return r;
        }

        public static double Soma(List<Ficha> todos, string campo)
        {
            double s = 0;
            foreach (Ficha f in todos) s += f.V(campo);
            return s;
        }

        /// O melhor numa conta, entre quem jogou o minimo. Null se ninguem passou de zero.
        public static Ficha Melhor(List<Ficha> todos, Func<Ficha, double> valor, bool exigeMinutos)
        {
            Ficha r = null;
            foreach (Ficha f in todos)
                if ((!exigeMinutos || f.Min >= MinimoDeMinutos) && valor(f) > (r == null ? 0 : valor(r))) r = f;
            return r;
        }

        /// A nota como o jogo a mostra: ele corta na segunda casa, nao arredonda.
        public static double Corta(double nota) { return Math.Floor(nota * 100) / 100; }

        public static string F(double v, int casas)
        {
            return v.ToString("F" + casas.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture).Replace('.', ',');
        }

        private static double NotaMedia(List<Ficha> fichas)
        {
            double soma = 0, peso = 0;
            foreach (Ficha f in fichas) if (f.V("Nota") > 0) { soma += f.V("Nota") * f.Min; peso += f.Min; }
            return peso > 0 ? soma / peso : 0;
        }

        /// As frases da tela Time. Cada uma so aparece se o numero for claro.
        public static List<string> Leitura(List<Ficha> todos, int jogos, int posicao, int esperada)
        {
            var r = new List<string>();
            double gols = Soma(todos, "Gols"), xg = Soma(todos, "xG");
            if (posicao > 0 && esperada > 0 && posicao != esperada)
                r.Add("Está em " + posicao + "º na liga; a imprensa esperava " + esperada + "º.");

            if (Math.Abs(gols - xg) >= Math.Max(1.5, 0.15 * xg))
                r.Add(gols > xg
                    ? "Marcou " + F(gols, 0) + " gols em chances que valiam " + F(xg, 1) + ". Está aproveitando mais que o normal, e isso pode cair."
                    : "Marcou " + F(gols, 0) + " gols em chances que valiam " + F(xg, 1) + ". Cria o suficiente, mas está falhando na hora de finalizar.");

            var artilheiros = new List<Ficha>(todos);
            artilheiros.Sort(delegate(Ficha a, Ficha b) { return b.V("Gols").CompareTo(a.V("Gols")); });
            if (gols >= 6 && artilheiros.Count > 2)
            {
                double dois = artilheiros[0].V("Gols") + artilheiros[1].V("Gols");
                if (dois >= gols / 2)
                    r.Add(artilheiros[0].Nome + " e " + artilheiros[1].Nome + " fizeram " + F(dois, 0) + " dos " + F(gols, 0) + " gols. O ataque depende muito dos dois.");
            }

            var titulares = todos.FindAll(delegate(Ficha f) { return f.V("Tit") * 2 >= jogos && f.Min >= MinimoDeMinutos; });
            Ficha reserva = null;
            double melhor = 0;
            foreach (Ficha f in todos)
            {
                if (f.Grupo < 2 || f.Min < MinimoDeMinutos || titulares.Contains(f)) continue;
                double min = 0, partes = 0, dele = f.Por90("Gols") + f.Por90("Assist");
                foreach (Ficha t in titulares) if (t.Grupo == f.Grupo) { min += t.Min; partes += t.V("Gols") + t.V("Assist"); }
                if (min > 0 && dele > partes * 90 / min && dele > melhor) { melhor = dele; reserva = f; }
            }
            if (reserva != null)
                r.Add(reserva.Nome + " foi titular em só " + F(reserva.V("Tit"), 0) + " jogos, mas participa de mais gols por minuto que os titulares da função (" +
                      F(reserva.V("Gols") + reserva.V("Assist"), 0) + " em " + F(reserva.Min, 0) + " min). Vale testar mais.");

            // O goleiro fica fora: a nota dele segue outra regua.
            List<Ficha> deLinha = titulares.FindAll(delegate(Ficha f) { return f.Grupo != 0; });
            double media = NotaMedia(deLinha);
            Ficha pior = null;
            foreach (Ficha t in deLinha) if (t.V("Nota") > 0 && (pior == null || t.V("Nota") < pior.V("Nota"))) pior = t;
            if (pior != null && media - pior.V("Nota") >= 0.15)
                r.Add(pior.Nome + " tem a nota mais baixa entre os titulares de linha: " + F(Corta(pior.V("Nota")), 2) + ", contra média de " + F(media, 2) + ".");

            foreach (Ficha g in todos)
                if (g.Grupo == 0 && g.Min >= MinimoDeMinutos && Math.Abs(g.V("Evitados")) >= 1)
                    r.Add(g.V("Evitados") > 0
                        ? g.Nome + " evitou " + F(g.V("Evitados"), 1) + " gols a mais do que o normal para os chutes que recebeu."
                        : g.Nome + " sofreu " + F(-g.V("Evitados"), 1) + " gols a mais do que o normal para os chutes que recebeu.");

            var cansados = todos.FindAll(delegate(Ficha f) { return f.V("Condicao") > 0 && f.V("Condicao") < 88 && f.Min >= MinimoDeMinutos; });
            cansados.Sort(delegate(Ficha a, Ficha b) { return a.V("Condicao").CompareTo(b.V("Condicao")); });
            if (cansados.Count > 0)
            {
                var nomes = new List<string>();
                for (int i = 0; i < Math.Min(4, cansados.Count); i++) nomes.Add(cansados[i].Nome + " (" + F(cansados[i].V("Condicao"), 0) + "%)");
                r.Add("Condição física mais baixa hoje: " + string.Join(", ", nomes.ToArray()) + ".");
            }

            if (jogos > 0 && jogos < 10) r.Add("São só " + jogos + " jogos até aqui. Trate como tendência, não como certeza.");
            return r;
        }
    }
}
