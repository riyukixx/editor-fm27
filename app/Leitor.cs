// Junta o que a analise precisa: os numeros vem do jogo, pela ponte, e a funcao de cada um vem das posicoes na memoria. So le.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace EditorInGame
{
    /// Tudo que foi lido de uma vez, para as telas mostrarem sem perguntar de novo.
    internal class Retrato
    {
        public string Save = "", Dia = "", Hora = "";
        /// A temporada como o jogo escreve ("2035/36"), e o UID do time do usuario.
        public string Temporada = "";
        public uint Uid;
        public DateTime? Hoje;
        public int Faltam;
        /// O dinheiro na moeda escolhida no FM: quanto vale uma libra, e como o jogo escreve 50 libras.
        public double Cambio = 1;
        public string Moeda = "£ 50";
        /// O numero no jogo e o UID de cada um de Fichas, na mesma ordem.
        public readonly List<int> Pessoas = new List<int>();
        public readonly List<uint> Uids = new List<uint>();
        /// Na mesma ordem de Fichas: a idade e a posicao como o jogo escreve, se esta lesionado e os valores na memoria (null se nao deu).
        public readonly List<string> Idades = new List<string>(), Posicoes = new List<string>();
        public readonly List<bool> Lesionados = new List<bool>();
        public readonly List<Dictionary<string, int>> Valores = new List<Dictionary<string, int>>();
        /// As ligas ja lidas, pelo numero de um clube de cada uma; a do usuario e MinhaLiga. Vazio ate ele pedir.
        public readonly Dictionary<int, LigaLida> Ligas = new Dictionary<int, LigaLida>();
        public const int MinhaLiga = -1;
        public string SemFuncao; // por que nao deu para ler as posicoes, ou null
        public readonly Dictionary<string, string> Time = new Dictionary<string, string>();
        public readonly List<int> Ultimos = new List<int>();
        public readonly List<Ficha> Fichas = new List<Ficha>(); // todos, tambem os emprestados
        public readonly List<Ficha> DoTime = new List<Ficha>(); // so quem joga aqui
        /// O time B, o Sub-19 e os outros times do clube: a referencia ("time:12") e o nome. Os jogadores deles so sao lidos quando a pessoa pede.
        public readonly List<KeyValuePair<string, string>> Outros = new List<KeyValuePair<string, string>>();
        public readonly Dictionary<string, Retrato> Lidos = new Dictionary<string, Retrato>();

        public string T(string s)
        {
            string t;
            return Time.TryGetValue(s, out t) && t.Length > 0 ? t : "-";
        }

        public int N(string s)
        {
            int n;
            return int.TryParse(T(s), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }
    }

    /// Quem joga numa liga, para comparar.
    internal class LigaLida
    {
        public string Nome = "";
        /// Quantos jogos um time dela ja fez.
        public int Jogos;
        public List<Ficha> Fichas = new List<Ficha>();
    }

    internal static class Leitor
    {
        private const string Jogo = "jogo/", ItensDoElenco = Jogo + Analise.OTime + "/Players", TimesDoClube = Jogo + Analise.OTime + "/Club/Teams";
        private const string DeQuem = "OnLoanFrom/Name", PraQuem = "LoanClub/Name", Idade = "Age", Posicao = "PositionCombinedString", Lesionado = "IsInjured";

        /// preparar: acha os jogadores na memoria e devolve null, ou por que nao deu.
        /// posicoes: os valores de um jogador na memoria, pelo UID, ou null se nao der para ler.
        public static Retrato Ler(Canal canal, Func<string> preparar, Func<uint, Dictionary<string, int>> posicoes)
        {
            var r = new Retrato();
            var perguntas = new List<string> { TimesDoClube + "|Name,UniqueId", DoTime("UniqueId"), ItensDoElenco + "|UniqueId", DoTime(Temporada), Jogo + "GameName", Jogo + "CurrentGameDate", Processando, Salvando };
            foreach (string s in Analise.DoTime) perguntas.Add(DoTime(s));
            Dictionary<string, string> geral = canal.Perguntar(perguntas);
            ConferirParado(geral);
            foreach (string s in Analise.DoTime) r.Time[s] = Pega(geral, DoTime(s));
            r.Save = Entre(Pega(geral, Jogo + "GameName"), '"');
            long meu;
            r.Temporada = Pega(geral, DoTime(Temporada));
            r.Uid = long.TryParse(Pega(geral, DoTime("UniqueId")), out meu) ? unchecked((uint)meu) : 0;
            r.Hoje = Conferencia.Dia(Pega(geral, Jogo + "CurrentGameDate"));
            r.Dia = r.Hoje.HasValue ? r.Hoje.Value.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture) : "";
            r.Hora = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            int n;
            for (int i = 0; geral.ContainsKey(DoTime("RecentFormValuesAllComps") + "#" + i); i++)
                if (int.TryParse(geral[DoTime("RecentFormValuesAllComps") + "#" + i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) r.Ultimos.Add(n);

            for (int i = 0; geral.ContainsKey(TimesDoClube + "#" + i); i++)
            {
                string time = geral[TimesDoClube + "#" + i], nome = Pega(geral, TimesDoClube + "#" + i + "/Name");
                if (time.StartsWith("time:", StringComparison.Ordinal) && nome.Length > 0 && Pega(geral, TimesDoClube + "#" + i + "/UniqueId") != Pega(geral, DoTime("UniqueId"))) r.Outros.Add(new KeyValuePair<string, string>(time, nome));
            }

            int quantos;
            if (!int.TryParse(Pega(geral, ItensDoElenco), out quantos) || quantos == 0)
                throw new Recusa("O jogo não informou o seu elenco. Carregue um save em que você tenha um clube e clique em Atualizar números.");
            var pessoas = new List<string>();
            var uids = new List<uint>();
            // Sem isto, a tela mostraria um time pela metade como se fosse o certo.
            if (r.T("GamesPlayedThisSeason") == "-") throw new Recusa("O jogo não respondeu os números do time. Clique em Atualizar números de novo.");
            perguntas.Clear();
            perguntas.Add(Processando);
            perguntas.Add(Salvando);
            JuntarPessoas(geral, ItensDoElenco, pessoas, uids, perguntas);
            // Demora alguns segundos: anda junto com as perguntas.
            Task<string> memoria = Task.Factory.StartNew(preparar, TaskCreationOptions.LongRunning);
            Dictionary<string, string> deles;
            try { deles = canal.Perguntar(perguntas); }
            finally { memoria.Wait(); }
            r.SemFuncao = memoria.Result;
            ConferirParado(deles); // pode ter comecado a andar durante a leitura
            Preencher(r, deles, pessoas, uids, posicoes, r.T("Club/Name"), r.T("Name"), true);
            if (r.Fichas.Count == 0) throw new Recusa("O jogo não respondeu os números do elenco. Tente atualizar de novo.");
            LerMoeda(canal, r);
            return r;
        }

        /// Um dos r.Outros, com quem joga nele. Fica guardado ate a proxima atualizacao.
        public static Retrato OutroTime(Canal canal, Retrato r, string time, Func<uint, Dictionary<string, int>> posicoes)
        {
            Retrato dele;
            if (r.Lidos.TryGetValue(time, out dele)) return dele;
            if (!r.Outros.Exists(delegate(KeyValuePair<string, string> o) { return o.Key == time; })) return null;
            dele = new Retrato();
            string itens = time + "/Players";
            var pessoas = new List<string>();
            var uids = new List<uint>();
            var perguntas = new List<string> { Processando, Salvando };
            Dictionary<string, string> geral = canal.Perguntar(new[] { itens + "|UniqueId", time + "/Name", time + "/Club/Name", Processando, Salvando });
            ConferirParado(geral);
            if (!geral.ContainsKey(itens)) throw new Recusa("O jogo não informou os jogadores desse time. Tente de novo.");
            JuntarPessoas(geral, itens, pessoas, uids, perguntas);
            Dictionary<string, string> deles = canal.Perguntar(perguntas);
            ConferirParado(deles);
            Preencher(dele, deles, pessoas, uids, posicoes, Pega(geral, time + "/Club/Name"), Pega(geral, time + "/Name"), false);
            r.Lidos[time] = dele;
            return dele;
        }

        private static void JuntarPessoas(Dictionary<string, string> geral, string itens, List<string> pessoas, List<uint> uids, List<string> perguntas)
        {
            int quantos;
            int.TryParse(Pega(geral, itens), out quantos);
            for (int i = 0; i < quantos; i++)
            {
                string pessoa = Pega(geral, itens + "#" + i);
                long uid;
                if (!pessoa.StartsWith("pessoa:", StringComparison.Ordinal)) continue;
                pessoas.Add(pessoa);
                uids.Add(long.TryParse(Pega(geral, itens + "#" + i + "/UniqueId"), out uid) ? unchecked((uint)uid) : 0);
                foreach (string s in new[] { "Name", DeQuem, PraQuem, Idade, Posicao, Lesionado }) perguntas.Add(pessoa + "/" + s);
                PerguntarNumeros(perguntas, pessoa);
            }
        }

        /// clube e time: os nomes de quem empresta. comNumeros: quem nao tem os numeros da temporada fica de fora; um garoto do Sub-19 pode nao ter.
        private static void Preencher(Retrato r, Dictionary<string, string> deles, List<string> pessoas, List<uint> uids, Func<uint, Dictionary<string, int>> posicoes, string clube, string time, bool comNumeros)
        {
            var vezes = new Dictionary<string, int>();
            foreach (string p in pessoas) { string s = Pega(deles, p + "/Name"); vezes[s] = vezes.ContainsKey(s) ? 2 : 1; }
            for (int i = 0; i < pessoas.Count; i++)
            {
                Ficha f = Numeros(deles, pessoas[i]);
                if (comNumeros && !f.N.ContainsKey("Min")) { r.Faltam++; continue; }
                string nome = Pega(deles, pessoas[i] + "/Name"), deQuem = Pega(deles, pessoas[i] + "/" + DeQuem), praQuem = Pega(deles, pessoas[i] + "/" + PraQuem);
                f.Nome = nome.Length == 0 ? "UID " + uids[i] : vezes[nome] == 1 ? nome : nome + ", " + Pega(deles, pessoas[i] + "/" + Idade) + " anos, " + Pega(deles, pessoas[i] + "/" + Posicao);
                Dictionary<string, int> valores = posicoes(uids[i]);
                Analise.Classificar(f, valores);
                f.Pessoa = int.Parse(pessoas[i].Substring(7), CultureInfo.InvariantCulture);
                if (deQuem.Length > 0 && (deQuem == clube || deQuem == time)) f.EmprestadoAo = praQuem.Length > 0 ? praQuem : "outro clube";
                r.Fichas.Add(f);
                r.Pessoas.Add(f.Pessoa);
                r.Uids.Add(uids[i]);
                r.Idades.Add(Pega(deles, pessoas[i] + "/" + Idade));
                r.Posicoes.Add(Pega(deles, pessoas[i] + "/" + Posicao));
                r.Lesionados.Add(Pega(deles, pessoas[i] + "/" + Lesionado).ToLowerInvariant() == "true");
                r.Valores.Add(valores);
                if (f.EmprestadoAo == null) r.DoTime.Add(f);
            }
        }

        private static void LerMoeda(Canal canal, Retrato r)
        {
            double cambio;
            Dictionary<string, string> m = canal.Mandar(new[] { "moeda\t50" });
            if (!double.TryParse(Pega(m, "info:cambio"), NumberStyles.Float, CultureInfo.InvariantCulture, out cambio) || cambio <= 0) return; // mod de antes da edicao
            r.Cambio = cambio;
            r.Moeda = Pega(m, "moeda:50");
        }

        /// As perguntas com os numeros da temporada de uma pessoa.
        public static void PerguntarNumeros(List<string> perguntas, string pessoa)
        {
            for (int k = 0; k < Analise.Numeros.GetLength(0); k++) perguntas.Add(pessoa + "/" + Analise.Pergunta(k));
        }

        public static Ficha Numeros(Dictionary<string, string> respostas, string pessoa)
        {
            var f = new Ficha();
            double v;
            for (int k = 0; k < Analise.Numeros.GetLength(0); k++)
                if (double.TryParse(Pega(respostas, pessoa + "/" + Analise.Pergunta(k)), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) f.N[Analise.Numeros[k, 0]] = v;
            return f;
        }

        private const string Processando = Jogo + "GameProcessing", Salvando = Jogo + "GameSaving", Temporada = "Division/SeasonName";
        /// O que perguntar junto para ConferirParado.
        public static readonly string[] Parado = { Processando, Salvando };

        /// Com os dias passando, cada numero viria de um momento diferente.
        public static void ConferirParado(Dictionary<string, string> respostas)
        {
            bool salvando = Pega(respostas, Salvando).ToLowerInvariant() == "true";
            if (salvando || Pega(respostas, Processando).ToLowerInvariant() == "true")
                throw new Recusa("O jogo está " + (salvando ? "salvando" : "passando os dias") + ". Espere ele parar e clique em Atualizar números.");
        }

        private static string DoTime(string s) { return Jogo + Analise.OTime + "/" + s; }

        public static string Pega(Dictionary<string, string> d, string k)
        {
            string v;
            return d.TryGetValue(k, out v) ? v : "";
        }

        private static string Entre(string t, char marca)
        {
            int a = t.IndexOf(marca), b = t.LastIndexOf(marca);
            return b > a ? t.Substring(a + 1, b - a - 1) : t;
        }
    }

    /// O que o app precisa da memoria do jogo. O teste usa uma de mentira.
    internal interface IMemoria
    {
        /// Procura tudo de novo. Devolve null, ou o motivo de nao dar.
        string Preparar(string build);
        /// Os mapas aprovados para esta versao, ou null se a memoria nao estiver pronta.
        Mapas Mapas { get; }
        /// O que esta na memoria de um jogador, ou null.
        Dictionary<string, int> Valores(uint uid);
        Dictionary<string, int> Contrato(uint uid);
        /// Valor, Situacao e Preco: o que se souber dele. Vazio sem o mapa do mercado.
        Dictionary<string, int> Mercado(uint uid);
        /// Todos os jogadores do save, com nome, idade, CA, PA, posicoes e contrato.
        List<Nomeado> Nomes();
        /// Os garotos ja criados para a proxima fornada da base, de todos os clubes. Null sem o mapa da fornada.
        List<Garoto> Fornada();
        /// UID e numero no jogo de cada clube.
        Dictionary<uint, int> Clubes();
        /// As ultimas linhas do registro de edicoes do mod, da mais antiga para a mais nova.
        List<string> Registro(int quantas);
    }
    /// A memoria do FM vista de fora, so para leitura. Usa os mapas aprovados que o instalador pos junto do mod.
    internal class MemoriaDoJogo : IMemoria
    {
        private readonly object trava = new object();
        private Memoria memoria;
        private List<Nomeado> nomes;
        private string registro;

        public Mapas Mapas { get; private set; }

        public string Preparar(string build)
        {
            lock (trava)
                try
                {
                    // Entre uma leitura e outra o jogo pode ter trocado de save, ou alguem mudou de lugar: procura sempre de novo.
                    Soltar();
                    return Abrir(build);
                }
                catch (System.ComponentModel.Win32Exception) { return "o Windows não deixou ler a memória do FM"; } // FM aberto como administrador, ou fechando
                catch (InvalidOperationException) { return "o FM fechou"; }
        }

        private string Abrir(string build)
        {
            Process[] fm = Process.GetProcessesByName("fm");
            if (fm.Length != 1) return "o FM não está aberto";
            ulong modulo = 0;
            foreach (ProcessModule m in fm[0].Modules)
                if (string.Equals(m.ModuleName, "game_plugin.dll", StringComparison.OrdinalIgnoreCase)) modulo = (ulong)m.BaseAddress.ToInt64();
            string mods = Path.Combine(Path.GetDirectoryName(fm[0].MainModule.FileName), "BepInEx"), pasta = Path.Combine(mods, "plugins", "EditorInGame");
            registro = Path.Combine(mods, "editoringame", "edicoes.log");
            if (modulo == 0 || !File.Exists(Path.Combine(pasta, "mapa.json"))) return "falta o mapa do mod";
            Mapas mapas = Mapas.Carregar(pasta, build);
            if (!mapas.Serve) return "o FM foi atualizado e o mapa ainda é do anterior";
            Memoria nova = mapas.Abrir(modulo, fm[0].Id, true);
            nova.ParaFiltrar = Rotulos.Buscaveis;
            if (mapas.Fornada != null) { nova.Fornada = mapas.Fornada; nova.TipoDaFornada = modulo + mapas.Fornada.Tipo; }
            nova.Procurar();
            if (nova.Erro != null) { string erro = nova.Erro; nova.Fechar(); return erro; }
            memoria = nova;
            Mapas = mapas;
            return null;
        }

        private void Soltar()
        {
            if (memoria != null) memoria.Fechar();
            memoria = null;
            nomes = null;
            Mapas = null;
        }

        public Dictionary<string, int> Valores(uint uid)
        {
            lock (trava)
            {
                ulong onde = memoria == null ? 0 : memoria.Onde(uid);
                return onde != 0 && memoria.AindaEh(uid, onde) ? memoria.LerAtributos(onde) : null;
            }
        }

        public Dictionary<string, int> Contrato(uint uid)
        {
            lock (trava)
            {
                ulong onde = memoria == null || memoria.Mapa.Contrato.Count == 0 ? 0 : memoria.Onde(uid);
                return onde != 0 && memoria.AindaEh(uid, onde) ? memoria.LerContrato(uid, onde) : null;
            }
        }

        public Dictionary<string, int> Mercado(uint uid)
        {
            var r = new Dictionary<string, int>();
            lock (trava)
            {
                ulong onde = memoria == null || memoria.Mercado == null ? 0 : memoria.Onde(uid);
                if (onde == 0 || !memoria.AindaEh(uid, onde)) return r;
                int? valor = memoria.LerValor(uid, onde);
                if (valor.HasValue) r["Valor"] = valor.Value;
                Dictionary<string, int> m = memoria.LerMercado(uid, onde);
                if (m != null) foreach (string c in new[] { "Situacao", "Preco" }) r[c] = m[c];
            }
            return r;
        }

        public List<Nomeado> Nomes()
        {
            lock (trava)
            {
                if (nomes == null && memoria != null) nomes = memoria.LerNomes();
                return nomes ?? new List<Nomeado>();
            }
        }

        public List<Garoto> Fornada()
        {
            lock (trava) return memoria == null || memoria.Fornada == null ? null : memoria.LerFornada();
        }

        public Dictionary<uint, int> Clubes()
        {
            lock (trava) return memoria == null || memoria.Clube == null ? new Dictionary<uint, int>() : memoria.IndicesDosClubes();
        }

        public List<string> Registro(int quantas)
        {
            var r = new List<string>();
            if (registro == null || !File.Exists(registro)) return r;
            // O mod pode estar escrevendo nele agora.
            using (var f = new StreamReader(new FileStream(registro, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                string l;
                while ((l = f.ReadLine()) != null) r.Add(l);
            }
            return r.Count > quantas ? r.GetRange(r.Count - quantas, quantas) : r;
        }
    }
}