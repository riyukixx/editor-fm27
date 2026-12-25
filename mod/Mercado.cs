// O que e do mercado: o valor do jogador, o preco que o clube pede por ele, a situacao de transferencia e de emprestimo, o comeco do
// contrato e os premios por titulo e por trofeu. E o sexo, para a busca.
// O valor de mercado e so para ver: o jogo o calcula de novo todo dia, e uma mudanca nele se perde. As travas estao em Conferencia.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    /// O mapa-mercado.json, escrito por _tools\mapear_mercado.py.
    internal class MapaMercado
    {
        /// Os bits da situacao: a venda pelo clube, para emprestimo, a venda a pedido dele e fora de emprestimo. O 128 o jogo usa para outra coisa.
        public const int Venda = 1, Emprestimo = 2, Pedido = 8, SemEmprestimo = 64, NaVenda = Venda | Pedido;
        /// ForaDoMercado: o valor que aqui quer dizer que o clube nao vende; o numero que o jogo usa para isso esta no mapa (ForaDeVenda).
        /// Preco -1: o clube nao pediu nenhum. A data 1/1/1900: ele nao esta a venda.
        public const int SemPreco = -1, ForaDoMercado = 300000000, SemData = 1 | 1900 << 16, PrecoMaximo = 500000000, PremioMaximo = 50000000, MaximoDePremios = 40;

        public string Build;
        /// A partir do uid. O valor e o preco ficam antes do ponteiro de tipo, e por isso recuam no veterano.
        public int Sexo, BitMulher, Valor, Preco, ForaDeVenda;
        /// A partir do contrato: Situacao, MotivoLista e MotivoEmprestimo (1 byte); Lista e DataInicio (o dia do ano nos 16 bits de baixo e o ano nos de cima).
        public readonly Dictionary<string, int> Campos = new Dictionary<string, int>();
        /// Os premios por titulo ficam numa lista no contrato; os por trofeu, numa lista fora dele.
        public int Titulos, TamanhoDoTitulo, ValorNoTitulo, Trofeus, TamanhoDoTrofeu, ValorNoTrofeu;

        public static int Data(int dia, int ano) { return dia | ano << 16; }

        /// O dia, sem a hora que o jogo guarda junto. Null se a data nao existir.
        public static DateTime? Dia(int data)
        {
            int dia = data & 0x1FF, ano = data >> 16;
            return dia < 1 || dia > (DateTime.IsLeapYear(Math.Max(1, Math.Min(9999, ano))) ? 366 : 365) || ano < 1900 || ano > 3000 ? (DateTime?)null : new DateTime(ano, 1, 1).AddDays(dia - 1);
        }

        public static MapaMercado Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaMercado { Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value };
            m.Sexo = Inteiro(t, "sexo");
            m.BitMulher = Inteiro(t, "bit_mulher");
            m.Valor = Inteiro(t, "valor");
            m.Preco = Inteiro(t, "preco");
            m.ForaDeVenda = Inteiro(t, "fora_de_venda");
            foreach (string c in new[] { "Situacao", "Lista", "MotivoLista", "MotivoEmprestimo", "DataInicio" }) m.Campos[c] = Inteiro(t, c);
            m.Titulos = Inteiro(t, "titulos");
            m.TamanhoDoTitulo = Inteiro(t, "tamanho_do_titulo");
            m.ValorNoTitulo = Inteiro(t, "valor_no_titulo");
            m.Trofeus = Inteiro(t, "trofeus");
            m.TamanhoDoTrofeu = Inteiro(t, "tamanho_do_trofeu");
            m.ValorNoTrofeu = Inteiro(t, "valor_no_trofeu");
            return m;
        }

        private static int Inteiro(string t, string campo)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": (-?\\d+)");
            if (!m.Success) throw new InvalidDataException("mapa do mercado sem o campo " + campo);
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }

    internal unsafe partial class Memoria
    {
        /// Null se falta o mapa: o resto da ficha continua funcionando.
        public MapaMercado Mercado;

        // O endereco do valor de cada premio, na ordem em que o jogo os mostra: os titulos e depois os trofeus. Null se a lista for absurda.
        private List<ulong> OndePremios(ulong contrato)
        {
            var r = new List<ulong>();
            ulong trofeus = Ponteiro(contrato + (ulong)Mercado.Trofeus);
            if (!JuntarPremios(r, contrato + (ulong)Mercado.Titulos, Mercado.TamanhoDoTitulo, Mercado.ValorNoTitulo)) return null;
            if (trofeus != 0 && (trofeus < 0x10000 || !JuntarPremios(r, trofeus, Mercado.TamanhoDoTrofeu, Mercado.ValorNoTrofeu))) return null;
            return r.Count <= MapaMercado.MaximoDePremios ? r : null;
        }

        private bool JuntarPremios(List<ulong> r, ulong lista, int tamanho, int valor)
        {
            var b = new byte[16];
            if (Ler(lista, b, 16) < 16) return false;
            ulong inicio = BitConverter.ToUInt64(b, 0), fim = BitConverter.ToUInt64(b, 8);
            if (inicio == 0) return fim == 0;
            if (inicio < 0x10000 || fim < inicio || fim - inicio > (ulong)(MapaMercado.MaximoDePremios * tamanho) || (fim - inicio) % (ulong)tamanho != 0) return false;
            for (ulong p = inicio; p < fim; p += (ulong)tamanho) r.Add(p + (ulong)valor);
            return true;
        }

        private static int TamanhoDoMercado(string campo) { return campo == "Situacao" || campo.StartsWith("Motivo", StringComparison.Ordinal) ? 1 : 4; }

        // Onde fica cada campo de quem tem contrato, ou null se ele nao tiver um ou algo for absurdo.
        private Dictionary<string, ulong> OndeMercado(uint uid, ulong onde)
        {
            ulong c = Mercado == null ? 0 : OndeContrato(uid, onde);
            List<ulong> premios = c == 0 ? null : OndePremios(c);
            if (premios == null) return null;
            var r = new Dictionary<string, ulong>();
            foreach (KeyValuePair<string, int> x in Mercado.Campos) r[x.Key] = c + (ulong)x.Value;
            r["Preco"] = Lugar(onde, Mercado.Preco);
            for (int i = 0; i < premios.Count; i++) r["Premio" + i.ToString(CultureInfo.InvariantCulture)] = premios[i];
            return r;
        }

        /// O valor de mercado em libras: MapaMercado.ForaDoMercado se o clube nao vende, ou null se nao der para ler. Tambem de quem nao tem contrato.
        public int? LerValor(uint uid, ulong onde)
        {
            var b = new byte[4];
            if (Mercado == null || !AindaEh(uid, onde) || Ler(Lugar(onde, Mercado.Valor), b, 4) < 4) return null;
            int v = BitConverter.ToInt32(b, 0);
            return v < 0 || v > 1000000000 ? (int?)null : v == Mercado.ForaDeVenda ? MapaMercado.ForaDoMercado : v;
        }

        /// Situacao, Lista, MotivoLista, MotivoEmprestimo, DataInicio, Preco e Premio0, Premio1... Null se nao houver contrato ou algum valor for absurdo.
        public Dictionary<string, int> LerMercado(uint uid, ulong onde)
        {
            Dictionary<string, ulong> onde1 = OndeMercado(uid, onde);
            if (onde1 == null) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[4];
            foreach (KeyValuePair<string, ulong> x in onde1)
            {
                int n = TamanhoDoMercado(x.Key);
                if (Ler(x.Value, b, n) < n) return null;
                v[x.Key] = n == 1 ? b[0] : BitConverter.ToInt32(b, 0);
                if (x.Key.StartsWith("Premio", StringComparison.Ordinal) && v[x.Key] < 0) return null;
            }
            return v["Preco"] >= MapaMercado.SemPreco && MapaMercado.Dia(v["Lista"]).HasValue && MapaMercado.Dia(v["DataInicio"]).HasValue ? v : null;
        }

        // So o que cabe no campo. O que faz sentido no jogo esta em Regras.Mercado.
        private static bool MercadoCabe(string campo, int valor)
        {
            if (TamanhoDoMercado(campo) == 1) return valor >= 0 && valor <= 255;
            return campo == "Lista" || campo == "DataInicio" ? MapaMercado.Dia(valor).HasValue : valor >= (campo == "Preco" ? MapaMercado.SemPreco : 0);
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarMercado(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            const string Mudou = "o contrato mudou de lugar na memoria; feche e abra o editor";
            Dictionary<string, int> atual = LerMercado(uid, onde);
            Dictionary<string, ulong> onde1 = OndeMercado(uid, onde);
            if (atual == null || onde1 == null || atual.Count != onde1.Count) return Mudou;
            foreach (Mudanca m in mudancas)
            {
                int agora;
                if (!atual.TryGetValue(m.Atributo, out agora) || !MercadoCabe(m.Atributo, m.Depois)) return "mudanca invalida em " + m.Atributo;
                if (agora != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
            }
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (processo.Escrever(onde1[mudancas[i].Atributo], mudancas[i].Depois, TamanhoDoMercado(mudancas[i].Atributo))) continue;
                for (int k = 0; k < i; k++) processo.Escrever(onde1[mudancas[k].Atributo], mudancas[k].Antes, TamanhoDoMercado(mudancas[k].Atributo));
                return "o Windows recusou a gravacao";
            }
            Dictionary<string, int> ficou = LerMercado(uid, onde);
            foreach (Mudanca m in mudancas)
            {
                int agora;
                if (ficou == null || !ficou.TryGetValue(m.Atributo, out agora) || agora != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            }
            return null;
        }
    }
}
