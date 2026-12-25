// Volta o save para uma das copias que o mod fez antes de gravar. So com o FM fechado, e o save de agora vira copia tambem.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal class Copias
    {
        private const string Voltou = " (antes de voltar ";
        /// Quantos saves trocados por uma copia ficam guardados, por save.
        public const int Trocados = 2;
        // So entram os nomes que o mod e este arquivo escrevem.
        private static readonly Regex Nome = new Regex(@"^(.+) \((antes do editor|antes de voltar) \d{4}-\d\d-\d\d \d\dh\d\dm\d\d\)\.fm$");
        private readonly string jogos, pasta;
        private readonly Func<bool> fmAberto;
        private readonly object trava = new object();

        /// pastaDoFM: a de Documentos, com "games" dentro.
        public Copias(string pastaDoFM, Func<bool> fmAberto)
        {
            jogos = Path.Combine(pastaDoFM, "games");
            pasta = Path.Combine(pastaDoFM, "backups do editor");
            this.fmAberto = fmAberto;
        }

        private static bool Iguais(FileInfo a, FileInfo b) { return a.Exists && b.Exists && a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc; }

        /// Da mais nova para a mais antiga, pela hora em que aquela versao do save foi gravada no FM.
        public object Listar()
        {
            var achadas = new List<KeyValuePair<FileInfo, Match>>();
            if (Directory.Exists(pasta))
                foreach (string a in Directory.GetFiles(pasta, "*.fm"))
                {
                    Match m = Nome.Match(Path.GetFileName(a));
                    if (m.Success) achadas.Add(new KeyValuePair<FileInfo, Match>(new FileInfo(a), m));
                }
            achadas.Sort(delegate(KeyValuePair<FileInfo, Match> a, KeyValuePair<FileInfo, Match> b) { return b.Key.LastWriteTimeUtc.CompareTo(a.Key.LastWriteTimeUtc); });
            var linhas = new List<object>();
            foreach (KeyValuePair<FileInfo, Match> c in achadas)
            {
                string save = c.Value.Groups[1].Value;
                var agora = new FileInfo(Path.Combine(jogos, save + ".fm"));
                linhas.Add(Paineis.D("arquivo", c.Key.Name, "save", save, "quando", Hora(c.Key), "agora", agora.Exists ? Hora(agora) : null, "igual", Iguais(c.Key, agora), "trocado", c.Value.Groups[2].Value == "antes de voltar", "mb", (int)Math.Round(c.Key.Length / 1048576.0)));
            }
            return Paineis.D("linhas", linhas, "fmAberto", fmAberto());
        }

        private static string Hora(FileInfo f) { return f.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }

        /// arquivo: o nome de uma das copias da lista.
        public object Voltar(string arquivo)
        {
            lock (trava)
            {
                Match m = Nome.Match(arquivo ?? "");
                var copia = m.Success && arquivo == Path.GetFileName(arquivo) ? new FileInfo(Path.Combine(pasta, arquivo)) : null;
                if (copia == null || !copia.Exists) throw new Recusa("não achei essa cópia. Abra esta tela de novo");
                string save = m.Groups[1].Value, destino = Path.Combine(jogos, save + ".fm"), parcial = destino + ".parcial", guardado = null;
                if (fmAberto()) throw new Recusa("feche o FM primeiro. Com ele aberto, o jogo pode gravar por cima");
                if (Iguais(copia, new FileInfo(destino))) throw new Recusa("o save já está nessa versão");
                try
                {
                    if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(jogos))).AvailableFreeSpace < copia.Length * 2) throw new Recusa("falta espaço no disco");
                    File.Copy(copia.FullName, parcial, true);
                    if (new FileInfo(parcial).Length != copia.Length) throw new Recusa("a cópia saiu incompleta. O seu save não foi mexido");
                    File.SetLastWriteTimeUtc(parcial, copia.LastWriteTimeUtc);
                    if (fmAberto()) throw new Recusa("o FM foi aberto agora. Feche e tente de novo; o seu save não foi mexido");
                    if (File.Exists(destino))
                    {
                        guardado = Path.Combine(pasta, save + Voltou + DateTime.Now.ToString(Copia.Formato, CultureInfo.InvariantCulture) + ").fm");
                        File.Move(destino, guardado);
                    }
                    try { File.Move(parcial, destino); }
                    catch (Exception)
                    {
                        if (guardado != null) File.Move(guardado, destino);
                        throw;
                    }
                }
                catch (IOException e) { throw new Recusa("não deu para voltar o save: " + e.Message); }
                catch (UnauthorizedAccessException e) { throw new Recusa("não deu para voltar o save: " + e.Message); }
                finally { try { if (File.Exists(parcial)) File.Delete(parcial); } catch (IOException) { } }
                Enxugar(save, guardado, arquivo);
                return Paineis.D("save", save, "guardado", guardado == null ? null : Path.GetFileName(guardado));
            }
        }

        /// Dos saves trocados, ficam os ultimos. Nunca sai o que acabou de ser guardado nem o que acabou de ser usado.
        private void Enxugar(string save, string guardado, string usado)
        {
            try
            {
                var dele = new List<string>();
                foreach (string a in Directory.GetFiles(pasta, "*.fm"))
                {
                    Match m = Nome.Match(Path.GetFileName(a));
                    if (m.Success && m.Groups[1].Value == save && m.Groups[2].Value == "antes de voltar") dele.Add(a);
                }
                dele.Sort(delegate(string a, string b) { return string.CompareOrdinal(b, a); }); // a data esta no nome
                for (int i = Trocados; i < dele.Count; i++) if (dele[i] != guardado && Path.GetFileName(dele[i]) != usado) File.Delete(dele[i]);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}