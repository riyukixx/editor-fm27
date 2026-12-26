// O album da carreira: uma pagina por temporada, num arquivo por save ao lado do app.
// A temporada de agora vem de cada leitura, com todos os jogos. Das que ja passaram o jogo guarda os 18 principais, com todas as competicoes e
// mesmo de quem ja saiu ou parou. O resto vem da carreira de cada um, que so conta a liga e so existe de quem ainda da para perguntar: o elenco,
// a base, os emprestados, os idolos e quem a pessoa chamar pelo nome.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal class Album
    {
        public class Jogador
        {
            public uint uid;
            public string nome = "";
            /// grupo: -1 se nao se sabe. joga: as posicoes em que joga bem, um bit por linha de Busca.Posicoes.
            public int idade, grupo = -1, joga, jogos, gols, assist, semSofrer, melhor;
            public double nota;
            /// Quanto custou, em libras, se chegou nesta temporada; -1 se nao chegou nela.
            public long taxa = -1;
            /// Os numeros vieram do historico do jogo: contam so a liga. Com "tudo", os jogos, os gols e a nota contam todas as competicoes.
            public bool liga, tudo;
        }

        /// Um dos onze da temporada, como o jogo guardou: a linha de Busca.Posicoes, e -1, 0 ou 1 para a esquerda, o meio e a direita.
        public class Vaga { public uint uid; public int pos, lado; }

        public class Pagina
        {
            public string ano = "", clube = "", liga = "", formacao = "", dia = "";
            public uint time;
            public int posicao, jogos;
            public List<string> titulos = new List<string>();
            public List<Jogador> j = new List<Jogador>();
            /// Vazio enquanto a temporada nao acaba.
            public List<Vaga> onze = new List<Vaga>();
        }

        public class Arquivo
        {
            public List<Pagina> paginas = new List<Pagina>();
            /// O que a pessoa escreveu, por "2035/36|2093". Nunca e apagado sozinho, nem quando o save volta.
            public Dictionary<string, string> lembrancas = new Dictionary<string, string>();
            /// Quem ja saiu do clube e a pessoa chamou pelo nome.
            public List<uint> chamados = new List<uint>();
            /// De quem o historico ja foi lido, e em que temporada: o passado so muda quando outra comeca.
            public Dictionary<string, string> lidos = new Dictionary<string, string>();
        }

        public const int MaximoDaLembranca = 2000, MaximoDeChamados = 200;
        /// Entre a virada da temporada e o primeiro jogo, o jogo ainda pode dar os numeros da que acabou.
        private const int DiasDaVirada = 120;
        /// Quantos por pedido: cada um pode ter umas vinte temporadas, e a ponte corta o que passa de 4000 respostas.
        private const int PorVez = 15;
        private readonly string pasta;
        private readonly object trava = new object();

        public Album(string pasta) { this.pasta = pasta; }

        private string Onde(string save)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) save = save.Replace(c, '_');
            return Path.Combine(pasta, save + ".json");
        }

        private Arquivo Ler(string save)
        {
            Arquivo a = Arquivos.Ler<Arquivo>(Onde(save));
            if (a.paginas == null) a.paginas = new List<Pagina>();
            if (a.lembrancas == null) a.lembrancas = new Dictionary<string, string>();
            if (a.chamados == null) a.chamados = new List<uint>();
            if (a.lidos == null) a.lidos = new Dictionary<string, string>();
            a.paginas.RemoveAll(delegate(Pagina p) { return p == null || p.j == null || p.titulos == null || Comeco(p.ano) == 0; });
            foreach (Pagina p in a.paginas) if (p.onze == null) p.onze = new List<Vaga>();
            return a;
        }

        private static string Chave(string ano, uint time) { return ano + "|" + time.ToString(CultureInfo.InvariantCulture); }

        /// O ano em que a temporada comeca: 2035 de "2035/36" e de "2035". 0 se nao for uma temporada.
        public static int Comeco(string ano)
        {
            Match m = Regex.Match(ano ?? "", @"^(\d{4})(/\d{2,4})?$");
            return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        }

        /// O ano em que ela acaba: 2036 de "2035/36".
        private static int Fim(string ano) { return Comeco(ano) + (ano.IndexOf('/') > 0 ? 1 : 0); }

        private static Pagina Achar(Arquivo a, string ano, uint time)
        {
            return a.paginas.Find(delegate(Pagina p) { return p.ano == ano && p.time == time; });
        }

        // ---------- a temporada de agora ----------

        /// A cada leitura. Nao poder guardar nunca atrapalha a leitura do jogo.
        public void Anotar(Retrato r)
        {
            if (!r.Hoje.HasValue || r.Save.Length == 0 || Comeco(r.Temporada) == 0) return;
            lock (trava)
                try
                {
                    Arquivo a = Ler(r.Save);
                    if (Juntar(a, r)) Arquivos.Escrever(Onde(r.Save), a);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }

        private static DateTime Dia(Pagina p)
        {
            DateTime d;
            return DateTime.TryParseExact(p.dia, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
        }

        /// Poe os numeros de hoje na pagina certa. Devolve se mudou alguma coisa.
        public static bool Juntar(Arquivo a, Retrato r)
        {
            DateTime hoje = r.Hoje.Value;
            // O save voltou: as temporadas que ainda nao comecaram nao existem mais.
            bool mudou = a.paginas.RemoveAll(delegate(Pagina x) { return Comeco(x.ano) > Comeco(r.Temporada); }) > 0;
            int jogos = r.N("GamesPlayedThisSeason");
            // Os amistosos contam no numero do time, mas nao no dos jogadores: a pagina so comeca no primeiro jogo de verdade.
            if (jogos <= 0 || !r.Fichas.Exists(delegate(Ficha f) { return f.EmprestadoAo == null && f.V("J") >= 1; })) return mudou;
            Pagina p = Achar(a, r.Temporada, r.Uid);
            if (p == null || p.jogos == 0)
            {
                Pagina antes = a.paginas.Find(delegate(Pagina x) { return x.time == r.Uid && x.jogos > 0 && Comeco(x.ano) == Comeco(r.Temporada) - 1; });
                if (antes != null && jogos >= antes.jogos && (hoje - Dia(antes)).TotalDays < DiasDaVirada) p = antes;
            }
            if (p == null) a.paginas.Add(p = new Pagina { ano = r.Temporada, time = r.Uid });
            else if (Dia(p) > hoje || (p.ano == r.Temporada && p.onze.Count > 0)) { p.j.Clear(); p.onze.Clear(); p.jogos = 0; a.lidos.Clear(); } // voltou para o meio desta temporada
            else if (jogos < p.jogos) return mudou; // o jogo ja zerou os numeros, e a temporada seguinte ainda nao comecou
            p.dia = hoje.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            p.jogos = jogos;
            p.clube = r.T("Club/Name");
            p.formacao = r.T("MostUsedFormation").Split(' ')[0];
            if (p.ano == r.Temporada) { p.liga = r.T("Division/Name"); p.posicao = r.N("LeaguePosition"); }
            for (int i = 0; i < r.Fichas.Count; i++)
            {
                Ficha f = r.Fichas[i];
                if (f.EmprestadoAo != null || f.V("J") < 1 || r.Uids[i] == 0) continue; // os numeros de quem esta emprestado sao do outro clube
                int idade;
                int.TryParse(r.Idades[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out idade);
                Por(p, new Jogador { uid = r.Uids[i], nome = f.Nome, idade = idade, grupo = f.Grupo, joga = Joga(r.Valores[i]), jogos = (int)f.V("J"), gols = (int)f.V("Gols"), assist = (int)f.V("Assist"),
                    semSofrer = f.Grupo == 0 ? (int)f.V("SemSofrer") : 0, melhor = (int)f.V("MelhorEmCampo"), nota = Analise.Corta(f.V("Nota")) }, true);
            }
            return true;
        }

        private static int Joga(Dictionary<string, int> v)
        {
            int bits = 0, n;
            for (int p = 0; p < Busca.Posicoes.GetLength(0) && v != null; p++) if (v.TryGetValue(Busca.Posicoes[p, 0], out n) && n >= Memoria.PosicaoBoa) bits |= 1 << p;
            return bits;
        }

        /// Um so por jogador: vale o que tem mais jogos. deHoje: e a leitura de agora, que vale sempre sobre a anterior dela.
        private static void Por(Pagina p, Jogador novo, bool deHoje)
        {
            int i = p.j.FindIndex(delegate(Jogador x) { return x.uid == novo.uid; });
            if (i < 0) { p.j.Add(novo); return; }
            Jogador velho = p.j[i];
            if (velho.tudo && novo.liga) { novo.jogos = velho.jogos; novo.gols = velho.gols; novo.nota = velho.nota; novo.tudo = true; }
            long taxa = novo.taxa >= 0 ? novo.taxa : velho.taxa;
            if (deHoje ? !velho.liga || novo.jogos >= velho.jogos : velho.liga || novo.jogos > velho.jogos) p.j[i] = novo;
            p.j[i].taxa = taxa;
            if (p.j[i].grupo < 0) { p.j[i].grupo = velho.grupo; p.j[i].joga = velho.joga; }
        }

        // ---------- as temporadas que ja passaram ----------

        private const string Empregos = "/JobHistory|ManagerHistoryYear,ManagerHistoryPosition,ManagerHistoryTrophies,ManagerHistoryTeam,ManagerHistoryTeam/UniqueId,ManagerHistoryTeam/Club,ManagerHistoryTeam/Club/Name,ManagerHistoryLeague/Name";
        private const string Carreira = "/CareerStatsPerSeason|SeasonYearLong,Team/UniqueId,Appearances,Goals,Assists,CleanSheets,PlayerOfTheMatchAwards,SeasonStatLeagueOnly/AverageRating,Fee";
        private const string Trofeus = "/HistoryHonours/HistoryHonoursList|Competition/Name,Competition/UniqueId,Winners/Years";

        /// Os itens de uma lista que veio pela ponte: "raiz#0/Prop".
        private static List<Func<string, string>> Itens(Dictionary<string, string> d, string pergunta)
        {
            string raiz = pergunta.Split('|')[0];
            var r = new List<Func<string, string>>();
            for (int i = 0; d.ContainsKey(raiz + "#" + i); i++)
            {
                string item = raiz + "#" + i + "/";
                r.Add(delegate(string s) { return Leitor.Pega(d, item + s); });
            }
            return r;
        }

        private static int Inteiro(string t)
        {
            int n;
            return int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private static string Texto(uint u) { return u.ToString(CultureInfo.InvariantCulture); }

        private static uint Uid(string t)
        {
            long n;
            return long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? unchecked((uint)n) : 0;
        }

        /// Pergunta ao jogo o que passou, junta com o que esta guardado e devolve tudo, da temporada mais nova para a mais antiga.
        public object Montar(Canal canal, Retrato r, IMemoria memoria)
        {
            lock (trava)
            {
                Arquivo a = Ler(r.Save);
                const string Clube = "jogo/" + Analise.OTime + "/Club/";
                var listas = new[] { "Squad|UniqueId", "PlayersOutOnLoan|UniqueId", "Icons|Person,Person/UniqueId", "Legends|Person,Person/UniqueId", "FavouredPersonel|Person,Person/UniqueId" };
                var perguntas = new List<string>(Array.ConvertAll(listas, delegate(string l) { return Clube + l; }));
                perguntas.Add("jogo/GameCurrentManager");
                perguntas.AddRange(Leitor.Parado);
                Dictionary<string, string> geral = canal.Perguntar(perguntas);
                Leitor.ConferirParado(geral);
                string tecnico = Leitor.Pega(geral, "jogo/GameCurrentManager");
                var donos = new Dictionary<Pagina, Dono>();
                if (tecnico.StartsWith("pessoa:", StringComparison.Ordinal)) LerEmpregos(canal, a, tecnico, r, donos);

                var gente = new Dictionary<uint, int>(); // UID e numero no jogo
                for (int i = 0; i < r.Uids.Count; i++) gente[r.Uids[i]] = r.Pessoas[i];
                foreach (string l in listas)
                {
                    string raiz = Clube + l.Split('|')[0];
                    for (int i = 0; geral.ContainsKey(raiz + "#" + i); i++)
                    {
                        bool dentro = l.IndexOf("Person,", StringComparison.Ordinal) > 0;
                        string pessoa = Leitor.Pega(geral, raiz + "#" + i + (dentro ? "/Person" : ""));
                        uint uid = Uid(Leitor.Pega(geral, raiz + "#" + i + (dentro ? "/Person/UniqueId" : "/UniqueId")));
                        if (uid != 0 && pessoa.StartsWith("pessoa:", StringComparison.Ordinal)) gente[uid] = Inteiro(pessoa.Substring(7));
                    }
                }
                var achados = new List<Nomeado>();
                if (a.chamados.Count > 0) foreach (Nomeado n in memoria.Nomes()) // demora: so se precisar
                {
                    if (!a.chamados.Contains(n.Uid)) continue;
                    gente[n.Uid] = n.Indice;
                    achados.Add(n);
                }
                LerOsPrincipais(canal, donos, gente, r);
                LerCarreiras(canal, a, gente, r, memoria);
                Guardar(r.Save, a);

                a.paginas.Sort(delegate(Pagina x, Pagina y) { int c = Comeco(y.ano).CompareTo(Comeco(x.ano)); return c != 0 ? c : string.CompareOrdinal(y.dia, x.dia); });
                List<object> chamados = achados.ConvertAll(delegate(Nomeado n) { return Paineis.D("uid", n.Uid, "nome", n.Nome, "temporadas", a.paginas.FindAll(delegate(Pagina p) { return p.j.Exists(delegate(Jogador x) { return x.uid == n.Uid; }); }).Count) as object; });
                return Paineis.D("chamados", chamados, "paginas", a.paginas.ConvertAll(delegate(Pagina p)
                {
                    string texto;
                    a.lembrancas.TryGetValue(Chave(p.ano, p.time), out texto);
                    return Paineis.D("ano", p.ano, "time", p.time, "clube", p.clube, "liga", p.liga, "posicao", p.posicao, "jogos", p.jogos, "formacao", p.formacao, "aberta", p.ano == r.Temporada && p.time == r.Uid,
                        "titulos", p.titulos, "j", p.j, "onze", p.onze, "lembranca", texto ?? "");
                }));
            }
        }

        /// As temporadas do tecnico: o time, a liga, a posicao final e os titulos.
        private static void LerEmpregos(Canal canal, Arquivo a, string tecnico, Retrato r, Dictionary<Pagina, Dono> donos)
        {
            Dictionary<string, string> d = canal.Perguntar(new[] { tecnico + Empregos });
            var minhas = new Dictionary<string, List<Pagina>>(); // por clube
            var quantos = new Dictionary<Pagina, int>();
            foreach (Func<string, string> e in Itens(d, tecnico + Empregos))
            {
                string ano = e("ManagerHistoryYear"), clube = e("ManagerHistoryTeam/Club");
                uint time = Uid(e("ManagerHistoryTeam/UniqueId"));
                // Sem clube e uma selecao: os numeros de la nao sao de temporada.
                if (Comeco(ano) == 0 || time == 0 || !clube.StartsWith("clube:", StringComparison.Ordinal)) continue;
                Pagina p = Achar(a, ano, time);
                if (p == null) a.paginas.Add(p = new Pagina { ano = ano, time = time });
                p.clube = e("ManagerHistoryTeam/Club/Name");
                if (e("ManagerHistoryLeague/Name").Length > 0) p.liga = e("ManagerHistoryLeague/Name");
                // "1st" ou "1º"; um traco enquanto a temporada nao acabou.
                Match m = Regex.Match(e("ManagerHistoryPosition"), @"\d+");
                if (m.Success) p.posicao = Inteiro(m.Value);
                if (!minhas.ContainsKey(clube)) minhas[clube] = new List<Pagina>();
                minhas[clube].Add(p);
                donos[p] = new Dono { Clube = clube, Time = e("ManagerHistoryTeam") };
                quantos[p] = Inteiro(e("ManagerHistoryTrophies"));
            }
            if (minhas.Count == 0) return;
            var perguntas = new List<string>();
            foreach (string clube in minhas.Keys) perguntas.AddRange(new[] { clube + Trofeus, clube + "/MainTeam" });
            d = canal.Perguntar(perguntas);
            // O jogo so guarda os principais do time de cima.
            foreach (Pagina p in new List<Pagina>(donos.Keys)) if (donos[p].Time.Length == 0 || Leitor.Pega(d, donos[p].Clube + "/MainTeam") != donos[p].Time) donos.Remove(p);
            foreach (KeyValuePair<string, List<Pagina>> c in minhas)
            {
                var ganhos = new List<Trofeu>();
                foreach (Func<string, string> t in Itens(d, c.Key + Trofeus))
                {
                    var g = new Trofeu { Nome = t("Competition/Name"), Uid = Uid(t("Competition/UniqueId")) };
                    foreach (Match m in Regex.Matches(t("Winners/Years"), @"\d{4}")) g.Anos.Add(Inteiro(m.Value));
                    if (g.Nome.Length > 0 && g.Anos.Count > 0) ganhos.Add(g);
                }
                if (ganhos.Count > 0) Repartir(ganhos, c.Value, delegate(Pagina p) { return quantos[p]; });
            }
        }

        /// De quem e uma pagina: "clube:12" e "time:5".
        private class Dono
        {
            public string Clube, Time;
            public string NoAno(int ano) { return Clube + "@" + ano.ToString(CultureInfo.InvariantCulture) + "@" + Time.Substring(5) + "/AllTimeBestXI/AllTimeBestXI"; }
        }

        private const string Principais = "Squad|UniqueId,Name,BestXIAppearances,BestXIGoals,BestXIRating,BestXIPosition/Position", Anos = "SeasonList|PropertyValue", EmCampo = "Team|Position";

        /// Os 18 principais das temporadas que acabaram, uma vez so por temporada: o passado nao muda. Um mod antigo nao responde, e o album fica como era.
        private static void LerOsPrincipais(Canal canal, Dictionary<Pagina, Dono> donos, Dictionary<uint, int> gente, Retrato r)
        {
            var faltam = new List<Pagina>();
            foreach (Pagina p in donos.Keys) if (p.onze.Count == 0 && p.ano != r.Temporada) faltam.Add(p);
            if (faltam.Count == 0) return;
            // Num ano que ele nao tem, o jogo responde com os de todos os tempos: por isso so os da lista.
            var perguntas = new List<string>();
            foreach (Pagina p in faltam) if (!perguntas.Contains(donos[p].NoAno(0) + Anos)) perguntas.Add(donos[p].NoAno(0) + Anos);
            Dictionary<string, string> d = canal.Perguntar(perguntas);
            faltam.RemoveAll(delegate(Pagina p) { return !Itens(d, donos[p].NoAno(0) + Anos).Exists(delegate(Func<string, string> x) { return Inteiro(x("PropertyValue")) == Comeco(p.ano); }); });
            for (int i = 0; i < faltam.Count; i += PorVez)
            {
                List<Pagina> estas = faltam.GetRange(i, Math.Min(PorVez, faltam.Count - i));
                perguntas = estas.ConvertAll(delegate(Pagina p) { return donos[p].NoAno(Comeco(p.ano)) + Principais; });
                perguntas.AddRange(estas.ConvertAll(delegate(Pagina p) { return donos[p].NoAno(Comeco(p.ano)) + EmCampo; }));
                d = canal.Perguntar(perguntas);
                foreach (Pagina p in estas)
                {
                    string raiz = donos[p].NoAno(Comeco(p.ano)) + "Squad#";
                    List<Func<string, string>> quem = Itens(d, donos[p].NoAno(Comeco(p.ano)) + Principais), campo = Itens(d, donos[p].NoAno(Comeco(p.ano)) + EmCampo);
                    for (int k = 0; k < quem.Count; k++)
                    {
                        uint uid = Uid(quem[k]("UniqueId"));
                        string pessoa = Leitor.Pega(d, raiz + k);
                        double nota;
                        double.TryParse(quem[k]("BestXIRating"), NumberStyles.Float, CultureInfo.InvariantCulture, out nota);
                        var novo = new Jogador { uid = uid, nome = quem[k]("Name"), jogos = Inteiro(quem[k]("BestXIAppearances")), gols = Inteiro(quem[k]("BestXIGoals")), nota = nota > 0 ? Analise.Corta(nota) : 0, liga = true, tudo = true };
                        if (uid == 0 || novo.jogos < 1) continue;
                        if (pessoa.StartsWith("pessoa:", StringComparison.Ordinal)) gente[uid] = Inteiro(pessoa.Substring(7));
                        int bits = Inteiro(quem[k]("BestXIPosition/Position")), pos = Posicao(bits);
                        // So a lista do campo diz de que lado joga cada zagueiro ou volante; ela vem na mesma ordem.
                        if (k < campo.Count && Posicao(Inteiro(campo[k]("Position"))) == pos) bits = Inteiro(campo[k]("Position"));
                        if (k < 11 && pos >= 0) p.onze.Add(new Vaga { uid = uid, pos = pos, lado = (bits & 0x100000) != 0 ? -1 : (bits & 0x200000) != 0 ? 1 : 0 });
                        if (pos >= 0) { novo.joga = 1 << pos; novo.grupo = Setor(pos); }
                        PorPrincipal(p, novo);
                    }
                }
            }
        }

        private static void PorPrincipal(Pagina p, Jogador novo)
        {
            Jogador velho = p.j.Find(delegate(Jogador x) { return x.uid == novo.uid; });
            if (velho == null) { p.j.Add(novo); return; }
            if (!velho.liga) return; // o app acompanhou: ja conta tudo, e tem as assistencias
            velho.jogos = novo.jogos; velho.gols = novo.gols; velho.nota = novo.nota; velho.tudo = true;
            if (velho.grupo < 0) { velho.grupo = novo.grupo; velho.joga = novo.joga; }
        }

        /// A linha de Busca.Posicoes do numero que o jogo da para a posicao, um bit por posicao; -1 se nao vier nenhuma.
        public static int Posicao(int bits)
        {
            if ((bits & 1) != 0) return 0;
            for (int i = 0; i < Rotulos.Posicoes.GetLength(0); i++)
                if ((bits >> (int)Rotulos.Posicoes[i, 2] & 1) != 0) for (int k = 0; k < Busca.Posicoes.GetLength(0); k++) if (Busca.Posicoes[k, 0] == (string)Rotulos.Posicoes[i, 0]) return k;
            return -1;
        }

        /// O mesmo de Ficha.Grupo, pela linha de Busca.Posicoes.
        private static int Setor(int pos) { return pos == 0 ? 0 : pos <= 5 ? 1 : pos <= 10 ? 2 : 3; }

        public class Trofeu { public string Nome; public uint Uid; public List<int> Anos = new List<int>(); }

        /// As tacas jogadas no comeco da temporada: a Supercopa da Europa e a Intercontinental.
        private static readonly uint[] DoComeco = { 1301397, 2000321669 };

        /// O jogo so da o ano de cada titulo, e 2034 pode ser o fim de 2033/34 (a liga) ou o comeco de 2034/35 (uma supercopa de agosto).
        /// Ele tambem conta quantos titulos cada temporada teve: vale a divisao que mais se aproxima dessas contas.
        public static void Repartir(List<Trofeu> ganhos, List<Pagina> paginas, Func<Pagina, int> quantos)
        {
            List<Trofeu> duvida = ganhos.FindAll(delegate(Trofeu t) { return paginas.Exists(delegate(Pagina p) { return t.Anos.Contains(Comeco(p.ano)) || t.Anos.Contains(Fim(p.ano)); }); });
            if (duvida.Count > 14) duvida.RemoveRange(14, duvida.Count - 14);
            int padrao = 0, melhor = 0, menos = int.MaxValue;
            for (int i = 0; i < duvida.Count; i++) if (Array.IndexOf(DoComeco, duvida[i].Uid) >= 0) padrao |= 1 << i;
            for (int m = 0; m < 1 << duvida.Count; m++)
            {
                int erro = 0;
                foreach (Pagina p in paginas)
                {
                    int n = 0;
                    for (int i = 0; i < duvida.Count; i++) if (duvida[i].Anos.Contains((m >> i & 1) != 0 ? Comeco(p.ano) : Fim(p.ano))) n++;
                    erro += 100 * Math.Abs(n - quantos(p));
                }
                for (int x = m ^ padrao; x != 0; x &= x - 1) erro++;
                if (erro < menos) { menos = erro; melhor = m; }
            }
            foreach (Pagina p in paginas)
            {
                p.titulos = new List<string>();
                for (int i = 0; i < duvida.Count; i++) if (duvida[i].Anos.Contains((melhor >> i & 1) != 0 ? Comeco(p.ano) : Fim(p.ano))) p.titulos.Add(duvida[i].Nome);
            }
        }

        private static void LerCarreiras(Canal canal, Arquivo a, Dictionary<uint, int> gente, Retrato r, IMemoria memoria)
        {
            var uids = new List<uint>(gente.Keys);
            uids.RemoveAll(delegate(uint u) { string quando; return a.lidos.TryGetValue(Texto(u), out quando) && quando == r.Temporada; });
            for (int i = 0; i < uids.Count; i += PorVez)
            {
                List<uint> estes = uids.GetRange(i, Math.Min(PorVez, uids.Count - i));
                var perguntas = new List<string>(Leitor.Parado);
                foreach (uint u in estes)
                {
                    string eu = "pessoa:" + gente[u].ToString(CultureInfo.InvariantCulture);
                    perguntas.AddRange(new[] { eu + "/Name", eu + "/Age", eu + "/UniqueId", eu + Carreira });
                }
                Dictionary<string, string> d = canal.Perguntar(perguntas);
                Leitor.ConferirParado(d);
                foreach (uint u in estes)
                {
                    string eu = "pessoa:" + gente[u].ToString(CultureInfo.InvariantCulture);
                    if (Uid(Leitor.Pega(d, eu + "/UniqueId")) != u) continue; // o save mudou desde a leitura
                    DeUm(a, u, Leitor.Pega(d, eu + "/Name"), Inteiro(Leitor.Pega(d, eu + "/Age")), Itens(d, eu + Carreira), r, memoria.Valores(u));
                    a.lidos[Texto(u)] = r.Temporada;
                }
            }
        }

        /// As temporadas de um jogador que tem pagina. Elas vem da mais nova para a mais antiga.
        private static void DeUm(Arquivo a, uint uid, string nome, int idade, List<Func<string, string>> linhas, Retrato r, Dictionary<string, int> valores)
        {
            var f = new Ficha();
            Analise.Classificar(f, valores);
            var chegou = new HashSet<uint>(); // de cada time, so a primeira vez conta como contratacao
            for (int i = linhas.Count - 1; i >= 0; i--)
            {
                string ano = linhas[i]("SeasonYearLong");
                uint time = Uid(linhas[i]("Team/UniqueId"));
                bool primeira = time != 0 && chegou.Add(time);
                int jogos = Inteiro(linhas[i]("Appearances"));
                Pagina p = Achar(a, ano, time);
                if (p == null) continue;
                int naEpoca = idade > 0 ? idade - Math.Max(0, Comeco(r.Temporada) - Comeco(ano)) : 0;
                if (jogos < 1)
                {
                    foreach (Jogador x in p.j) if (x.uid == uid && x.idade == 0) x.idade = naEpoca; // so jogou nas copas
                    continue;
                }
                double nota;
                double.TryParse(linhas[i]("SeasonStatLeagueOnly/AverageRating"), NumberStyles.Float, CultureInfo.InvariantCulture, out nota);
                string taxa = linhas[i]("Fee");
                Por(p, new Jogador { uid = uid, nome = nome, idade = naEpoca, grupo = f.Grupo, joga = Joga(valores), jogos = jogos,
                    gols = Inteiro(linhas[i]("Goals")), assist = Inteiro(linhas[i]("Assists")), semSofrer = f.Grupo == 0 ? Inteiro(linhas[i]("CleanSheets")) : 0, melhor = Inteiro(linhas[i]("PlayerOfTheMatchAwards")),
                    nota = nota > 0 ? Analise.Corta(nota) : 0, taxa = primeira && taxa.Length > 0 ? Math.Max(-1, Inteiro(taxa)) : -1, liga = true }, false);
            }
        }

        // ---------- o que a pessoa escolhe ----------

        private void Guardar(string save, Arquivo a)
        {
            try { Arquivos.Escrever(Onde(save), a); }
            catch (IOException e) { throw new Recusa("não consegui guardar o álbum: " + e.Message); }
            catch (UnauthorizedAccessException e) { throw new Recusa("não consegui guardar o álbum: " + e.Message); }
        }

        /// q: { ano, time, texto } escreve a lembranca de uma temporada; { uid, sim } chama ou tira quem ja saiu do clube.
        public object Mudar(string save, Dictionary<string, object> q)
        {
            lock (trava)
            {
                Arquivo a = Ler(save);
                object v;
                if (q.TryGetValue("texto", out v))
                {
                    string texto = (v as string ?? "").Trim(), ano = q["ano"] as string;
                    uint time = Convert.ToUInt32(q["time"], CultureInfo.InvariantCulture);
                    if (Achar(a, ano, time) == null) throw new Recusa("essa temporada não está no álbum. Abra o álbum de novo");
                    if (texto.Length > MaximoDaLembranca) throw new Recusa("a lembrança pode ter até " + MaximoDaLembranca + " letras");
                    if (texto.Length == 0) a.lembrancas.Remove(Chave(ano, time)); else a.lembrancas[Chave(ano, time)] = texto;
                }
                else
                {
                    uint uid = Convert.ToUInt32(q["uid"], CultureInfo.InvariantCulture);
                    a.chamados.Remove(uid);
                    a.lidos.Remove(Texto(uid));
                    if (true.Equals(q["sim"]))
                    {
                        if (a.chamados.Count >= MaximoDeChamados) throw new Recusa("cabem " + MaximoDeChamados + " ex-jogadores no álbum. Tire algum antes");
                        a.chamados.Add(uid);
                    }
                    else foreach (Pagina p in a.paginas) p.j.RemoveAll(delegate(Jogador x) { return x.uid == uid && x.liga && !x.tudo; });
                }
                Guardar(save, a);
                return Paineis.D("certo", true);
            }
        }
    }
}
