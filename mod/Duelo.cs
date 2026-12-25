// A comparacao de dois jogadores: quem leva em cada linha. Nao usa nada do jogo nem da tela: _tools\TesteDuelo.cs testa.
using System;
using System.Collections.Generic;

namespace EditorInGame
{
    internal enum Melhor { Maior, Menor, Nenhum }

    /// Uma linha da comparacao, com o texto de cada um. Vence: 0 o primeiro, 1 o segundo, -1 empate ou linha que so informa.
    internal class LinhaDoDuelo
    {
        public string Nome;
        public string[] Textos;
        public int Vence = -1;
        public double Vantagem;
    }

    internal static class Duelo
    {
        /// Com menos que isto, a conta por 90 minutos nao vale.
        public const double MinimoPor90 = 90;

        /// Null: nao se sabe. Quem aparece igual na tela empata, mesmo que as casas escondidas sejam diferentes.
        public static LinhaDoDuelo Linha(string nome, double? a, double? b, Melhor melhor, int casas, string sufixo)
        {
            var l = Informa(nome, a.HasValue ? Analise.F(a.Value, casas) + sufixo : "-", b.HasValue ? Analise.F(b.Value, casas) + sufixo : "-");
            if (melhor == Melhor.Nenhum || !a.HasValue || !b.HasValue || l.Textos[0] == l.Textos[1]) return l;
            l.Vence = a.Value > b.Value == (melhor == Melhor.Maior) ? 0 : 1;
            l.Vantagem = Math.Abs(a.Value - b.Value);
            return l;
        }

        public static LinhaDoDuelo Linha(string nome, double? a, double? b, Melhor melhor) { return Linha(nome, a, b, melhor, 0, ""); }

        public static LinhaDoDuelo Informa(string nome, string a, string b) { return new LinhaDoDuelo { Nome = nome, Textos = new[] { a, b } }; }

        /// Quando um dos dois, ou os dois, so se sabe por uma faixa. Um leva se a faixa dele fica toda para fora da do outro.
        public static LinhaDoDuelo Faixas(string nome, string a, string b, int menorA, int maiorA, int menorB, int maiorB, Melhor melhor)
        {
            var l = Informa(nome, a, b);
            if (melhor == Melhor.Nenhum || (menorA <= maiorB && menorB <= maiorA)) return l;
            l.Vence = menorA > maiorB == (melhor == Melhor.Maior) ? 0 : 1;
            l.Vantagem = Math.Abs(menorA + maiorA - menorB - maiorB) / 2.0;
            return l;
        }

        /// Nomes curtos para o alto das colunas: o primeiro nome; se for igual, o ultimo; se for tudo igual, com a idade ou um numero.
        public static string[] Curtos(string a, string b, int idadeA, int idadeB)
        {
            string[] x = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), y = b.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (x.Length == 0 || y.Length == 0) return new[] { "1", "2" };
            if (!Igual(x[0], y[0])) return new[] { x[0], y[0] };
            string fimA = x[x.Length - 1], fimB = y[y.Length - 1];
            if (!Igual(fimA, fimB)) return new[] { fimA, fimB };
            return idadeA != idadeB ? new[] { fimA + " " + idadeA, fimB + " " + idadeB } : new[] { fimA + " (1)", fimB + " (2)" };
        }

        private static bool Igual(string a, string b) { return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase); }

        /// As linhas em que um deles leva, da maior vantagem para a menor; no empate, a ordem da tela.
        public static List<LinhaDoDuelo> Leva(List<LinhaDoDuelo> linhas, int quem)
        {
            var r = new List<LinhaDoDuelo>();
            foreach (LinhaDoDuelo l in linhas)
            {
                if (l.Vence != quem) continue;
                int i = r.Count;
                while (i > 0 && r[i - 1].Vantagem < l.Vantagem) i--;
                r.Insert(i, l);
            }
            return r;
        }

        public static string Frase(List<LinhaDoDuelo> linhas, string a, string b)
        {
            int x = Leva(linhas, 0).Count, y = Leva(linhas, 1).Count, iguais = linhas.Count - x - y;
            return a + " é melhor em " + x + (x == 1 ? " atributo" : " atributos") + " e " + b + " em " + y + "." + (iguais == 0 ? "" : " Em " + iguais + " empatam.");
        }

        /// Os totais da temporada. Jogos e minutos so informam.
        public static List<LinhaDoDuelo> Totais(Ficha a, Ficha b)
        {
            var r = new List<LinhaDoDuelo>();
            r.Add(Linha("Jogos", a.V("J"), b.V("J"), Melhor.Nenhum));
            r.Add(Linha("Como titular", a.V("Tit"), b.V("Tit"), Melhor.Nenhum));
            r.Add(Linha("Minutos", a.Min, b.Min, Melhor.Nenhum));
            r.Add(Linha("Nota média", Nota(a), Nota(b), Melhor.Maior, 2, ""));
            r.Add(Linha("Melhor em campo", a.V("MelhorEmCampo"), b.V("MelhorEmCampo"), Melhor.Maior));
            if (a.Grupo != 0 || b.Grupo != 0)
            {
                r.Add(Linha("Gols", a.V("Gols"), b.V("Gols"), Melhor.Maior));
                r.Add(Linha("Assistências", a.V("Assist"), b.V("Assist"), Melhor.Maior));
            }
            r.Add(Linha("Erros que viraram gol", a.V("Erros"), b.V("Erros"), Melhor.Menor));
            r.Add(Linha("Cartões amarelos", a.V("Amarelos"), b.V("Amarelos"), Melhor.Menor));
            r.Add(Linha("Cartões vermelhos", a.V("Vermelhos"), b.V("Vermelhos"), Melhor.Menor));
            return r;
        }

        private static double? Nota(Ficha f) { return f.V("Nota") > 0 ? Analise.Corta(f.V("Nota")) : (double?)null; }

        /// Goleiro contra jogador de linha: os numeros sao de coisas diferentes.
        public static bool DaParaComparar(Ficha a, Ficha b) { return (a.Grupo == 0) == (b.Grupo == 0); }

        /// As mesmas medidas da analise, por 90 minutos ou em porcentagem.
        public static List<LinhaDoDuelo> Taxas(Ficha a, Ficha b)
        {
            var r = new List<LinhaDoDuelo>();
            if (!DaParaComparar(a, b)) return r;
            foreach (Medida m in Analise.Medidas(a.Grupo))
                r.Add(Linha(m.Nome, Taxa(m, a), Taxa(m, b), m.MenorMelhor ? Melhor.Menor : Melhor.Maior, m.Pct ? 0 : 2, m.Pct ? "%" : ""));
            return r;
        }

        private static double? Taxa(Medida m, Ficha f)
        {
            return f.Min < MinimoPor90 || (m.Pct && f.V(m.Peso) <= 0) ? (double?)null : m.Valor(f);
        }
    }
}
