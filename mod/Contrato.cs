// Os detalhes do contrato: premio de lealdade, camisa, tempo de jogo, felicidade e a lista de bonus e clausulas.
// O salario e o fim do contrato ficam em Memoria.cs. As travas estao em Conferencia.cs.
//
// A lista tem um item de 8 bytes para cada bonus ou clausula: o valor em libras (-1 se nao usa), um extra (percentual, numero de
// jogos ou os dias ate vencer; 65535 se nao usa) e o tipo. O jogo guarda a lista em blocos de 16 em 16 bytes: quem tem numero
// impar de itens tem lugar para mais um. Nada aqui pede memoria: sem lugar, nao da para acrescentar.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    /// Um tipo de bonus ou clausula e a propriedade em que o jogo responde o numero dele.
    internal class TipoDeItem
    {
        public int Tipo;
        /// dinheiro, porcento, jogos, anos, valor+gols, valor+jogos...; "fixo": so da para ver e tirar.
        public string Forma, Propriedade, Segunda, Nome;

        public bool Fixo { get { return Forma == "fixo"; } }
        public bool ComDois { get { return Forma.StartsWith("valor+", StringComparison.Ordinal); } }
        public bool TemValor { get { return Forma == "dinheiro" || ComDois; } }
        /// As clausulas de rescisao podem ter data para vencer.
        public bool Vence { get { return Propriedade.Contains("ReleaseClause"); } }

        /// Na tela, os bonus ficam separados das clausulas.
        public bool EhBonus { get { return Propriedade.Contains("Bonus"); } }

        public int TetoDoExtra { get { return Forma == "anos" ? 5 : 100; } }

        /// O numero que a propriedade principal mostra.
        public int Principal(int valor, int extra) { return TemValor ? valor : extra; }

        public bool Aceita(int valor, int extra)
        {
            if (Fixo) return false;
            if (TemValor ? valor < 1 || valor > (Vence ? MapaContrato.RescisaoMaxima : MapaContrato.ValorMaximo) : valor != -1) return false;
            if (Forma == "dinheiro") return extra == MapaContrato.SemExtra || (Vence && extra >= 1 && extra <= MapaContrato.DiasMaximos);
            return extra >= 1 && extra <= TetoDoExtra;
        }
    }

    /// O mapa-contrato.json.
    internal class MapaContrato
    {
        /// Meio bilhao de libras e onde as clausulas de rescisao do proprio jogo param. O maior bonus visto nele e 17 vezes menor que o maximo daqui.
        public const int RescisaoMaxima = 500000000, SemExtra = 65535, SemCamisa = 255, ValorMaximo = 50000000, DiasMaximos = 7300, MaximoDeItens = 50, Temporadas = 4;

        public string Build;
        public readonly Dictionary<string, int> Campos = new Dictionary<string, int>();
        /// Onde fica a lista (comeco, fim e fim do espaco), e se quem tem numero impar de itens tem lugar para mais um.
        public int Lista;
        public bool Vaga;
        public readonly SortedDictionary<int, TipoDeItem> Itens = new SortedDictionary<int, TipoDeItem>();
        /// Tempo de jogo combinado: codigo na memoria -> numero com que o jogo ordena (e pelo qual responde), e o nome.
        public readonly SortedDictionary<int, int> Ordem = new SortedDictionary<int, int>();
        public readonly Dictionary<int, string> Tempos = new Dictionary<int, string>();

        public static MapaContrato Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaContrato();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            foreach (Match a in Regex.Matches(Regex.Match(t, "\"campos\": \\{([^}]*)\\}").Groups[1].Value, "\"(\\w+)\": (\\d+)"))
                m.Campos[a.Groups[1].Value] = Inteiro(a.Groups[2].Value);
            m.Lista = Inteiro(Regex.Match(t, "\"lista\": (\\d+)").Groups[1].Value);
            m.Vaga = Regex.IsMatch(t, "\"vaga\": true");
            foreach (Match a in Regex.Matches(t, "\"(\\d+)\\|([^|\"]+)\\|([^|\"]*)\\|([^|\"]*)\\|([^|\"]+)\""))
            {
                int tipo = Inteiro(a.Groups[1].Value);
                m.Itens[tipo] = new TipoDeItem { Tipo = tipo, Forma = a.Groups[2].Value, Propriedade = a.Groups[3].Value, Segunda = a.Groups[4].Value, Nome = a.Groups[5].Value };
            }
            foreach (Match a in Regex.Matches(t, "\"(\\d+)\\|(\\d+)\\|([^|\"]+)\""))
            {
                m.Ordem[Inteiro(a.Groups[1].Value)] = Inteiro(a.Groups[2].Value);
                m.Tempos[Inteiro(a.Groups[1].Value)] = a.Groups[3].Value;
            }
            foreach (string c in new[] { "Lealdade", "EntrouDia", "EntrouAno", "Tempo", "TempoAntes", "Felicidade", "Satisfacao", "Camisa", "TempoFuturo", "AnoDoFuturo" })
                if (!m.Campos.ContainsKey(c)) throw new InvalidDataException("mapa do contrato sem " + c);
            if (m.Itens.Count == 0 || m.Ordem.Count == 0) throw new InvalidDataException("mapa do contrato sem os itens ou os tempos de jogo");
            return m;
        }

        private static int Inteiro(string t) { return int.Parse(t, CultureInfo.InvariantCulture); }

        /// Os tempos de jogo de goleiro e os de jogador de linha sao outros; alguns servem aos dois. O 14 e do time B: o jogo nao oferece.
        public static bool TempoServe(int codigo, bool goleiro) { return codigo != 14 && (codigo >= 15 && codigo <= 21 ? goleiro : codigo > 9 || !goleiro); }
    }

    internal unsafe partial class Memoria
    {
        /// Null se falta o mapa: o resto do contrato continua funcionando.
        public MapaContrato Detalhes;

        private struct Itens { public ulong Inicio; public int Quantos, Cabe, Lugares; }

        private bool AcharItens(ulong contrato, out Itens l)
        {
            l = new Itens();
            ulong cabecalho = contrato + (ulong)Detalhes.Lista, fim = Ponteiro(cabecalho + 8), cabe = Ponteiro(cabecalho + 16);
            l.Inicio = Ponteiro(cabecalho);
            if (l.Inicio == 0) return fim == 0 && cabe == 0;
            const ulong maximo = MapaContrato.MaximoDeItens * 8;
            if (l.Inicio < 0x10000 || fim < l.Inicio || cabe < fim || cabe - l.Inicio > maximo || (fim - l.Inicio) % 8 != 0 || (cabe - l.Inicio) % 8 != 0) return false;
            l.Quantos = (int)((fim - l.Inicio) / 8);
            l.Cabe = l.Lugares = (int)((cabe - l.Inicio) / 8);
            if (Detalhes.Vaga && l.Cabe % 2 == 1 && l.Inicio % 16 == 0) l.Lugares++;
            return true;
        }

        private static int TamanhoDoDetalhe(string campo) { return campo == "Lealdade" ? 4 : campo == "EntrouDia" || campo == "EntrouAno" || campo == "AnoDoFuturo" ? 2 : 1; }

        // "Futuro0" a "Futuro3" sao as quatro temporadas a partir de AnoDoFuturo.
        private ulong OndeDetalhe(ulong contrato, string campo)
        {
            int p = campo.StartsWith("Futuro", StringComparison.Ordinal) ? Detalhes.Campos["TempoFuturo"] + campo[6] - '0' : Detalhes.Campos[campo];
            return contrato + (ulong)p;
        }

        /// Os detalhes do contrato, ou null se nao houver contrato ou algum valor for absurdo. A lista vem em Itens (quantos),
        /// Lugares (quantos cabem) e ItemNTipo, ItemNValor e ItemNExtra, tambem dos lugares vagos.
        public Dictionary<string, int> LerDetalhes(uint uid, ulong onde)
        {
            ulong c = Detalhes == null ? 0 : OndeContrato(uid, onde);
            Itens l;
            if (c == 0 || !AcharItens(c, out l)) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[4];
            foreach (string campo in new[] { "Lealdade", "EntrouDia", "EntrouAno", "Tempo", "TempoAntes", "Felicidade", "Satisfacao", "Camisa", "AnoDoFuturo", "Futuro0", "Futuro1", "Futuro2", "Futuro3" })
            {
                int n = TamanhoDoDetalhe(campo);
                if (Ler(OndeDetalhe(c, campo), b, n) < n) return null;
                v[campo] = n == 4 ? BitConverter.ToInt32(b, 0) : n == 2 ? BitConverter.ToUInt16(b, 0) : campo == "Felicidade" || campo == "Satisfacao" ? (int)(sbyte)b[0] : b[0];
            }
            v["EntrouDia"] &= 0x1FF;
            if (v["Lealdade"] < 0 || v["Felicidade"] < -100 || v["Felicidade"] > 100 || v["Satisfacao"] < -100 || v["Satisfacao"] > 100) return null;
            v["Itens"] = l.Quantos;
            v["Lugares"] = l.Lugares;
            var itens = new byte[l.Lugares * 8];
            if (itens.Length > 0 && Ler(l.Inicio, itens, itens.Length) < itens.Length) return null;
            for (int i = 0; i < l.Lugares; i++)
            {
                v["Item" + i + "Valor"] = BitConverter.ToInt32(itens, i * 8);
                v["Item" + i + "Extra"] = BitConverter.ToUInt16(itens, i * 8 + 4);
                v["Item" + i + "Tipo"] = BitConverter.ToUInt16(itens, i * 8 + 6);
                if (i < l.Quantos && v["Item" + i + "Tipo"] > 255) return null;
            }
            return v;
        }

        /// So o que cabe no campo. O que faz sentido no contrato esta em Regras.Detalhes.
        private static bool DetalheCabe(string campo, int valor)
        {
            if (campo == "Lealdade") return valor >= 0;
            if (campo == "Felicidade" || campo == "Satisfacao") return valor >= -100 && valor <= 100;
            if (campo.EndsWith("Valor", StringComparison.Ordinal)) return valor >= -1;
            if (campo.EndsWith("Extra", StringComparison.Ordinal)) return valor >= 0 && valor <= 65535;
            return valor >= 0 && valor <= 255 && (campo == "Tempo" || campo == "Camisa" || campo == "Itens" || campo.StartsWith("Futuro", StringComparison.Ordinal) || campo.StartsWith("Item", StringComparison.Ordinal));
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarDetalhes(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerDetalhes(uid, onde);
            if (atual == null) return "o contrato mudou de lugar na memoria; feche e abra o editor";
            foreach (Mudanca m in mudancas)
            {
                int agora;
                if (!atual.TryGetValue(m.Atributo, out agora) || !DetalheCabe(m.Atributo, m.Depois)) return "mudanca invalida em " + m.Atributo;
                if (agora != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
                if (m.Atributo == "Itens" && (m.Depois < 1 || m.Depois > atual["Lugares"])) return "a lista de bonus e clausulas nao comporta " + m.Depois + " itens";
            }
            // Quando a lista cresce, primeiro entram os itens e so no fim o tamanho novo passa a valer.
            var ordem = new List<Mudanca>(mudancas.FindAll(delegate(Mudanca m) { return m.Atributo != "Itens"; }));
            ordem.AddRange(mudancas.FindAll(delegate(Mudanca m) { return m.Atributo == "Itens"; }));
            ulong c = OndeContrato(uid, onde);
            for (int i = 0; i < ordem.Count; i++)
                if (!EscreverDetalhe(c, ordem[i].Atributo, ordem[i].Depois))
                {
                    for (int k = i; k >= 0; k--) EscreverDetalhe(c, ordem[k].Atributo, ordem[k].Antes);
                    return "o Windows recusou a gravacao";
                }
            Dictionary<string, int> ficou = LerDetalhes(uid, onde);
            foreach (Mudanca m in mudancas)
            {
                int agora;
                if (ficou != null && ficou.TryGetValue(m.Atributo, out agora) && agora == m.Depois) continue;
                for (int k = ordem.Count - 1; k >= 0; k--) EscreverDetalhe(c, ordem[k].Atributo, ordem[k].Antes);
                return "o valor de " + m.Atributo + " nao ficou gravado";
            }
            return null;
        }

        private bool EscreverDetalhe(ulong contrato, string campo, int valor)
        {
            if (campo != "Itens" && !campo.StartsWith("Item", StringComparison.Ordinal)) return processo.Escrever(OndeDetalhe(contrato, campo), valor, TamanhoDoDetalhe(campo));
            Itens l;
            if (!AcharItens(contrato, out l) || l.Inicio == 0) return false;
            if (campo == "Itens")
            {
                ulong cabecalho = contrato + (ulong)Detalhes.Lista, fim = l.Inicio + (ulong)valor * 8;
                return (valor <= l.Cabe || processo.EscreverLongo(cabecalho + 16, fim)) && processo.EscreverLongo(cabecalho + 8, fim);
            }
            Match m = Regex.Match(campo, "^Item(\\d+)(Valor|Extra|Tipo)$");
            int qual = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : l.Lugares;
            if (qual >= l.Lugares) return false;
            string parte = m.Groups[2].Value;
            return processo.Escrever(l.Inicio + (ulong)(qual * 8 + (parte == "Valor" ? 0 : parte == "Extra" ? 4 : 6)), valor, parte == "Valor" ? 4 : 2);
        }
    }
}
