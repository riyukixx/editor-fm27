// O elenco para a tela Inicio e a tabela do elenco, os favoritos e o historico do que ja foi gravado. So le o jogo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace EditorInGame
{
    internal static class Elenco
    {
        private static Dictionary<string, object> D(params object[] pares) { return Paineis.D(pares); }

        /// Uma linha por jogador. O que nao deu para ler vai como null, e a tela mostra um traco.
        public static List<object> Linhas(Retrato r, IMemoria memoria)
        {
            var linhas = new List<object>();
            for (int i = 0; i < r.Fichas.Count; i++)
            {
                Ficha f = r.Fichas[i];
                Dictionary<string, int> v = r.Valores[i], c = memoria.Contrato(r.Uids[i]), m = memoria.Mercado(r.Uids[i]);
                int idade, jogaEm = 0, natural = 0;
                var familiar = new int[Busca.Posicoes.GetLength(0)];
                bool temIdade = int.TryParse(r.Idades[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out idade);
                for (int p = 0; p < Busca.Posicoes.GetLength(0) && v != null; p++)
                {
                    int nota;
                    if (!v.TryGetValue(Busca.Posicoes[p, 0], out nota)) continue;
                    familiar[p] = nota;
                    if (nota >= Memoria.PosicaoBoa) jogaEm |= 1 << p;
                    if (nota >= Memoria.PosicaoNatural) natural |= 1 << p;
                }
                linhas.Add(D("id", i, "pessoa", r.Pessoas[i], "uid", r.Uids[i], "nome", f.Nome, "idade", temIdade ? (object)idade : null, "posicao", r.Posicoes[i], "grupo", f.Grupo,
                    "ca", Valor(v, "CA"), "pa", Valor(v, "PA"), "moral", Valor(v, "Moral"), "condicao", f.V("Condicao") > 0 ? (object)f.V("Condicao") : null, "lesionado", r.Lesionados[i],
                    "nota", f.V("Nota") > 0 ? (object)Analise.Corta(f.V("Nota")) : null, "salario", Valor(c, "Salario"), "fimAno", Valor(c, "FimAno"), "fimDia", Valor(c, "FimDia"),
                    "valor", Valor(m, "Valor"), "situacao", Valor(m, "Situacao"), "preco", Valor(m, "Preco"), "emprestado", f.EmprestadoAo, "jogaEm", jogaEm, "natural", natural,
                    // Na ordem de Rotulos.Buscaveis e de Busca.Posicoes: a tela faz as contas da escalacao com eles.
                    "atributos", v == null ? null : Array.ConvertAll(Rotulos.Buscaveis, delegate(string a) { int x; return v.TryGetValue(a, out x) ? x : 0; }), "familiar", familiar));
            }
            return linhas;
        }

        private static object Valor(Dictionary<string, int> v, string campo)
        {
            int n;
            return v != null && v.TryGetValue(campo, out n) ? (object)n : null;
        }
    }

    /// Os jogadores marcados com estrela, um conjunto por save, num arquivo ao lado do app.
    internal class Favoritos
    {
        private readonly string arquivo;
        private readonly object trava = new object();

        public Favoritos(string arquivo) { this.arquivo = arquivo; }

        private Dictionary<string, List<uint>> Ler()
        {
            try { return new JavaScriptSerializer().Deserialize<Dictionary<string, List<uint>>>(File.ReadAllText(arquivo, Encoding.UTF8)) ?? new Dictionary<string, List<uint>>(); }
            catch (IOException) { return new Dictionary<string, List<uint>>(); }
            catch (ArgumentException) { return new Dictionary<string, List<uint>>(); } // arquivo estragado: comeca de novo
            catch (InvalidOperationException) { return new Dictionary<string, List<uint>>(); }
        }

        public List<uint> Do(string save)
        {
            lock (trava)
            {
                List<uint> r;
                return Ler().TryGetValue(save, out r) ? r : new List<uint>();
            }
        }

        public void Mudar(string save, uint uid, bool sim)
        {
            lock (trava)
            {
                Dictionary<string, List<uint>> todos = Ler();
                if (!todos.ContainsKey(save)) todos[save] = new List<uint>();
                todos[save].Remove(uid);
                if (sim) todos[save].Add(uid);
                File.WriteAllText(arquivo, new JavaScriptSerializer().Serialize(todos), new UTF8Encoding(false));
            }
        }
    }

    /// Le o registro que o mod escreve a cada gravacao (o formato esta em mod\Gravador.cs, Anotar).
    internal static class Historico
    {
        public const int Maximo = 300;
        private static readonly Regex Gravou = new Regex(@"^(\S+ \S+) (?:(contrato de|lesao de|clube|instalacoes|estadio|comissao) )?(.+?) uid=(\d+)((?: \w+ -?\d+>-?\d+)+)$");
        private static readonly Regex Transferiu = new Regex(@"^(\S+ \S+) Transferido (.+) UID (\d+): clube (\d+)>(\d+)$");
        private static readonly Regex Mudanca = new Regex(@" (\w+) (-?\d+)>(-?\d+)");

        /// Da mais nova para a mais antiga. tipo: jogador, clube, estadio ou comissao.
        public static object Montar(List<string> registro)
        {
            var linhas = new List<object>();
            for (int i = registro.Count - 1; i >= 0; i--)
            {
                Match m = Transferiu.Match(registro[i]);
                var mudancas = new List<object>();
                if (m.Success)
                {
                    mudancas.Add(Um("Clube", m.Groups[4].Value, m.Groups[5].Value));
                    linhas.Add(Paineis.D("quando", m.Groups[1].Value, "tipo", "jogador", "nome", m.Groups[2].Value, "uid", uint.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), "mudancas", mudancas));
                    continue;
                }
                m = Gravou.Match(registro[i]);
                if (!m.Success) continue;
                foreach (Match x in Mudanca.Matches(m.Groups[5].Value)) mudancas.Add(Um(x.Groups[1].Value, x.Groups[2].Value, x.Groups[3].Value));
                string parte = m.Groups[2].Value;
                linhas.Add(Paineis.D("quando", m.Groups[1].Value, "tipo", parte == "clube" || parte == "instalacoes" ? "clube" : parte == "estadio" || parte == "comissao" ? parte : "jogador",
                    "nome", m.Groups[3].Value, "uid", uint.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture), "mudancas", mudancas));
            }
            return Paineis.D("linhas", linhas);
        }

        private static object Um(string campo, string de, string para)
        {
            return Paineis.D("campo", campo, "de", long.Parse(de, CultureInfo.InvariantCulture), "para", long.Parse(para, CultureInfo.InvariantCulture));
        }
    }
}
