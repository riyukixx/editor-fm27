// Copia o objeto de cada jogador para um arquivo, para _tools\mapear_extras.py analisar. So le a memoria do FM.
// Uso: Despejar.exe mapa.json SAIDA.bin [NOMES.txt PRIMEIRO SOBRENOME CONHECIDO]   (FM aberto, save carregado)
// Com os lugares dos nomes, escreve tambem um "uid<tab>nome" por linha, lido como o mod le.
// Registro: uid (4 bytes), indice (4), 800 bytes: de uid-400 ate uid+400.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace EditorInGame
{
    internal static class Despejar
    {
        private static int Main(string[] args)
        {
            Process[] fm = Process.GetProcessesByName("fm");
            if ((args.Length != 2 && args.Length != 6) || fm.Length != 1) { Console.WriteLine("Uso: Despejar.exe mapa.json SAIDA.bin, com o FM aberto"); return 2; }
            ulong modulo = 0;
            foreach (ProcessModule m in fm[0].Modules)
                if (m.ModuleName == "game_plugin.dll") modulo = (ulong)m.BaseAddress.ToInt64();
            if (modulo == 0) { Console.WriteLine("game_plugin.dll nao esta carregado"); return 1; }
            var memoria = new Memoria(Mapa.Carregar(args[0]), null, modulo, fm[0].Id, true);
            memoria.Procurar();
            if (memoria.Erro != null) { Console.WriteLine(memoria.Erro); return 1; }
            var processo = new Processo(fm[0].Id, true);
            var b = new byte[800];
            int n = 0;
            using (var w = new BinaryWriter(File.Create(args[1])))
                foreach (KeyValuePair<uint, ulong> j in memoria.Todos())
                {
                    if (processo.Ler(j.Value - 400, b, b.Length) < b.Length) continue;
                    w.Write(j.Key);
                    w.Write(BitConverter.ToInt32(b, 396)); // o indice do jogo fica logo antes do uid
                    w.Write(b);
                    n++;
                }
            Console.WriteLine("jogadores " + n);
            if (args.Length == 6)
            {
                memoria.Mapa.Nomes["Primeiro"] = int.Parse(args[3]);
                memoria.Mapa.Nomes["Sobrenome"] = int.Parse(args[4]);
                memoria.Mapa.Nomes["Conhecido"] = int.Parse(args[5]);
                using (var w = new StreamWriter(args[2]))
                    foreach (Nomeado x in memoria.LerNomes()) w.WriteLine(x.Uid + "\t" + x.Nome);
            }
            return 0;
        }
    }
}
