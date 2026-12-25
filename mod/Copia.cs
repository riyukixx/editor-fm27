// A copia do save feita antes da primeira gravacao. Nao usa nada do Unity: _tools\TesteCopia.cs testa este arquivo fora do FM.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal static class Copia
    {
        /// Quantas copias recentes ficam por save. Alem delas fica a ultima de um dia anterior.
        public const int Recentes = 3;
        private const string Marca = " (antes do editor ";
        public const string Formato = "yyyy-MM-dd HH'h'mm'm'ss";
        private const long Folga = 2L * 1024 * 1024 * 1024;

        public static string PastaDoFM()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Sports Interactive", "Football Manager 27");
        }

        /// O jogo responde "meu save" (gravado 15 vezes), com a frase no idioma dele. O nome e o que esta entre as aspas.
        public static string NomeDoSave(string resposta)
        {
            Match m = Regex.Match(resposta ?? "", "^\\s*[\"\u201C\u201D\u201E\u00AB](.+)[\"\u201C\u201D\u00BB]");
            return m.Success ? m.Groups[1].Value : (resposta ?? "").Trim();
        }

        /// O arquivo do save aberto, ou null se nao der para saber qual e.
        public static string ArquivoDoSave(string pastaDoFM, string nome)
        {
            if (string.IsNullOrEmpty(nome) || nome.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            string arquivo = Path.Combine(pastaDoFM, "games", nome + ".fm");
            return File.Exists(arquivo) ? arquivo : null;
        }

        /// O nome leva a data em que o save foi gravado: cada versao do save tem uma copia so.
        public static string Destino(string arquivo, string pasta)
        {
            return Path.Combine(pasta, Path.GetFileNameWithoutExtension(arquivo) + Marca +
                File.GetLastWriteTime(arquivo).ToString(Formato, CultureInfo.InvariantCulture) + ")" + Path.GetExtension(arquivo));
        }

        public static bool JaExiste(string arquivo, string pasta)
        {
            var copia = new FileInfo(Destino(arquivo, pasta));
            return copia.Exists && copia.Length == new FileInfo(arquivo).Length;
        }

        /// Copia o save e apaga as copias velhas dele. Devolve null se deu certo, ou o motivo de nao ter copiado.
        public static string Fazer(string arquivo, string pasta)
        {
            string parcial = null;
            try
            {
                if (JaExiste(arquivo, pasta)) return null;
                Directory.CreateDirectory(pasta);
                var antes = new FileInfo(arquivo);
                long tamanho = antes.Length;
                DateTime data = antes.LastWriteTimeUtc;
                if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pasta))).AvailableFreeSpace < tamanho + Folga) return "falta espaço no disco";
                string destino = Destino(arquivo, pasta);
                parcial = destino + ".parcial";
                // Sem dividir a escrita: se o jogo estiver gravando o save agora, falha em vez de copiar pela metade.
                using (var de = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                using (var para = new FileStream(parcial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    de.CopyTo(para, 1 << 20);
                var depois = new FileInfo(arquivo);
                if (new FileInfo(parcial).Length != tamanho || depois.Length != tamanho || depois.LastWriteTimeUtc != data) return "o save mudou durante a cópia";
                File.SetLastWriteTimeUtc(parcial, data);
                if (File.Exists(destino)) File.Delete(destino);
                File.Move(parcial, destino);
                foreach (string velha in Velhas(Path.GetFileNameWithoutExtension(arquivo), Directory.GetFiles(pasta))) File.Delete(velha);
                return null;
            }
            catch (Exception e) { return e.Message.TrimEnd('.'); }
            finally
            {
                try { if (parcial != null && File.Exists(parcial)) File.Delete(parcial); } catch (IOException) { }
            }
        }

        /// Das copias deste save, as que podem sair. So entram nomes que esta classe escreve.
        public static List<string> Velhas(string save, IEnumerable<string> arquivos)
        {
            var datas = new List<KeyValuePair<DateTime, string>>();
            var nome = new Regex("^" + Regex.Escape(save + Marca) + "(\\d{4}-\\d\\d-\\d\\d \\d\\dh\\d\\dm\\d\\d)\\)\\.fm$");
            foreach (string a in arquivos)
            {
                Match m = nome.Match(Path.GetFileName(a));
                DateTime d;
                if (m.Success && DateTime.TryParseExact(m.Groups[1].Value, Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    datas.Add(new KeyValuePair<DateTime, string>(d, a));
            }
            datas.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return b.Key.CompareTo(a.Key); });
            var saem = new List<string>();
            bool temAnterior = false;
            for (int i = 0; i < datas.Count; i++)
            {
                bool outroDia = datas[i].Key.Date < datas[0].Key.Date;
                if (i >= Recentes && (!outroDia || temAnterior)) saem.Add(datas[i].Value);
                temAnterior |= outroDia;
            }
            return saem;
        }
    }
}
