// Tudo que o app procura fora do seu elenco: jogadores, reforcos, clubes, a comissao, a liga e a comparacao de dois. So le.
// Os filtros e as contas sao os do mod (Busca.cs, Reforcos.cs, Duelo.cs, Analise.cs).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EditorInGame
{
    internal class Procura
    {
        private const string Time = "jogo/" + Analise.OTime, ClubeDele = "ContractClub/Name";
        public const int NaBusca = 40, PorPagina = 25;

        private readonly Canal canal;
        private readonly IMemoria memoria;
        private readonly Preferencias preferencias;
        private readonly Vistos vistos;
        private readonly object lendo = new object();
        private List<Nomeado> clubes;
        /// Em que ponto esta a leitura da liga, para a tela.
        public volatile string Andamento = "";

        public Procura(Canal canal, IMemoria memoria, Preferencias preferencias, Vistos vistos) { this.canal = canal; this.memoria = memoria; this.preferencias = preferencias; this.vistos = vistos; }

        /// Outro save, ou outro dia: o que foi lido nao vale mais.
        public void Zerar() { lock (lendo) clubes = null; }

        private static Dictionary<string, object> D(params object[] pares) { return Paineis.D(pares); }

        private static string P(int pessoa) { return "pessoa:" + pessoa.ToString(CultureInfo.InvariantCulture); }

        // ---------- jogadores ----------

        public object Jogadores(string nome, Retrato r)
        {
            List<Nomeado> todos = memoria.Nomes();
            if (todos.Count == 0) throw new Recusa("Não consegui ler os nomes dos jogadores. Clique em Atualizar números.");
            if (Busca.Simples(nome).Length < Busca.MinimoDeLetras) return D("curto", true, "linhas", new object[0]);
            bool legit = preferencias.Legit;
            List<Nomeado> achados = Busca.Procurar(todos, nome, legit ? int.MaxValue : NaBusca + 1);
            // A ordem normal e do CA maior para o menor, o que ja contaria quem e melhor.
            if (legit) achados = PorSalario(achados, Busca.Simples(nome));
            bool mais = achados.Count > NaBusca;
            if (mais) achados.RemoveRange(NaBusca, achados.Count - NaBusca);
            return D("linhas", Linhas(achados, r), "mais", mais);
        }

        /// Quem tem exatamente esse nome, depois os de salario maior.
        private static List<Nomeado> PorSalario(List<Nomeado> todos, string nome)
        {
            string exato = " " + nome + " ";
            var r = new List<Nomeado>(todos);
            r.Sort(delegate(Nomeado a, Nomeado b)
            {
                bool ea = a.Chave.StartsWith(exato, StringComparison.Ordinal), eb = b.Chave.StartsWith(exato, StringComparison.Ordinal);
                if (ea != eb) return ea ? -1 : 1;
                return a.Salario != b.Salario ? b.Salario.CompareTo(a.Salario) : a.Uid.CompareTo(b.Uid);
            });
            return r;
        }

        /// O que os filtros do mod nao tem, e so o app oferece.
        public class Mais
        {
            public string Nome = "";
            public int CAMaximo = 200, PAMaximo = 200;
            /// Ate 4, as de OrdemDosReforcos. PelaMedia: a media dos atributos pedidos; dai para cima, um deles.
            public int Ordem;
            public const int PelaMedia = 5, PeloValor = 99;
            /// O preco de mercado, em libras. Quem o clube nao vende por preco nenhum fica de fora.
            public int ValorMaximo = int.MaxValue;
            /// 1 a venda, 2 para emprestimo.
            public int Mercado;
            /// 0 o do seu time, 1 todos, 2 homens, 3 mulheres.
            public int Sexo;
            public bool Natural, ComOsMeus;
            /// So quem se parece com este (o uid, ou 0), comparando os atributos de Pesos: indice em Rotulos.Buscaveis e quanto conta.
            public uint Parecido;
            public readonly List<KeyValuePair<int, int>> Pesos = new List<KeyValuePair<int, int>>();
            public Nomeado Molde;
            public const int PelaSemelhanca = 98, MinimoParecido = 75;
            /// Quanto o atributo pode estar abaixo do pedido, para o modo legit conferir depois o que o jogo mostra.
            public int Folga;

            /// De 0 a 100: perde 2 por ponto (de 1 a 100) da diferenca media. 1 ponto na tela, em todos, da 90. -1 se nao da para comparar.
            public int Semelhanca(Nomeado n)
            {
                if (n.Atributos == null) return -1;
                long soma = 0, peso = 0;
                foreach (KeyValuePair<int, int> p in Pesos)
                {
                    int a = Molde.Atributos[p.Key], b = n.Atributos[p.Key];
                    if (a == 0 || b == 0) continue;
                    soma += p.Value * (a - b) * (a - b);
                    peso += p.Value;
                }
                return peso == 0 ? -1 : Math.Max(0, (int)Math.Round(100 - 2 * Math.Sqrt((double)soma / peso)));
            }
            /// Por semana, em libras. Quem esta sem clube passa: nao tem salario.
            public int SalarioMaximo = int.MaxValue;
            /// Indice em Rotulos.Buscaveis e o minimo de 1 a 20, como o jogo mostra.
            public readonly List<KeyValuePair<int, int>> Atributos = new List<KeyValuePair<int, int>>();

            public bool Filtra { get { return Atributos.Count > 0 || SalarioMaximo != int.MaxValue || ValorMaximo != int.MaxValue || Mercado != 0 || Sexo != 1; } }

            public bool Serve(Nomeado n)
            {
                if ((Sexo == 2 && n.Mulher) || (Sexo == 3 && !n.Mulher)) return false;
                if (ValorMaximo != int.MaxValue && (n.Valor < 0 || n.Valor == MapaMercado.ForaDoMercado || n.Valor > ValorMaximo)) return false;
                if ((Mercado == 1 && (n.Situacao & MapaMercado.NaVenda) == 0) || (Mercado == 2 && (n.Situacao & MapaMercado.Emprestimo) == 0)) return false;
                if (SalarioMaximo != int.MaxValue && n.FimAno != Reforcos.SemContrato && (n.Salario < 0 || n.Salario > SalarioMaximo)) return false;
                foreach (KeyValuePair<int, int> a in Atributos)
                    if (n.Atributos == null || n.Atributos[a.Key] == 0 || Memoria.Exibido(n.Atributos[a.Key]) < a.Value - Folga) return false;
                return true;
            }

            public int Soma(Nomeado n)
            {
                int s = 0;
                foreach (KeyValuePair<int, int> a in Atributos) s += Memoria.Exibido(n.Atributos[a.Key]);
                return s;
            }
        }

        // Do maior para o menor no atributo escolhido ou na media deles. Tambem e a ordem do modo legit, onde o CA e o PA nao podem desempatar.
        private static List<Nomeado> Ordenar(List<Nomeado> todos, FiltroDeReforcos f, Mais mais, DateTime hoje, HashSet<int> menos, int maximo, out int total)
        {
            List<Nomeado> servem = todos.FindAll(delegate(Nomeado n) { return !menos.Contains(n.Indice) && Reforcos.Serve(n, f, hoje); });
            total = servem.Count;
            int qual = mais.Ordem - Mais.PelaMedia - 1, quantos = mais.Atributos.Count;
            Nomeado[] itens = servem.ToArray();
            var chaves = new long[itens.Length];
            for (int i = 0; i < itens.Length; i++)
            {
                Nomeado n = itens[i];
                long primeiro = mais.Ordem == Mais.PelaSemelhanca ? 100 - mais.Semelhanca(n)
                    : mais.Ordem == Mais.PeloValor ? (n.Valor < 0 ? 2000000 : n.Valor == MapaMercado.ForaDoMercado ? 0 : 1 + (500000000 - Math.Min(500000000, n.Valor)) / 500)
                    : mais.Ordem == (int)OrdemDosReforcos.Contrato ? (n.FimAno == Reforcos.ContratoDesconhecido ? 2000000 : n.FimAno * 400 + n.FimDia)
                    : mais.Ordem == (int)OrdemDosReforcos.Salario ? (n.FimAno == Reforcos.SemContrato ? 0 : n.Salario < 0 ? 2000000 : Math.Min(n.Salario + 1, 1999999))
                    : quantos > 0 && mais.Ordem >= Mais.PelaMedia ? (qual >= 0 && qual < quantos ? 1000 * (20 - Memoria.Exibido(n.Atributos[mais.Atributos[qual].Key])) : 0) + 999 - mais.Soma(n)
                    : Reforcos.Idade(n, hoje);
                chaves[i] = (primeiro << 42) + ((long)(0xFFFFF - Math.Max(0, Math.Min(0xFFFFF, n.Salario))) << 22) + (i & 0x3FFFFF);
            }
            Array.Sort(chaves, itens);
            return new List<Nomeado>(itens).GetRange(0, Math.Min(maximo, itens.Length));
        }

        public object Reforcar(FiltroDeReforcos f, Mais mais, int pagina, Retrato r)
        {
            if (!r.Hoje.HasValue) throw new Recusa("O jogo não informou a data de hoje. Clique em Atualizar números.");
            bool legit = preferencias.Legit;
            if (legit) { f.CA = f.PA = 0; mais.CAMaximo = mais.PAMaximo = 200; mais.ValorMaximo = int.MaxValue; if (mais.Ordem == Mais.PeloValor) mais.Ordem = (int)OrdemDosReforcos.Idade; }
            if (mais.Parecido == 0 && mais.Ordem == Mais.PelaSemelhanca) mais.Ordem = (int)OrdemDosReforcos.Idade;
            int total, maximo = PorPagina * (Math.Max(0, Math.Min(11, pagina)) + 1);
            List<Nomeado> todos = memoria.Nomes();
            bool mulheres, meu = MeuSexo(todos, r, out mulheres);
            if (mais.Sexo == 0 || !mulheres) mais.Sexo = !mulheres ? 1 : meu ? 3 : 2;
            bool conferir = legit && (mais.Parecido != 0 || mais.Atributos.Count > 0), cortou = false;
            if (mais.Parecido != 0)
            {
                mais.Molde = todos.Find(delegate(Nomeado n) { return n.Uid == mais.Parecido; });
                if (mais.Molde == null || mais.Molde.Atributos == null) throw new Recusa("Não achei neste save o jogador que serve de comparação. Tire o filtro Parecidos.");
                todos = todos.FindAll(delegate(Nomeado n) { return n.Uid != mais.Parecido && mais.Semelhanca(n) >= Mais.MinimoParecido - (legit ? FolgaDaSemelhanca : 0); });
            }
            if (Busca.Simples(mais.Nome).Length >= Busca.MinimoDeLetras) todos = Busca.Procurar(todos, mais.Nome, int.MaxValue);
            if (conferir) mais.Folga = Vistos.Folga;
            if (mais.Filtra) todos = todos.FindAll(mais.Serve);
            if (mais.Natural || mais.CAMaximo < 200 || mais.PAMaximo < 200)
                todos = todos.FindAll(delegate(Nomeado n) { return n.CA <= mais.CAMaximo && n.PA <= mais.PAMaximo && (!mais.Natural || f.Posicoes == 0 || (n.Naturais & f.Posicoes) != 0); });
            HashSet<int> menos = mais.ComOsMeus ? new HashSet<int>() : new HashSet<int>(r.Pessoas);
            if (conferir) todos = ComoOJogoMostra(todos.FindAll(delegate(Nomeado n) { return !menos.Contains(n.Indice) && Reforcos.Serve(n, f, r.Hoje.Value); }), mais, out cortou);
            List<Nomeado> achados = legit || mais.Ordem == Mais.PeloValor || mais.Ordem == Mais.PelaSemelhanca || (mais.Ordem >= Mais.PelaMedia && mais.Atributos.Count > 0) ? Ordenar(todos, f, mais, r.Hoje.Value, menos, maximo, out total) : Reforcos.Procurar(todos, f, r.Hoje.Value, menos, maximo, out total);
            int de = Math.Min(achados.Count, maximo - PorPagina);
            return D("linhas", Linhas(achados.GetRange(de, achados.Count - de), r, mais), "conferidos", cortou ? (object)Vistos.PorBusca : null, "total", total, "paginas", Math.Max(1, Math.Min(12, (total + PorPagina - 1) / PorPagina)), "sexo", mulheres ? (object)mais.Sexo : null);
        }

        /// A faixa do jogo muda a conta: quem fica pouco abaixo do minimo tambem e conferido.
        private const int FolgaDaSemelhanca = 10;

        /// No modo legit, quem passa nos filtros pelo que o jogo mostra dele, com os atributos trocados por isso. Quem o jogo nao mostra fica de fora.
        /// So confere os de maior salario; cortou diz se ficou gente sem conferir.
        private List<Nomeado> ComoOJogoMostra(List<Nomeado> todos, Mais mais, out bool cortou)
        {
            if (cortou = todos.Count > Vistos.PorBusca) todos = PorSalario(todos, "").GetRange(0, Vistos.PorBusca);
            var pedidos = mais.Atributos.ConvertAll(delegate(KeyValuePair<int, int> a) { return Rotulos.Buscaveis[a.Key]; });
            if (pedidos.Count > 0)
            {
                vistos.Ler(todos.ConvertAll(delegate(Nomeado n) { return n.Indice; }), pedidos);
                todos = todos.FindAll(delegate(Nomeado n)
                {
                    foreach (KeyValuePair<int, int> a in mais.Atributos) { Visto v = vistos.De(n.Indice, Rotulos.Buscaveis[a.Key]); if (v == null || v.Maior < a.Value) return false; }
                    return true;
                });
            }
            if (mais.Molde == null) return todos.ConvertAll(vistos.Mascarar);
            var pesos = mais.Pesos.ConvertAll(delegate(KeyValuePair<int, int> p) { return Rotulos.Buscaveis[p.Key]; });
            Nomeado original = mais.Molde;
            vistos.Ler(new[] { original.Indice }, pesos);
            Nomeado molde = vistos.Mascarar(original);
            if (!Conhecido(molde, mais)) throw new Recusa("No modo legit, a comparação usa só o que o jogo mostra, e ele ainda não mostra os atributos de " + original.Nome + ". Mande um olheiro atrás dele ou tire o filtro Parecidos.");
            // Primeiro um atributo so, para achar quem o jogo mostra; depois todos os outros, so dos mais proximos.
            var um = new List<string> { pesos[0] };
            vistos.Ler(todos.ConvertAll(delegate(Nomeado n) { return n.Indice; }), um);
            todos = todos.FindAll(delegate(Nomeado n) { return vistos.De(n.Indice, pesos[0]) != null; });
            todos.Sort(delegate(Nomeado a, Nomeado b) { int x = mais.Semelhanca(b).CompareTo(mais.Semelhanca(a)); return x != 0 ? x : a.Uid.CompareTo(b.Uid); });
            if (todos.Count > Vistos.PorInteiro) todos.RemoveRange(Vistos.PorInteiro, todos.Count - Vistos.PorInteiro);
            vistos.Ler(todos.ConvertAll(delegate(Nomeado n) { return n.Indice; }), pesos);
            mais.Molde = molde;
            return todos.ConvertAll(vistos.Mascarar).FindAll(delegate(Nomeado n) { return Conhecido(n, mais) && mais.Semelhanca(n) >= Mais.MinimoParecido; });
        }

        /// Se o jogo mostra pelo menos metade do que a comparacao usa, pelo peso.
        private static bool Conhecido(Nomeado n, Mais mais)
        {
            int sabe = 0, total = 0;
            foreach (KeyValuePair<int, int> p in mais.Pesos) { total += p.Value; if (n.Atributos[p.Key] != 0) sabe += p.Value; }
            return total > 0 && sabe * 2 >= total;
        }

        /// Se o elenco do usuario e de mulheres. ha: se o save tem homens e mulheres.
        private static bool MeuSexo(List<Nomeado> todos, Retrato r, out bool ha)
        {
            var meus = new HashSet<int>(r.Pessoas);
            int homens = 0, mulheres = 0, minhas = 0;
            foreach (Nomeado n in todos)
            {
                if (n.Mulher) mulheres++; else homens++;
                if (n.Mulher && meus.Contains(n.Indice)) minhas++;
            }
            ha = homens > 0 && mulheres > 0;
            return minhas * 2 > r.Pessoas.Count;
        }

        /// As mesmas linhas da busca, para quem ja se sabe o UID. Quem nao esta neste save fica de fora.
        public object Pessoas(ICollection<uint> uids, Retrato r)
        {
            var quais = new HashSet<uint>(uids);
            return D("linhas", quais.Count == 0 ? new List<object>() : Linhas(memoria.Nomes().FindAll(delegate(Nomeado n) { return quais.Contains(n.Uid); }), r));
        }

        private List<object> Linhas(List<Nomeado> achados, Retrato r, Mais mais = null)
        {
            var perguntas = new List<string>();
            bool legit = preferencias.Legit, mulheres, meu = MeuSexo(memoria.Nomes(), r, out mulheres);
            foreach (Nomeado n in achados)
            {
                if (n.FimAno != Reforcos.SemContrato) perguntas.Add(P(n.Indice) + "/" + ClubeDele);
                if (legit) perguntas.Add(P(n.Indice) + "/" + Conferencia.FaixaDeValor); // o que o jogo mostra: exato so de quem foi observado
            }
            Dictionary<string, string> clube = perguntas.Count == 0 ? new Dictionary<string, string>() : canal.Perguntar(perguntas);
            var linhas = new List<object>();
            foreach (Nomeado n in achados)
            {
                int idade = r.Hoje.HasValue ? Reforcos.Idade(n, r.Hoje.Value) : -1;
                var pedidos = new List<object>();
                if (mais != null) foreach (KeyValuePair<int, int> a in mais.Atributos) { Visto v = legit ? vistos.De(n.Indice, Rotulos.Buscaveis[a.Key]) : null; pedidos.Add(v != null ? v.Valor : Memoria.Exibido(n.Atributos[a.Key])); }
                linhas.Add(D("semelhanca", mais != null && mais.Molde != null ? (object)mais.Semelhanca(n) : null, "pessoa", n.Indice, "uid", n.Uid, "nome", n.Nome, "atributos", pedidos, "salario", n.FimAno == Reforcos.SemContrato || n.Salario < 0 ? null : (object)n.Salario, "idade", idade < 0 ? "-" : idade.ToString(CultureInfo.InvariantCulture), "posicoes", Reforcos.Posicoes(n, 4),
                    "ca", n.CA, "pa", n.PA, "valor", legit || n.Valor < 0 ? null : (object)n.Valor, "faixa", legit ? Leitor.Pega(clube, P(n.Indice) + "/" + Conferencia.FaixaDeValor) : null, "situacao", n.Situacao, "sexo", mulheres && n.Mulher != meu ? n.Mulher ? "feminino" : "masculino" : null, "contrato", Reforcos.Contrato(n), "clube", n.FimAno == Reforcos.SemContrato ? "-" : Leitor.Pega(clube, P(n.Indice) + "/" + ClubeDele)));
            }
            return linhas;
        }

        // ---------- clubes e comissao ----------

        public object Clubes(string nome)
        {
            lock (lendo)
            {
                if (clubes == null) LerClubes();
                var linhas = new List<object>();
                foreach (Nomeado n in Busca.Procurar(clubes, nome, 20)) linhas.Add(D("id", n.Indice, "uid", n.Uid, "nome", n.Nome));
                return D("curto", Busca.Simples(nome).Length < Busca.MinimoDeLetras, "linhas", linhas);
            }
        }

        // Ordena pela reputacao, que faz aqui o papel do CA na busca de jogador.
        private void LerClubes()
        {
            Dictionary<uint, int> todos = memoria.Clubes();
            if (todos.Count == 0) throw new Recusa("Não consegui ler os clubes. Clique em Atualizar números.");
            var perguntas = new List<string>();
            foreach (int i in todos.Values) foreach (string s in new[] { "Name", "Reputation", "DisplayNation/Name" }) perguntas.Add("clube:" + i + "/" + s);
            Dictionary<string, string> r = canal.Perguntar(perguntas);
            var lidos = new List<Nomeado>();
            foreach (KeyValuePair<uint, int> c in todos)
            {
                string raiz = "clube:" + c.Value + "/", nome = Leitor.Pega(r, raiz + "Name"), pais = Leitor.Pega(r, raiz + "DisplayNation/Name");
                int reputacao;
                if (nome.Length == 0) continue;
                int.TryParse(Leitor.Pega(r, raiz + "Reputation"), out reputacao);
                lidos.Add(new Nomeado { Uid = c.Key, Indice = c.Value, CA = reputacao, Nome = nome + (pais.Length == 0 ? "" : ", " + pais), Chave = Busca.Chave(nome, "") });
            }
            clubes = lidos;
        }

        /// clube: o numero dele no jogo, ou -1 para o do usuario.
        public object Comissao(int clube)
        {
            string lista = (clube < 0 ? Time : "clube:" + clube + "/MainTeam") + "/StaffAllList";
            Dictionary<string, string> r = canal.Perguntar(new[] { lista + "|Name,UniqueId,PrimaryClubJobRecord/JobString" });
            var linhas = new List<object>();
            int quantos;
            int.TryParse(Leitor.Pega(r, lista), out quantos);
            for (int i = 0; i < quantos; i++)
            {
                string raiz = lista + "#" + i, pessoa = Leitor.Pega(r, raiz);
                long uid;
                if (!pessoa.StartsWith("pessoa:", StringComparison.Ordinal) || !long.TryParse(Leitor.Pega(r, raiz + "/UniqueId"), out uid)) continue;
                linhas.Add(D("pessoa", int.Parse(pessoa.Substring(7), CultureInfo.InvariantCulture), "uid", unchecked((uint)uid), "nome", Leitor.Pega(r, raiz + "/Name"), "cargo", Leitor.Pega(r, raiz + "/PrimaryClubJobRecord/JobString")));
            }
            if (linhas.Count == 0) throw new Recusa("O jogo não informou a comissão deste clube.");
            return D("linhas", linhas);
        }

        // ---------- competicoes e liga ----------

        private class DaCompeticao
        {
            public string Nome, Dica, Campo;
            public int Casas;
        }

        /// O que o jogo diz de cada competicao. Minutos ele nao diz ali, entao nao ha conta por 90 minutos.
        private static readonly DaCompeticao[] PorCompeticao =
        {
            new DaCompeticao { Nome = "Jogos", Campo = "Appearances" }, new DaCompeticao { Nome = "Titular", Dica = "Jogos em que começou", Campo = "StartingAppearances" },
            new DaCompeticao { Nome = "Gols", Campo = "Goals" }, new DaCompeticao { Nome = "Assist.", Dica = "Assistências", Campo = "Assists" },
            new DaCompeticao { Nome = "Nota", Casas = 2, Campo = "AverageRating" }, new DaCompeticao { Nome = "xG", Dica = "Gols esperados pelas chances que teve", Casas = 1, Campo = "ExpectedGoals" },
            new DaCompeticao { Nome = "xA", Dica = "Assistências esperadas pelos passes que deu", Casas = 1, Campo = "ExpectedAssists" }, new DaCompeticao { Nome = "Dribles", Dica = "Dribles certos, no total", Campo = "DribblesMade" },
            new DaCompeticao { Nome = "Desarmes", Dica = "No total", Campo = "TackleCompleted" }, new DaCompeticao { Nome = "Cortes", Dica = "No total", Campo = "Clearances" },
            new DaCompeticao { Nome = "Cabeça", Dica = "Disputas de cabeça ganhas, no total", Campo = "HeaderCompleted" }, new DaCompeticao { Nome = "Faltas feitas", Dica = "Faltas cometidas, no total", Campo = "FoulsMade" },
            new DaCompeticao { Nome = "Faltas sofridas", Dica = "No total", Campo = "FoulsAgainst" }, new DaCompeticao { Nome = "Melhor em campo", Dica = "Jogos em que foi o melhor em campo", Campo = "PlayerOfTheMatchAwards" },
            new DaCompeticao { Nome = "Amarelos", Campo = "YellowCards" }, new DaCompeticao { Nome = "Vermelhos", Campo = "RedCards" }
        };

        /// As competicoes de cada um: nome e valores, na ordem de PorCompeticao.
        private Dictionary<int, List<KeyValuePair<string, object[]>>> LerCompeticoes(ICollection<int> pessoas)
        {
            string campos = "|Competition/Name," + string.Join(",", Array.ConvertAll(PorCompeticao, delegate(DaCompeticao c) { return c.Campo; }));
            var perguntas = new List<string>();
            foreach (int p in pessoas) perguntas.Add(P(p) + "/SeasonStatsList" + campos);
            Dictionary<string, string> r = canal.Perguntar(perguntas);
            var todas = new Dictionary<int, List<KeyValuePair<string, object[]>>>();
            foreach (int p in pessoas)
            {
                string lista = P(p) + "/SeasonStatsList";
                var dele = todas[p] = new List<KeyValuePair<string, object[]>>();
                int quantas;
                int.TryParse(Leitor.Pega(r, lista), out quantas);
                for (int i = 0; i < quantas; i++)
                {
                    string raiz = lista + "#" + i + "/", nome = Leitor.Pega(r, raiz + "Competition/Name");
                    var v = new object[PorCompeticao.Length];
                    for (int k = 0; k < v.Length; k++)
                    {
                        double x;
                        if (!double.TryParse(Leitor.Pega(r, raiz + PorCompeticao[k].Campo), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                        if (PorCompeticao[k].Campo != "AverageRating") v[k] = x;
                        else if (x > 0) v[k] = Analise.Corta(x);
                    }
                    // A linha sem nome fica de fora: nao entra no total do clube.
                    if (nome.Length > 0 && v[0] != null && (double)v[0] > 0) dele.Add(new KeyValuePair<string, object[]>(nome, v));
                }
            }
            return todas;
        }

        private static List<object> Colunas()
        {
            var r = new List<object>();
            foreach (DaCompeticao c in PorCompeticao) r.Add(D("nome", c.Nome, "dica", c.Dica, "casas", c.Casas));
            return r;
        }

        public object Competicoes(int pessoa)
        {
            var linhas = new List<object>();
            foreach (KeyValuePair<string, object[]> c in LerCompeticoes(new[] { pessoa })[pessoa]) linhas.Add(D("nome", c.Key, "v", c.Value));
            return D("colunas", Colunas(), "linhas", linhas);
        }

        /// Um time poe pelo menos 11 em campo. Com menos gente que isto, a competicao e de uma selecao ou do outro clube de alguem.
        private const int MinimoDeGente = 8;

        /// O elenco inteiro, por competicao. As linhas usam o mesmo id da tabela da temporada.
        public object CompeticoesDoElenco(Retrato r)
        {
            Dictionary<int, List<KeyValuePair<string, object[]>>> todas = LerCompeticoes(r.Pessoas);
            var nomes = new List<string>();
            var linhas = new Dictionary<string, List<object>>();
            for (int i = 0; i < r.Pessoas.Count; i++)
                foreach (KeyValuePair<string, object[]> c in todas[r.Pessoas[i]])
                {
                    if (r.Fichas[i].EmprestadoAo != null) continue;
                    if (!linhas.ContainsKey(c.Key)) { nomes.Add(c.Key); linhas[c.Key] = new List<object>(); }
                    linhas[c.Key].Add(D("id", i, "v", c.Value));
                }
            nomes.RemoveAll(delegate(string n) { return linhas[n].Count < MinimoDeGente; });
            nomes.Sort(delegate(string a, string b) { return linhas[a].Count != linhas[b].Count ? linhas[b].Count.CompareTo(linhas[a].Count) : string.CompareOrdinal(a, b); });
            return D("colunas", Colunas(), "competicoes", nomes.ConvertAll(delegate(string n) { return (object)D("nome", n, "linhas", linhas[n]); }));
        }
        /// Os numeros de alguem que nao esta no elenco.
        public Ficha DeFora(int pessoa, uint uid)
        {
            string raiz = P(pessoa);
            var perguntas = new List<string> { raiz + "/UniqueId", raiz + "/Name" };
            Leitor.PerguntarNumeros(perguntas, raiz);
            Dictionary<string, string> m = canal.Perguntar(perguntas);
            long lido;
            // O numero da pessoa pode ter passado para outra: o UID diz se ainda e ela.
            if (!long.TryParse(Leitor.Pega(m, raiz + "/UniqueId"), out lido) || unchecked((uint)lido) != uid) throw new Recusa("O jogo mudou desde a última leitura. Clique em Atualizar números.");
            Ficha f = Leitor.Numeros(m, raiz);
            if (!f.N.ContainsKey("Min")) throw new Recusa("O jogo não informou os números deste jogador.");
            f.Nome = Leitor.Pega(m, raiz + "/Name");
            f.Pessoa = pessoa;
            Analise.Classificar(f, memoria.Valores(uid));
            return f;
        }

        /// Quantos clubes, dos de maior reputacao, dizem a liga em que estao; e quantas ligas aparecem.
        private static readonly System.Text.RegularExpressions.Regex DeBase = new System.Text.RegularExpressions.Regex(@"\b(sub|u)[- ]?\d\d\b|^sem divis", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private const int ClubesDasLigas = 500, MaximoDeLigas = 24, TimesParaContar = 6;

        /// As ligas mais fortes do save: o numero de um clube de cada uma, o nome e o pais.
        public object Ligas(Retrato r)
        {
            if (clubes == null) LerClubes();
            var fortes = new List<Nomeado>(clubes);
            fortes.Sort(delegate(Nomeado a, Nomeado b) { return a.CA != b.CA ? b.CA.CompareTo(a.CA) : a.Indice.CompareTo(b.Indice); });
            if (fortes.Count > ClubesDasLigas) fortes.RemoveRange(ClubesDasLigas, fortes.Count - ClubesDasLigas);
            const string Genero = "/Division/Gender";
            var perguntas = new List<string> { Time + "/Club/Division/UniqueId", Time + "/Club" + Genero };
            foreach (Nomeado n in fortes) foreach (string s in new[] { "Division/Name", "Division/UniqueId", "Division/Gender", "Division/Nation/Name" }) perguntas.Add("clube:" + n.Indice + "/" + s);
            Dictionary<string, string> t = canal.Perguntar(perguntas);
            // Na ordem da forca: a soma da reputacao dos primeiros times de cada uma.
            var ligas = new Dictionary<string, List<Nomeado>>();
            string meu = Leitor.Pega(t, Time + "/Club" + Genero);
            foreach (Nomeado n in fortes)
            {
                string qual = Leitor.Pega(t, "clube:" + n.Indice + "/Division/UniqueId"), nome = Leitor.Pega(t, "clube:" + n.Indice + "/Division/Name");
                // De fora: as ligas do outro sexo e as de base (Sub-20, U19) e quem esta sem divisao.
                if (qual.Length == 0 || nome.Length == 0 || Leitor.Pega(t, "clube:" + n.Indice + Genero) != meu || DeBase.IsMatch(nome)) continue;
                if (!ligas.ContainsKey(qual)) ligas[qual] = new List<Nomeado>();
                if (ligas[qual].Count < TimesParaContar) ligas[qual].Add(n);
            }
            var ordem = new List<string>(ligas.Keys);
            Func<string, int> forca = delegate(string q) { int s = 0; foreach (Nomeado n in ligas[q]) s += n.CA; return s; };
            ordem.Sort(delegate(string a, string b) { int d = forca(b).CompareTo(forca(a)); return d != 0 ? d : string.CompareOrdinal(a, b); });
            ordem.Remove(Leitor.Pega(t, Time + "/Club/Division/UniqueId"));
            var linhas = new List<object>();
            foreach (string q in ordem)
            {
                string raiz = "clube:" + ligas[q][0].Indice + "/Division/";
                if (linhas.Count < MaximoDeLigas) linhas.Add(D("id", ligas[q][0].Indice, "nome", Leitor.Pega(t, raiz + "Name"), "pais", Leitor.Pega(t, raiz + "Nation/Name")));
            }
            return D("linhas", linhas);
        }

        /// Le os numeros de quem joga numa liga: a do usuario (Retrato.MinhaLiga) ou a do clube dado. So quem tem minutos para comparar vale a pena perguntar por inteiro.
        public LigaLida Liga(Retrato r, int doClube)
        {
            if (r.Ligas.ContainsKey(doClube)) return r.Ligas[doClube];
            bool minha = doClube == Retrato.MinhaLiga;
            try
            {
                string divisao = (minha ? Time + "/Club" : "clube:" + doClube) + "/Division", Times = divisao + "/TeamList";
                const string Minutos = "/Minutes/PropertyValue", DeQuem = "/OnLoanFrom/Name";
                Andamento = "Lendo os times da liga...";
                Dictionary<string, string> t = canal.Perguntar(new[] { Times + "|Players,Name,Club/Name", divisao + "/Name", "jogo/GameProcessing", "jogo/GameSaving" });
                Leitor.ConferirParado(t);
                int quantos, n;
                int.TryParse(Leitor.Pega(t, Times), out quantos);
                var time = new Dictionary<string, string>(); // pessoa -> o time dela em t
                var ja = new HashSet<int>();
                if (minha) ja.UnionWith(r.Pessoas); // os seus ja estao na analise
                for (int i = 0; i < quantos; i++)
                {
                    string raiz = Times + "#" + i;
                    int.TryParse(Leitor.Pega(t, raiz + "/Players"), out n);
                    for (int k = 0; k < n; k++)
                    {
                        string pessoa = Leitor.Pega(t, raiz + "/Players#" + k);
                        if (pessoa.StartsWith("pessoa:", StringComparison.Ordinal) && ja.Add(int.Parse(pessoa.Substring(7), CultureInfo.InvariantCulture))) time[pessoa] = raiz;
                    }
                }
                if (time.Count == 0) throw new Recusa("O jogo não informou os times da liga.");
                var perguntas = new List<string>();
                foreach (string pessoa in time.Keys) perguntas.Add(pessoa + Minutos);
                Andamento = "Lendo os minutos de " + time.Count + " jogadores...";
                Dictionary<string, string> m = canal.Perguntar(perguntas);
                var jogaram = new List<string>();
                double v, maisMinutos = 0;
                foreach (string pessoa in time.Keys)
                {
                    if (!double.TryParse(Leitor.Pega(m, pessoa + Minutos), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < Analise.MinimoDeMinutos) continue;
                    jogaram.Add(pessoa);
                    maisMinutos = Math.Max(maisMinutos, v);
                }
                var rivais = new List<Ficha>();
                const int PorVez = 60;
                for (int i = 0; i < jogaram.Count; i += PorVez)
                {
                    Andamento = "Lendo os números da liga: " + 100 * i / jogaram.Count + "%";
                    perguntas.Clear();
                    List<string> parte = jogaram.GetRange(i, Math.Min(PorVez, jogaram.Count - i));
                    foreach (string pessoa in parte)
                    {
                        foreach (string s in new[] { "/UniqueId", "/Name", DeQuem }) perguntas.Add(pessoa + s);
                        Leitor.PerguntarNumeros(perguntas, pessoa);
                    }
                    m = canal.Perguntar(perguntas);
                    foreach (string pessoa in parte)
                    {
                        long uid;
                        string deQuem = Leitor.Pega(m, pessoa + DeQuem), nome = Leitor.Pega(t, time[pessoa] + "/Name");
                        // Emprestado por este time a outro: os numeros dele sao de fora daqui.
                        if (deQuem.Length > 0 && (deQuem == nome || deQuem == Leitor.Pega(t, time[pessoa] + "/Club/Name"))) continue;
                        if (!long.TryParse(Leitor.Pega(m, pessoa + "/UniqueId"), out uid)) continue;
                        Ficha f = Leitor.Numeros(m, pessoa);
                        Analise.Classificar(f, memoria.Valores(unchecked((uint)uid)));
                        f.Pessoa = int.Parse(pessoa.Substring(7), CultureInfo.InvariantCulture);
                        f.Nome = Leitor.Pega(m, pessoa + "/Name") + " (" + nome + ")";
                        if (f.Grupo >= 0) rivais.Add(f);
                    }
                }
                Leitor.ConferirParado(canal.Perguntar(new[] { "jogo/GameProcessing", "jogo/GameSaving" }));
                if (rivais.Count == 0) throw new Recusa("Ninguém da liga tem minutos suficientes para comparar ainda.");
                if (minha) rivais.AddRange(r.DoTime);
                // Os jogos de um time de outra liga saem de quem mais jogou nela.
                return r.Ligas[doClube] = new LigaLida { Nome = minha ? "" : Leitor.Pega(t, divisao + "/Name"), Fichas = rivais, Jogos = minha ? r.N("GamesPlayedThisSeason") : (int)(maisMinutos / 90) };
            }
            finally { Andamento = ""; }
        }

        /// Quantos titulares contam em cada setor: goleiro, defesa, meio e ataque.
        private static readonly int[] Titulares = { 1, 4, 3, 3 };

        /// O CA medio dos titulares de cada setor nos outros times da liga. Titular aqui e quem tem o CA maior: o jogo nao diz quem joga.
        public object Setores(Retrato r)
        {
            const string Times = Time + "/Club/Division/TeamList", DeQuem = "/OnLoanFrom/Name";
            Dictionary<string, string> t = canal.Perguntar(new[] { Times + "|Players,Name,Club/Name" });
            var uids = new Dictionary<int, uint>();
            foreach (Nomeado n in memoria.Nomes()) uids[n.Indice] = n.Uid;
            var meus = new HashSet<int>(r.Pessoas);
            var times = new List<List<string>>();
            var perguntas = new List<string>();
            int quantos, quantas;
            int.TryParse(Leitor.Pega(t, Times), out quantos);
            for (int i = 0; i < quantos; i++)
            {
                var dele = new List<string>();
                int seus = 0;
                int.TryParse(Leitor.Pega(t, Times + "#" + i + "/Players"), out quantas);
                for (int k = 0; k < quantas; k++)
                {
                    string pessoa = Leitor.Pega(t, Times + "#" + i + "/Players#" + k);
                    if (!pessoa.StartsWith("pessoa:", StringComparison.Ordinal)) continue;
                    if (meus.Contains(int.Parse(pessoa.Substring(7), CultureInfo.InvariantCulture))) seus++;
                    dele.Add(pessoa);
                }
                bool meu = seus * 2 > dele.Count;
                times.Add(meu ? new List<string>() : dele);
                if (!meu) foreach (string p in dele) perguntas.Add(p + DeQuem);
            }
            Dictionary<string, string> emprestimos = perguntas.Count == 0 ? new Dictionary<string, string>() : canal.Perguntar(perguntas);
            var soma = new double[4];
            var conta = new int[4];
            for (int i = 0; i < times.Count; i++)
            {
                var cas = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
                string nome = Leitor.Pega(t, Times + "#" + i + "/Name"), clube = Leitor.Pega(t, Times + "#" + i + "/Club/Name");
                foreach (string p in times[i])
                {
                    string deQuem = Leitor.Pega(emprestimos, p + DeQuem);
                    uint uid;
                    if (deQuem.Length > 0 && (deQuem == nome || deQuem == clube)) continue; // emprestado por este time a outro
                    if (!uids.TryGetValue(int.Parse(p.Substring(7), CultureInfo.InvariantCulture), out uid)) continue;
                    Dictionary<string, int> v = memoria.Valores(uid);
                    int g = Analise.GrupoDe(v);
                    if (g >= 0 && v.ContainsKey("CA")) cas[g].Add(v["CA"]);
                }
                for (int g = 0; g < 4; g++)
                {
                    if (cas[g].Count < Titulares[g]) continue;
                    cas[g].Sort();
                    double s = 0;
                    for (int k = 1; k <= Titulares[g]; k++) s += cas[g][cas[g].Count - k];
                    soma[g] += s / Titulares[g];
                    conta[g]++;
                }
            }
            var medias = new object[4];
            for (int g = 0; g < 4; g++) medias[g] = conta[g] == 0 ? null : (object)(soma[g] / conta[g]);
            return D("medias", medias, "titulares", Titulares);
        }

        // ---------- comparar dois ----------

        private class Lado
        {
            public string Nome, Detalhe;
            public int Idade = -1, Pessoa;
            public Dictionary<string, int> V, Contrato;
            public Ficha Temporada;
        }

        public object Comparar(int[] pessoas, Retrato r)
        {
            var perguntas = new List<string>();
            foreach (int p in pessoas)
            {
                foreach (string s in new[] { "/UniqueId", "/Name", "/Age", "/" + ClubeDele }) perguntas.Add(P(p) + s);
                Leitor.PerguntarNumeros(perguntas, P(p));
            }
            Dictionary<string, string> t = canal.Perguntar(perguntas);
            var l = new Lado[2];
            for (int i = 0; i < 2; i++)
            {
                string raiz = P(pessoas[i]);
                long uid;
                var x = l[i] = new Lado { Nome = Leitor.Pega(t, raiz + "/Name"), Pessoa = pessoas[i] };
                if (x.Nome.Length == 0 || !long.TryParse(Leitor.Pega(t, raiz + "/UniqueId"), out uid)) throw new Recusa("O jogo não respondeu quem é um dos dois. Tente de novo.");
                x.V = memoria.Valores(unchecked((uint)uid));
                if (x.V == null) throw new Recusa("Não achei " + x.Nome + " na memória. Clique em Atualizar números.");
                x.Contrato = memoria.Contrato(unchecked((uint)uid));
                int.TryParse(Leitor.Pega(t, raiz + "/Age"), out x.Idade);
                var d = new List<string>();
                foreach (string s in new[] { x.Idade > 0 ? x.Idade + " anos" : "", x.V.ContainsKey("PosST") ? Posicoes(x) : "", Leitor.Pega(t, raiz + "/" + ClubeDele) }) if (s.Length > 0) d.Add(s);
                x.Detalhe = string.Join(", ", d.ToArray());
                Ficha f = Leitor.Numeros(t, raiz);
                f.Nome = x.Nome;
                f.Grupo = Analise.GrupoDe(x.V);
                if (f.N.ContainsKey("Min")) x.Temporada = f;
            }
            // No modo legit, os de fora do elenco aparecem como o jogo mostra.
            var deFora = new List<int>();
            if (preferencias.Legit) foreach (int p in pessoas) if (!r.Pessoas.Contains(p)) deFora.Add(p);
            if (deFora.Count > 0) vistos.Ler(deFora, new List<string>(Vistos.DaFicha()));
            return Montar(l[0], l[1], deFora);
        }

        private object Montar(Lado a, Lado b, List<int> deFora)
        {
            string[] curtos = Duelo.Curtos(a.Nome, b.Nome, a.Idade, b.Idade);
            Func<string, bool> tem = delegate(string c) { return a.V.ContainsKey(c) && b.V.ContainsKey(c); };
            Func<string, string, Melhor, LinhaDoDuelo> exibida = delegate(string nome, string c, Melhor m) { return Duelo.Linha(nome, Memoria.Exibido(a.V[c]), Memoria.Exibido(b.V[c]), m); };
            Func<Lado, string, Visto> ver = delegate(Lado l, string c) { int x = Memoria.Exibido(l.V[c]); return deFora.Contains(l.Pessoa) ? vistos.De(l.Pessoa, c) : new Visto { Menor = x, Maior = x }; };
            int semSaber = 0;
            // Um atributo da ficha: na frase e nas vantagens so entram os que o jogo mostra o bastante para comparar.
            Func<string, string, Melhor, List<LinhaDoDuelo>, LinhaDoDuelo> atributo = delegate(string nome, string c, Melhor m, List<LinhaDoDuelo> conta)
            {
                Visto x = ver(a, c), y = ver(b, c);
                bool exatos = x != null && y != null && x.Exato && y.Exato;
                LinhaDoDuelo l = exatos ? Duelo.Linha(nome, x.Menor, y.Menor, m) : x == null || y == null ? Duelo.Informa(nome, x == null ? "-" : x.Texto, y == null ? "-" : y.Texto) : Duelo.Faixas(nome, x.Texto, y.Texto, x.Menor, x.Maior, y.Menor, y.Maior, m);
                if (conta != null) if (exatos || l.Vence >= 0) conta.Add(l); else semSaber++;
                return l;
            };
            var todos = new List<LinhaDoDuelo>();
            var atributos = new List<object>();
            for (int g = 0; g < 3; g++)
            {
                var grupo = new List<LinhaDoDuelo>();
                for (int i = Rotulos.Grupos[g]; i < Rotulos.Grupos[g + 1]; i++) grupo.Add(atributo(Rotulos.Campos[i, 1], Rotulos.Campos[i, 0], Melhor.Maior, todos));
                atributos.Add(Bloco(Paineis.Titulo(Rotulos.Titulos[g]), grupo));
            }
            if (tem("PeEsquerdo")) atributos.Add(Bloco("Pés", new List<LinhaDoDuelo> { exibida(Rotulos.Pes[0, 1], Rotulos.Pes[0, 0], Melhor.Maior), exibida(Rotulos.Pes[1, 1], Rotulos.Pes[1, 0], Melhor.Maior) }));
            var goleiro = new List<object>();
            if (tem("Reflexes"))
            {
                List<LinhaDoDuelo> gol = new List<LinhaDoDuelo>(), estilo = new List<LinhaDoDuelo>(), conta = Analise.GrupoDe(a.V) == 0 && Analise.GrupoDe(b.V) == 0 ? todos : null;
                for (int i = 0; i < Rotulos.DoGoleiro.GetLength(0); i++)
                    (i < Rotulos.PrimeiroDoEstilo ? gol : estilo).Add(atributo(Rotulos.DoGoleiro[i, 1], Rotulos.DoGoleiro[i, 0], i < Rotulos.PrimeiroDoEstilo ? Melhor.Maior : Melhor.Nenhum, i < Rotulos.PrimeiroDoEstilo ? conta : null));
                goleiro.Add(Bloco("Goleiro", gol));
                goleiro.Add(Bloco("Estilo (não é qualidade)", estilo));
            }
            var ocultos = new List<object>();
            if (tem(Rotulos.Ocultos[0, 0]))
            {
                List<LinhaDoDuelo> primeiros = new List<LinhaDoDuelo>(), pessoais = new List<LinhaDoDuelo>();
                for (int i = 0; i < Rotulos.Ocultos.GetLength(0); i++)
                {
                    string c = Rotulos.Ocultos[i, 0];
                    Melhor m = Array.IndexOf(Rotulos.MenorMelhor, c) >= 0 ? Melhor.Menor : Melhor.Maior;
                    if (i < Rotulos.PrimeiroDaPersonalidade) primeiros.Add(exibida(Rotulos.Ocultos[i, 1], c, m));
                    else pessoais.Add(Duelo.Linha(Rotulos.Ocultos[i, 1], a.V[c], b.V[c], m));
                }
                ocultos.Add(Bloco("Ocultos", primeiros));
                ocultos.Add(Bloco("Personalidade", pessoais));
            }
            var temporada = new List<object>();
            string aviso = "";
            if (a.Temporada == null || b.Temporada == null) aviso = "O jogo não respondeu os números de " + (a.Temporada == null ? a.Nome : b.Nome) + " nesta temporada.";
            else
            {
                temporada.Add(Bloco("Temporada", Duelo.Totais(a.Temporada, b.Temporada)));
                if (Duelo.DaParaComparar(a.Temporada, b.Temporada)) temporada.Add(Bloco("Por 90 minutos", Duelo.Taxas(a.Temporada, b.Temporada)));
                else aviso = "Um é goleiro e o outro não: os números por 90 minutos medem coisas diferentes.";
                bool pouco = false;
                foreach (Lado l in new[] { a, b })
                    if (l.Temporada.Min < Analise.MinimoDeMinutos) { pouco = true; aviso += " " + l.Nome + (l.Temporada.Min < 1 ? " não jogou nesta temporada." : " jogou só " + Analise.F(l.Temporada.Min, 0) + " minutos."); }
                if (pouco) aviso += " É pouco para tirar conclusões.";
            }
            return D("nomes", new[] { a.Nome, b.Nome }, "salarios", new[] { Salario(a), Salario(b) }, "detalhes", new[] { a.Detalhe, b.Detalhe }, "curtos", curtos, "resumo", Bloco("Resumo", Resumo(a, b, tem)), "frase", todos.Count == 0 ? "O jogo ainda não mostra os atributos dos dois." : Duelo.Frase(todos, curtos[0], curtos[1]) + (semSaber == 0 ? "" : " Em " + semSaber + " o jogo não mostra o bastante para dizer."),
                "leva", new[] { Vantagens(todos, 0), Vantagens(todos, 1) }, "temporada", temporada, "aviso", aviso.Trim(), "atributos", atributos, "ocultos", ocultos, "goleiro", goleiro);
        }

        // Em libras por semana, como na memoria; a tela passa para a moeda do FM.
        private static object Salario(Lado l) { return l.Contrato == null ? null : (object)l.Contrato["Salario"]; }

        private static object Bloco(string titulo, List<LinhaDoDuelo> linhas)
        {
            var r = new List<object>();
            foreach (LinhaDoDuelo l in linhas) r.Add(D("nome", l.Nome, "textos", l.Textos, "vence", l.Vence));
            return D("titulo", titulo, "linhas", r);
        }

        private static List<string[]> Vantagens(List<LinhaDoDuelo> todos, int quem)
        {
            var r = new List<string[]>();
            foreach (LinhaDoDuelo l in Duelo.Leva(todos, quem)) if (r.Count < 6) r.Add(new[] { l.Nome, l.Textos[quem] + " contra " + l.Textos[1 - quem] });
            return r;
        }

        private static List<LinhaDoDuelo> Resumo(Lado a, Lado b, Func<string, bool> tem)
        {
            var r = new List<LinhaDoDuelo>();
            Action<string, Func<Lado, string>> informa = delegate(string nome, Func<Lado, string> valor) { r.Add(Duelo.Informa(nome, valor(a), valor(b))); };
            if (tem("CA") && tem("PA"))
            {
                r.Add(Duelo.Linha("CA", a.V["CA"], b.V["CA"], Melhor.Maior));
                r.Add(Duelo.Linha("PA", a.V["PA"], b.V["PA"], Melhor.Maior));
                // Sem vencedor: para um veterano, estar longe do PA nao quer dizer que ele ainda vai crescer.
                r.Add(Duelo.Linha("Falta para o PA", a.V["PA"] - a.V["CA"], b.V["PA"] - b.V["CA"], Melhor.Nenhum));
            }
            informa("Idade", delegate(Lado l) { return l.Idade > 0 ? l.Idade + " anos" : "-"; });
            if (tem("Altura")) informa("Altura", delegate(Lado l) { return (l.V["Altura"] / 100.0).ToString("0.00", CultureInfo.InvariantCulture).Replace(".", ",") + " m"; });
            if (tem("PeEsquerdo")) informa("Pé bom", delegate(Lado l) { int pe = Memoria.PePreferido(l.V["PeEsquerdo"], l.V["PeDireito"]); return pe == 4 ? "os dois" : pe < 2 ? "esquerdo" : "direito"; });
            if (tem("PosST")) informa("Posições", Posicoes);
            informa("Contrato até", delegate(Lado l) { return l.Contrato == null ? "-" : new DateTime(l.Contrato["FimAno"], 1, 1).AddDays(l.Contrato["FimDia"] - 1).ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture); });
            return r;
        }

        private static string Posicoes(Lado l)
        {
            var n = new Nomeado();
            for (int i = 0; i < Busca.Posicoes.GetLength(0); i++)
            {
                int v;
                if (!l.V.TryGetValue(Busca.Posicoes[i, 0], out v)) continue;
                if (v >= Memoria.PosicaoBoa) n.Posicoes |= 1 << i;
                if (v >= Memoria.PosicaoNatural) n.Naturais |= 1 << i;
            }
            return Reforcos.Posicoes(n, 3);
        }
    }
}
