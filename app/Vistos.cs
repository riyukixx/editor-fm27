// O que o jogo mostra dos atributos de quem nao e do elenco: o numero certo, uma faixa ("11-16") ou nada. E o que o modo legit usa no
// lugar dos numeros da memoria. Cada resposta fica guardada ate a proxima leitura.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EditorInGame
{
    /// Um atributo como o jogo mostra, de 1 a 20.
    internal class Visto
    {
        public int Menor, Maior;
        public bool Exato { get { return Menor == Maior; } }
        public string Texto { get { return Menor.ToString(CultureInfo.InvariantCulture) + (Exato ? "" : " a " + Maior.ToString(CultureInfo.InvariantCulture)); } }
        /// Para a tela fazer conta: o numero, ou [menor, maior].
        public object Valor { get { return Exato ? (object)Menor : new[] { Menor, Maior }; } }
    }

    internal class Vistos
    {
        /// Quantos a busca confere com o jogo por vez, e quantos ela compara por inteiro. Mais que isto demora.
        public const int PorBusca = 800, PorInteiro = 200;
        /// A faixa do jogo pode ir ate este tanto acima do numero de verdade: quem esta abaixo do pedido por menos que isto tambem e conferido.
        /// Em 800 respostas do FM 27.2.1, a faixa mais larga tinha 8 numeros de ponta a ponta.
        public const int Folga = 8;

        private readonly Canal canal;
        private readonly object trava = new object();
        /// Por pessoa e atributo; null e "o jogo nao mostra".
        private readonly Dictionary<int, Dictionary<string, Visto>> lidos = new Dictionary<int, Dictionary<string, Visto>>();
        /// Uns atributos o jogo responde direto, outros so com o fim. Descoberto na primeira vez, para nao perguntar em dobro.
        private readonly Dictionary<string, string> forma = new Dictionary<string, string>();
        private static readonly string[] Fins = { "", "/PropertyValue" };

        public Vistos(Canal canal) { this.canal = canal; }

        public void Zerar() { lock (trava) lidos.Clear(); }

        /// Ele foi editado: o que o jogo mostra pode ter mudado.
        public void Esquecer(int pessoa) { lock (trava) lidos.Remove(pessoa); }

        /// Pergunta o que falta. Depois, De responde.
        public void Ler(ICollection<int> pessoas, ICollection<string> campos)
        {
            lock (trava)
            {
                var perguntas = new List<string>();
                foreach (int p in pessoas)
                {
                    Dictionary<string, Visto> dele;
                    if (!lidos.TryGetValue(p, out dele)) lidos[p] = dele = new Dictionary<string, Visto>();
                    foreach (string c in campos) if (!dele.ContainsKey(c)) foreach (string fim in Formas(c)) perguntas.Add(Pergunta(p, c, fim));
                }
                if (perguntas.Count == 0) return;
                Dictionary<string, string> r = canal.Perguntar(perguntas);
                foreach (int p in pessoas)
                    foreach (string c in campos)
                    {
                        if (lidos[p].ContainsKey(c)) continue;
                        Visto v = null;
                        foreach (string fim in Formas(c))
                        {
                            int menor, maior;
                            if (!Busca.Faixa(Leitor.Pega(r, Pergunta(p, c, fim)), out menor, out maior)) continue;
                            v = new Visto { Menor = menor, Maior = maior };
                            forma[c] = fim;
                            break;
                        }
                        lidos[p][c] = v;
                    }
            }
        }

        public Visto De(int pessoa, string campo)
        {
            lock (trava)
            {
                Dictionary<string, Visto> dele;
                Visto v;
                return lidos.TryGetValue(pessoa, out dele) && dele.TryGetValue(campo, out v) ? v : null;
            }
        }

        private string[] Formas(string campo) { string f; return forma.TryGetValue(campo, out f) ? new[] { f } : Fins; }

        private static string Pergunta(int pessoa, string campo, string fim) { return "pessoa:" + pessoa.ToString(CultureInfo.InvariantCulture) + "/Attribute" + campo + fim; }

        /// Ele com os numeros que o jogo mostra no lugar dos da memoria: o meio da faixa, e 0 onde o jogo nao mostra. Antes, Ler.
        public Nomeado Mascarar(Nomeado n)
        {
            var a = new byte[Rotulos.Buscaveis.Length];
            for (int i = 0; i < a.Length; i++)
            {
                Visto v = De(n.Indice, Rotulos.Buscaveis[i]);
                if (v != null) a[i] = (byte)((v.Menor + v.Maior) * 5 / 2);
            }
            return n.Com(a);
        }

        /// Os atributos da ficha que o jogo nao mostra com exatidao.
        public static IEnumerable<string> DaFicha()
        {
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) yield return Rotulos.Campos[i, 0];
            for (int i = 0; i < Rotulos.DoGoleiro.GetLength(0); i++) yield return Rotulos.DoGoleiro[i, 0];
        }

        /// Troca, na ficha, o numero que o jogo nao mostra pelo que ele mostra. Sem o numero, a tela nao deixa editar.
        public Dictionary<string, object> NaFicha(int pessoa, Dictionary<string, object> ficha)
        {
            var campos = new List<string>(DaFicha());
            Ler(new[] { pessoa }, campos);
            Dictionary<string, object> valores = (Dictionary<string, object>)ficha["valores"], originais = (Dictionary<string, object>)ficha["originais"], vistos = Paineis.D();
            foreach (string c in campos)
            {
                Visto v = De(pessoa, c);
                if (!valores.ContainsKey(c) || (v != null && v.Exato)) continue;
                valores.Remove(c);
                originais.Remove(c);
                vistos[c] = v == null ? "-" : v.Texto;
            }
            ficha["vistos"] = vistos;
            return ficha;
        }
    }
}