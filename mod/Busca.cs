// Procura de jogador pelo nome, sem ligar para acento nem maiuscula. Nao usa nada do Unity: _tools\TesteBusca.cs testa.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EditorInGame
{
    /// Um jogador lido da memoria, com o que a procura precisa.
    internal class Nomeado
    {
        public uint Uid;
        public int Indice, CA;
        /// Para o buscador de reforcos. FimAno: 0 sem contrato, -1 se ele nao tem data de fim ou nao deu para ler. Posicoes e Naturais: um bit por item de Busca.Posicoes.
        public int PA, NascDia, NascAno, FimDia, FimAno = -1, Posicoes, Naturais;
        /// Nome e o que o jogo mostra; Chave junta esse nome e o nome completo, ja sem acentos e com um espaco na frente.
        public string Nome, Chave;
        /// So quando ha Memoria.ParaFiltrar: o salario por semana em libras (-1 se nao deu para ler) e os atributos de 1 a 100, na ordem dele (0 se faltar no mapa).
        public int Salario = -1;
        public byte[] Atributos;
        /// So com o mapa do mercado. Valor: em libras, MapaMercado.ForaDoMercado se o clube nao vende, -1 se nao deu para ler. Situacao: os bits de MapaMercado.
        public bool Mulher;
        public int Valor = -1, Situacao;

        /// Uma copia com outros atributos.
        public Nomeado Com(byte[] atributos) { var n = (Nomeado)MemberwiseClone(); n.Atributos = atributos; return n; }
    }

    internal static class Busca
    {
        public const int MinimoDeLetras = 3;

        /// Nome no mapa, sigla e nome na tela, do gol ao ataque.
        public static readonly string[,] Posicoes =
        {
            { "PosGK", "GOL", "Goleiro" }, { "PosDC", "ZAG", "Zagueiro" }, { "PosDR", "LD", "Lateral dir." }, { "PosDL", "LE", "Lateral esq." },
            { "PosWBR", "ALD", "Ala dir." }, { "PosWBL", "ALE", "Ala esq." }, { "PosDM", "VOL", "Volante" }, { "PosMC", "MC", "Meio-campo" },
            { "PosMR", "MD", "Meia dir." }, { "PosML", "ME", "Meia esq." }, { "PosAMC", "MEI", "Meia-atacante" }, { "PosAMR", "PD", "Ponta dir." },
            { "PosAML", "PE", "Ponta esq." }, { "PosST", "ATA", "Atacante" }
        };
        private const string Especiais = "øłđðþßæœı";
        private static readonly string[] Trocas = { "o", "l", "d", "d", "th", "ss", "ae", "oe", "i" };

        /// Minusculas, sem acento, e so um espaco entre as palavras.
        public static string Simples(string texto)
        {
            var s = new StringBuilder();
            bool espaco = false;
            foreach (char c in (texto ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\'' || c == '\u2019' || c == '.') continue;
                if (!char.IsLetterOrDigit(c)) { espaco = s.Length > 0; continue; }
                if (espaco) s.Append(' ');
                espaco = false;
                int i = Especiais.IndexOf(c);
                if (i < 0) s.Append(c); else s.Append(Trocas[i]);
            }
            return s.ToString();
        }

        public static string Chave(string nome, string completo) { return " " + Simples(nome) + " " + Simples(completo); }

        /// Cada palavra digitada tem de comecar alguma palavra do nome. Primeiro o nome exato, depois os de CA maior.
        public static List<Nomeado> Procurar(List<Nomeado> todos, string texto, int maximo)
        {
            var achados = new List<Nomeado>();
            string alvo = Simples(texto);
            if (alvo.Length < MinimoDeLetras) return achados;
            string[] palavras = alvo.Split(' ');
            for (int i = 0; i < palavras.Length; i++) palavras[i] = " " + palavras[i];
            foreach (Nomeado n in todos)
            {
                bool serve = true;
                foreach (string p in palavras)
                    if (n.Chave.IndexOf(p, StringComparison.Ordinal) < 0) { serve = false; break; }
                if (serve) achados.Add(n);
            }
            string exato = " " + alvo + " ";
            achados.Sort(delegate(Nomeado a, Nomeado b)
            {
                bool ea = a.Chave.StartsWith(exato, StringComparison.Ordinal), eb = b.Chave.StartsWith(exato, StringComparison.Ordinal);
                if (ea != eb) return ea ? -1 : 1;
                return a.CA != b.CA ? b.CA.CompareTo(a.CA) : a.Uid.CompareTo(b.Uid);
            });
            if (achados.Count > maximo) achados.RemoveRange(maximo, achados.Count - maximo);
            return achados;
        }

        /// O jogo mostra "15", uma faixa "11-16" ou "-" (nao sabe). False se nao houver numero.
        public static bool Faixa(string texto, out int menor, out int maior)
        {
            menor = maior = 0;
            if (texto == null) return false;
            string[] p = texto.Trim().Split('-');
            if (p.Length > 2 || !int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out menor)) return false;
            maior = menor;
            if (p.Length == 2 && !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out maior)) return false;
            return menor >= 1 && maior <= 20 && menor <= maior;
        }
    }
}
