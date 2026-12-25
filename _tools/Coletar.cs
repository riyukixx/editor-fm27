// Colhe memoria.bin com o FM aberto, de fora do jogo e so com permissao de leitura.
// Uso: Coletar.exe PASTA_COM_pessoas.json
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    internal static class Coletar
    {
        private static int Main(string[] args)
        {
            if (args.Length != 1) { Console.WriteLine("Uso: Coletar.exe PASTA"); return 2; }
            Process[] jogo = Process.GetProcessesByName("fm");
            if (jogo.Length != 1) { Console.WriteLine("Abra o FM e carregue o save."); return 1; }
            var uids = new List<uint>();
            foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(args[0], "pessoas.json")), "\"uid\": (\\d+)"))
                uids.Add(uint.Parse(m.Groups[1].Value));
            var v = new Varredura(args[0], uids, jogo[0].Id);
            v.Rodar();
            if (v.Erro != null) { Console.WriteLine("Falhou: " + v.Erro); return 1; }
            Console.WriteLine(uids.Count + " jogadores, " + v.Achados + " trechos, " + v.MegasLidos + " MB lidos");
            return 0;
        }
    }
}