// Testa mod\Copia.cs fora do FM, numa pasta temporaria.
using System;
using System.Collections.Generic;
using System.IO;
using EditorInGame;

internal static class TesteCopia
{
    private static int falhas;

    private static void Ver(string o, bool certo)
    {
        Console.WriteLine((certo ? "ok " : "FALHOU ") + o);
        if (!certo) falhas++;
    }

    private static int Main()
    {
        string raiz = Path.Combine(Path.GetTempPath(), "editoringame-teste-" + Guid.NewGuid().ToString("N"));
        string jogos = Path.Combine(raiz, "games"), pasta = Path.Combine(raiz, "backups do editor");
        Directory.CreateDirectory(jogos);
        try
        {
            string save = Path.Combine(jogos, "meu save (v02).fm");
            var bytes = new byte[3000000];
            new Random(1).NextBytes(bytes);
            File.WriteAllBytes(save, bytes);
            File.SetLastWriteTime(save, new DateTime(2026, 12, 24, 5, 6, 7));

            Ver("acha o save pelo nome", Copia.ArquivoDoSave(raiz, "meu save (v02)") == save);
            Ver("nome dito pelo jogo", Copia.NomeDoSave("\"meu save (v02)\" (gravado 15 vezes)") == "meu save (v02)" && Copia.NomeDoSave("\u00ABa\u00BB (x)") == "a" &&
                Copia.NomeDoSave("meu save") == "meu save" && Copia.NomeDoSave(null) == "" && Copia.NomeDoSave("\"o \"tal\" save\" (gravado 1 vez)") == "o \"tal\" save");
            Ver("save que nao existe", Copia.ArquivoDoSave(raiz, "outro") == null && Copia.ArquivoDoSave(raiz, "") == null && Copia.ArquivoDoSave(raiz, null) == null);
            Ver("nome com barra nao sai da pasta", Copia.ArquivoDoSave(raiz, "..\\meu save (v02)") == null);
            Ver("ainda sem copia", !Copia.JaExiste(save, pasta));
            Ver("copia", Copia.Fazer(save, pasta) == null);
            string copia = Path.Combine(pasta, "meu save (v02) (antes do editor 2026-12-24 05h06m07).fm");
            Ver("nome da copia", File.Exists(copia) && Directory.GetFiles(pasta).Length == 1);
            Ver("copia identica", Convert.ToBase64String(File.ReadAllBytes(copia)) == Convert.ToBase64String(bytes));
            Ver("data da copia", File.GetLastWriteTime(copia) == File.GetLastWriteTime(save));
            Ver("agora existe", Copia.JaExiste(save, pasta));
            Ver("nao repete", Copia.Fazer(save, pasta) == null && Directory.GetFiles(pasta).Length == 1);

            File.SetLastWriteTime(save, new DateTime(2026, 12, 24, 6, 0, 0));
            using (new FileStream(save, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                Ver("jogo gravando: nao copia", Copia.Fazer(save, pasta) != null);
            Ver("nao deixa resto", Directory.GetFiles(pasta).Length == 1);

            string alheio = Path.Combine(pasta, "meu save (v02).fm"), outro = Path.Combine(pasta, "meu save (antes do editor 2020-01-01 00h00m00).fm");
            File.WriteAllText(alheio, "x");
            File.WriteAllText(outro, "x");
            for (int h = 6; h <= 10; h++)
            {
                File.SetLastWriteTime(save, new DateTime(2026, 12, 25, h, 0, 0));
                Ver("copia das " + h + "h", Copia.Fazer(save, pasta) == null);
            }
            Ver("ficam 3 recentes e a de ontem", Directory.GetFiles(pasta, "meu save (v02) (antes*").Length == 4 && File.Exists(copia) &&
                !File.Exists(Path.Combine(pasta, "meu save (v02) (antes do editor 2026-12-25 07h00m00).fm")));
            Ver("nao mexe em arquivo de fora", File.Exists(alheio) && File.Exists(outro));
            Ver("o save continua igual", Convert.ToBase64String(File.ReadAllBytes(save)) == Convert.ToBase64String(bytes));
            Ver("sem copias nao ha velhas", Copia.Velhas("x", new List<string>()).Count == 0);
        }
        finally { Directory.Delete(raiz, true); }
        Console.WriteLine(falhas == 0 ? "Copia certa" : falhas + " falhas na copia");
        return falhas == 0 ? 0 : 1;
    }
}
