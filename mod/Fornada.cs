// Os garotos da proxima fornada da base. O jogo cria todos semanas antes de eles chegarem e nao mostra nenhum: diz so o que espera de cada
// posicao. Aqui eles sao lidos, nunca mudados. O lugar de cada coisa esta no mapa-fornada.json, escrito por _tools\mapear_fornada.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal class MapaFornada
    {
        public string Build;
        public ulong Tipo;
        /// Tudo a partir do comeco do registro. DoUid: quanto somar ao lugar de um atributo no jogador comum, que e contado do uid dele.
        public int Tamanho, DoUid, FimDosAtributos, Nascimento, Altura, Uid, CA, PA, Time, Nacao, Cidade, Primeiro, Sobrenome, Conhecido, NomeDoLugar;

        public static MapaFornada Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaFornada { Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value };
            m.Tipo = ulong.Parse(Regex.Match(t, "\"tipo\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            m.Tamanho = Inteiro(t, "tamanho");
            m.DoUid = Inteiro(t, "do_uid");
            m.FimDosAtributos = Inteiro(t, "fim_dos_atributos");
            m.Nascimento = Inteiro(t, "nascimento");
            m.Altura = Inteiro(t, "altura");
            m.Uid = Inteiro(t, "uid");
            m.CA = Inteiro(t, "ca");
            m.PA = Inteiro(t, "pa");
            m.Time = Inteiro(t, "time");
            m.Nacao = Inteiro(t, "nacao");
            m.Cidade = Inteiro(t, "cidade");
            m.Primeiro = Inteiro(t, "primeiro");
            m.Sobrenome = Inteiro(t, "sobrenome");
            m.Conhecido = Inteiro(t, "conhecido");
            m.NomeDoLugar = Inteiro(t, "nome_do_lugar");
            return m;
        }

        private static int Inteiro(string t, string campo)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": (-?\\d+)");
            if (!m.Success) throw new InvalidDataException("mapa da fornada sem o campo " + campo);
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        /// O mesmo marcador de tipo existe dentro de todo jogador comum: aqui ficam so os registros soltos, com data, altura, CA e PA possiveis.
        public bool Parece(byte[] b)
        {
            int dia = BitConverter.ToUInt16(b, Nascimento), ano = BitConverter.ToUInt16(b, Nascimento + 2), ca = BitConverter.ToUInt16(b, CA), pa = BitConverter.ToUInt16(b, PA);
            return dia >= 1 && dia <= 366 && ano >= 1990 && ano < 2200 && b[Altura] >= 120 && b[Altura] <= 230 && ca >= 1 && ca <= pa && pa <= 200 && BitConverter.ToUInt32(b, Uid) != 0 && BitConverter.ToUInt64(b, Time) != 0;
        }
    }

    internal class Garoto
    {
        public uint Uid;
        /// O numero no jogo do clube em que ele vai chegar.
        public int Clube, CA, PA, Altura, NascDia, NascAno;
        public string Nome = "", Nacao = "", Cidade = "";
        /// Posicoes de 1 a 20 e atributos de 1 a 100, com os nomes do mapa do jogador.
        public readonly Dictionary<string, int> Valores = new Dictionary<string, int>();
    }

    internal unsafe partial class Memoria
    {
        /// So o app preenche, antes de Procurar.
        public MapaFornada Fornada = null;
        public ulong TipoDaFornada = 0;
        private readonly List<ulong> garotos = new List<ulong>();

        private void AnotarGaroto(byte* b, int sobra, ulong onde)
        {
            // Quase todos sao jogadores comuns: a data decide sem mais nenhuma leitura.
            if (sobra >= Fornada.Tamanho)
            {
                int dia = *(ushort*)(b + Fornada.Nascimento), ano = *(ushort*)(b + Fornada.Nascimento + 2);
                if (dia < 1 || dia > 366 || ano < 1990 || ano >= 2200) return;
            }
            garotos.Add(onde);
        }

        /// So de clubes que o jogo reconhece. Vazia se ele ainda nao criou ninguem.
        public List<Garoto> LerFornada()
        {
            var r = new List<Garoto>();
            if (Fornada == null || transf == null || Clube == null) return r;
            var vistos = new HashSet<uint>();
            var b = new byte[Fornada.Tamanho];
            var i4 = new byte[4];
            foreach (ulong onde in garotos)
            {
                if (Ler(onde, b, b.Length) < b.Length || BitConverter.ToUInt64(b, 0) != TipoDaFornada || !Fornada.Parece(b)) continue;
                ulong clube = ClubeDoTime(BitConverter.ToUInt64(b, Fornada.Time));
                if (clube == 0 || Ler(clube + (ulong)Clube.Indice, i4, 4) < 4) continue;
                var g = new Garoto { Uid = BitConverter.ToUInt32(b, Fornada.Uid), Clube = BitConverter.ToInt32(i4, 0), CA = BitConverter.ToUInt16(b, Fornada.CA), PA = BitConverter.ToUInt16(b, Fornada.PA), Altura = b[Fornada.Altura],
                    NascDia = BitConverter.ToUInt16(b, Fornada.Nascimento), NascAno = BitConverter.ToUInt16(b, Fornada.Nascimento + 2), Nacao = NomeDoLugar(b, Fornada.Nacao), Cidade = NomeDoLugar(b, Fornada.Cidade) };
                g.Nome = Texto(b, Fornada.Conhecido);
                if (g.Nome.Length == 0) g.Nome = (Texto(b, Fornada.Primeiro) + " " + Texto(b, Fornada.Sobrenome)).Trim();
                bool certo = g.Nome.Length > 0;
                foreach (Dictionary<string, int> campos in new[] { Mapa.Atributos, Mapa.Extras })
                    foreach (KeyValuePair<string, int> c in campos)
                    {
                        int p = c.Value + Fornada.DoUid;
                        if (p < 8 || p >= Fornada.FimDosAtributos) continue; // a personalidade fica em outro lugar, que nao foi achado
                        certo &= b[p] >= 1 && b[p] <= 100;
                        g.Valores[c.Key] = b[p];
                    }
                if (certo && vistos.Add(g.Uid)) r.Add(g);
            }
            return r;
        }

        // O texto de um pais ou de uma cidade, que fica um pouco depois do comeco do objeto.
        private string NomeDoLugar(byte[] objeto, int onde)
        {
            ulong lugar = BitConverter.ToUInt64(objeto, onde);
            return lugar < 0x10000 || lugar > 0x7FFFFFFFFFFFUL ? "" : Texto(BitConverter.GetBytes(lugar + (ulong)Fornada.NomeDoLugar), 0);
        }
    }
}