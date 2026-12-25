// Quanto de CA um conjunto de atributos pede. Os pesos vem do mapa-ca.json, escrito por _tools\medir_ca.py, que explica a conta.
// So faz conta: nao depende do jogo nem da tela.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal class ContaCA
    {
        private static readonly int[] Faixas = { 8, 10, 12, 15, 18 };

        public string Build;
        /// Em 95% dos jogadores a conta erra ate isto, em pontos de CA.
        public double Erro;
        private readonly double[] desconto = new double[21], outras = new double[Faixas.Length];
        private readonly Dictionary<string, Dictionary<string, double>> pesos = new Dictionary<string, Dictionary<string, double>>();

        public static ContaCA Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var c = new ContaCA { Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value };
            c.Erro = Numero(Regex.Match(t, "\"erro\": ([\\d.]+)").Groups[1].Value);
            foreach (Match grupo in Regex.Matches(t, "\"(\\w+)\": \\{([^{}]*)\\}"))
            {
                var valores = new Dictionary<string, double>();
                foreach (Match v in Regex.Matches(grupo.Groups[2].Value, "\"(\\w+)\": (-?[\\d.]+)")) valores[v.Groups[1].Value] = Numero(v.Groups[2].Value);
                string nome = grupo.Groups[1].Value;
                if (nome == "desconto") for (int i = 0; i <= 20; i++) c.desconto[i] = valores["Nota" + i];
                else if (nome == "outras") for (int i = 0; i < Faixas.Length; i++) c.outras[i] = valores["De" + Faixas[i]];
                else c.pesos[nome] = valores;
            }
            if (c.pesos.Count != 14) throw new InvalidDataException("mapa-ca.json incompleto");
            return c;
        }

        private static double Numero(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// Vale a posicao que pede mais CA, mais um tanto por cada outra que ele joga. NaN se faltar algum valor.
        public double Calcular(Func<string, int> valor)
        {
            double maior = double.NegativeInfinity;
            string qual = null;
            foreach (KeyValuePair<string, Dictionary<string, double>> p in pesos)
            {
                double soma = -desconto[Nota(valor(p.Key))];
                foreach (KeyValuePair<string, double> a in p.Value) soma += a.Key == "Base" ? a.Value : a.Value * valor(a.Key);
                if (soma > maior) { maior = soma; qual = p.Key; }
            }
            foreach (string p in pesos.Keys)
            {
                if (p == qual) continue;
                int nota = Nota(valor(p));
                for (int i = Faixas.Length - 1; i >= 0; i--)
                    if (nota >= Faixas[i]) { maior += outras[i]; break; }
            }
            return maior;
        }

        private static int Nota(int n) { return Math.Max(0, Math.Min(20, n)); }

        /// Quanto a conta erra neste jogador. Mais que o erro normal ja nao e erro: sao atributos acima do CA.
        public double Desvio(Dictionary<string, int> valores)
        {
            return Math.Min(Calcular(delegate(string c) { return valores[c]; }) - valores["CA"], Erro);
        }

        /// O CA que os valores pedem, descontado o desvio do jogador.
        public int Pedido(Func<string, int> valor, double desvio)
        {
            return Math.Max(1, (int)Math.Round(Calcular(valor) - desvio));
        }

        /// Abaixo disto (5 na tela) o ajuste nao leva ninguem, e ninguem perde mais que isto (2 na tela).
        public const int PisoDoAjuste = 25, MaiorPerda = 10;

        /// Poe os alvos e faz o jogador caber em "limite" de CA; devolve so o que muda. Para caber, primeiro baixa junto, de 1 em 1,
        /// quem esta em podemBaixar e nao e alvo; se nao bastar, os alvos que subiram descem juntos.
        public Dictionary<string, int> Encaixar(Dictionary<string, int> valores, Dictionary<string, int> alvos, double desvio, int limite, IEnumerable<string> podemBaixar)
        {
            var v = new Dictionary<string, int>(valores);
            foreach (KeyValuePair<string, int> a in alvos) v[a.Key] = a.Value;
            Func<bool> cabe = delegate { return Pedido(delegate(string c) { return v[c]; }, desvio) <= limite; };
            var outros = new List<string>();
            double antes = Calcular(delegate(string c) { return v[c]; });
            // Quem nao pesa nesta posicao fica como esta: baixar so estragaria.
            foreach (string c in podemBaixar)
                if (!alvos.ContainsKey(c) && v.ContainsKey(c) && v[c] > PisoDoAjuste && Calcular(delegate(string x) { return x == c ? v[x] - 20 : v[x]; }) < antes - 0.01) outros.Add(c);
            for (bool mexeu = true; mexeu && !cabe(); )
            {
                mexeu = false;
                foreach (string c in outros) if (v[c] > PisoDoAjuste && v[c] > valores[c] - MaiorPerda) { v[c]--; mexeu = true; }
            }
            for (bool mexeu = true; mexeu && !cabe(); )
            {
                mexeu = false;
                foreach (string c in alvos.Keys) if (v[c] > valores[c]) { v[c]--; mexeu = true; }
            }
            var r = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> x in v) if (x.Value != valores[x.Key]) r[x.Key] = x.Value;
            return r;
        }

        public bool Serve(Dictionary<string, int> valores)
        {
            if (!valores.ContainsKey("CA") || !valores.ContainsKey("PA")) return false;
            foreach (KeyValuePair<string, Dictionary<string, double>> p in pesos)
            {
                if (!valores.ContainsKey(p.Key)) return false;
                foreach (string a in p.Value.Keys) if (a != "Base" && !valores.ContainsKey(a)) return false;
            }
            return true;
        }
    }
}
