// O buscador de reforcos: filtra e ordena os jogadores do save. Nao usa nada do Unity: _tools\TesteReforcos.cs testa.
using System;
using System.Collections.Generic;

namespace EditorInGame
{
    internal enum PrazoDoContrato { Qualquer, SeisMeses, UmAno, SemClube }

    internal enum OrdemDosReforcos { PA, CA, Idade, Contrato, Salario }

    internal class FiltroDeReforcos
    {
        public const int IdadeMinima = 14, IdadeMaxima = 45, Teto = 200;

        /// Um bit para cada item de Busca.Posicoes. Zero: qualquer posicao. Com mais de uma, serve quem joga em alguma delas.
        public int Posicoes;
        public int IdadeDe = IdadeMinima, IdadeAte = IdadeMaxima, CA, PA;
        public PrazoDoContrato Prazo = PrazoDoContrato.Qualquer;
        public OrdemDosReforcos Ordem = OrdemDosReforcos.PA;

        /// A idade minima nunca passa da maxima: quem anda empurra a outra.
        public void MudarIdade(bool ate, int valor)
        {
            valor = Math.Max(IdadeMinima, Math.Min(IdadeMaxima, valor));
            if (ate) { IdadeAte = valor; IdadeDe = Math.Min(IdadeDe, valor); }
            else { IdadeDe = valor; IdadeAte = Math.Max(IdadeAte, valor); }
        }
    }

    internal static class Reforcos
    {
        public const int SemContrato = 0, ContratoDesconhecido = -1;

        /// Anos completos, ou -1 se a data nao fizer sentido.
        public static int Idade(Nomeado n, DateTime hoje)
        {
            if (n.NascAno < 1900 || n.NascAno > hoje.Year || n.NascDia < 1 || n.NascDia > 366) return -1;
            return Memoria.Idade(n.NascAno, n.NascDia, hoje);
        }

        public static bool Serve(Nomeado n, FiltroDeReforcos f, DateTime hoje)
        {
            if (n.CA < f.CA || n.PA < f.PA || (f.Posicoes != 0 && (n.Posicoes & f.Posicoes) == 0)) return false;
            if (f.Prazo == PrazoDoContrato.SemClube) { if (n.FimAno != SemContrato) return false; }
            else if (f.Prazo != PrazoDoContrato.Qualquer)
            {
                if (n.FimAno <= SemContrato) return false;
                DateTime limite = f.Prazo == PrazoDoContrato.UmAno ? hoje.AddYears(1) : hoje.AddMonths(6);
                int fim = n.FimAno * 400 + n.FimDia;
                if (fim < hoje.Year * 400 + hoje.DayOfYear || fim > limite.Year * 400 + limite.DayOfYear) return false; // ha contratos ja vencidos em ligas paradas
            }
            int idade = Idade(n, hoje);
            return idade >= f.IdadeDe && idade <= f.IdadeAte;
        }

        /// Os melhores primeiro, ate o maximo; total diz quantos servem. Fora do resultado: quem esta em menos (os indices do seu elenco).
        public static List<Nomeado> Procurar(List<Nomeado> todos, FiltroDeReforcos f, DateTime hoje, HashSet<int> menos, int maximo, out int total)
        {
            var servem = new List<Nomeado>();
            foreach (Nomeado n in todos) if (!menos.Contains(n.Indice) && Serve(n, f, hoje)) servem.Add(n);
            total = servem.Count;
            Nomeado[] itens = servem.ToArray();
            var chaves = new long[itens.Length];
            for (int i = 0; i < itens.Length; i++) chaves[i] = Chave(itens[i], f.Ordem, hoje, i);
            Array.Sort(chaves, itens);
            var achados = new List<Nomeado>();
            for (int i = 0; i < itens.Length && i < maximo; i++) achados.Add(itens[i]);
            return achados;
        }

        // Um numero so, que cresce do melhor para o pior: a coluna escolhida, depois PA, CA e a ordem de chegada. Assim ordenar 200 mil e rapido.
        private static long Chave(Nomeado n, OrdemDosReforcos ordem, DateTime hoje, int i)
        {
            long primeiro = ordem == OrdemDosReforcos.PA ? 1000 - n.PA : ordem == OrdemDosReforcos.CA ? 1000 - n.CA : ordem == OrdemDosReforcos.Idade ? Idade(n, hoje) :
                ordem == OrdemDosReforcos.Salario ? (n.FimAno == SemContrato ? 0 : n.Salario < 0 ? 2000000 : Math.Min(n.Salario + 1, 1999999)) :
                n.FimAno == ContratoDesconhecido ? 2000000 : n.FimAno * 400 + n.FimDia;
            return (primeiro << 42) + ((long)(1000 - n.PA) << 32) + ((long)(1000 - n.CA) << 22) + (i & 0x3FFFFF);
        }

        /// As siglas, as naturais primeiro. As que nao couberem viram reticencias.
        public static string Posicoes(Nomeado n, int maximo)
        {
            var s = new List<string>();
            for (int volta = 0; volta < 2; volta++)
                for (int i = 0; i < Busca.Posicoes.GetLength(0); i++)
                    if ((n.Posicoes >> i & 1) == 1 && ((n.Naturais >> i & 1) == 1) == (volta == 0)) s.Add(Busca.Posicoes[i, 1]);
            if (s.Count == 0) return "-";
            bool sobra = s.Count > maximo;
            if (sobra) s.RemoveRange(maximo, s.Count - maximo);
            return string.Join(", ", s.ToArray()) + (sobra ? "\u2026" : "");
        }

        /// O fim do contrato em mes/ano.
        public static string Contrato(Nomeado n)
        {
            if (n.FimAno == SemContrato) return "sem clube";
            if (n.FimAno < 1900 || n.FimDia < 1 || n.FimDia > 366) return "sem data";
            DateTime d = new DateTime(n.FimAno, 1, 1).AddDays(n.FimDia - 1);
            return d.Month.ToString("00") + "/" + d.Year;
        }
    }
}
