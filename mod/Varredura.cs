// Procura os UIDs na memoria do jogo e grava os bytes em volta. SOMENTE LEITURA: o processo e
// aberto sem permissao de escrita. Serve ao mod (outra thread) e ao _tools\Coletar.cs (de fora).
//
// Um UID aparece centenas de vezes em listas da interface. Por isso os trechos com um ponteiro
// para game_plugin.dll logo antes (objetos C++ do banco) tem cota propria, e os demais sao
// limitados por area de memoria.
//
// Formato de memoria.bin (little-endian):
//   "EIGMEM02", int32 Antes, int32 Tamanho, int32 TamanhoAlvo, uint64 base e uint64 tamanho do modulo
//   por trecho: uint32 uid, uint64 endereco do uid, byte[Tamanho] (comeca em endereco - Antes),
//               int32 n, e n vezes: int32 posicao do ponteiro (relativa ao uid), byte[TamanhoAlvo]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace EditorInGame
{
    internal unsafe class Varredura
    {
        private const int Antes = 512;
        private const int Tamanho = 2560;
        private const int TamanhoAlvo = 768;
        private const int PonteirosDe = -64;
        private const int PonteirosAte = 512;
        private const int AlcanceDoTipo = 256;
        private const int MaxObjetos = 80;
        private const int MaxOutros = 60;
        private const int MaxPorArea = 2;
        private const int Bloco = 4 * 1024 * 1024;

        public readonly string Pasta;
        public volatile bool Terminou;
        public volatile string Erro;
        public volatile int MegasLidos;
        public volatile int Achados;

        private readonly Dictionary<uint, int> objetos = new Dictionary<uint, int>();
        private readonly Dictionary<uint, int> outros = new Dictionary<uint, int>();
        private readonly Dictionary<ulong, int> porArea = new Dictionary<ulong, int>();
        private readonly int processo;
        private IntPtr acesso;
        private ulong moduloBase, moduloTamanho;
        private readonly bool[] filtro = new bool[65536];

        public Varredura(string pasta, List<uint> uids, int idDoProcesso)
        {
            Pasta = pasta;
            processo = idDoProcesso;
            foreach (uint u in uids)
            {
                objetos[u] = 0;
                outros[u] = 0;
                filtro[u & 0xFFFF] = true;
            }
        }

        public void Iniciar()
        {
            var t = new Thread(Rodar);
            t.IsBackground = true;
            t.Priority = System.Threading.ThreadPriority.BelowNormal;
            t.Name = "EditorInGame varredura";
            t.Start();
        }

        public void Rodar()
        {
            try
            {
                foreach (ProcessModule m in Process.GetProcessById(processo).Modules)
                {
                    if (!string.Equals(m.ModuleName, "game_plugin.dll", StringComparison.OrdinalIgnoreCase)) continue;
                    moduloBase = (ulong)m.BaseAddress.ToInt64();
                    moduloTamanho = (ulong)(uint)m.ModuleMemorySize;
                }
                if (moduloBase == 0) throw new InvalidOperationException("game_plugin.dll nao esta carregado");
                acesso = OpenProcess(0x0410, false, processo); // consultar + ler, sem escrever
                if (acesso == IntPtr.Zero) throw new InvalidOperationException("sem acesso ao processo do jogo");
                using (var saida = new BinaryWriter(new BufferedStream(File.Create(Path.Combine(Pasta, "memoria.bin")), 1 << 20)))
                {
                    saida.Write(System.Text.Encoding.ASCII.GetBytes("EIGMEM02"));
                    saida.Write(Antes);
                    saida.Write(Tamanho);
                    saida.Write(TamanhoAlvo);
                    saida.Write(moduloBase);
                    saida.Write(moduloTamanho);
                    Varrer(saida);
                }
            }
            catch (Exception e) { Erro = e.Message; }
            if (acesso != IntPtr.Zero) CloseHandle(acesso);
            Terminou = true;
        }

        private void Varrer(BinaryWriter saida)
        {
            var bloco = new byte[Bloco];
            long lidos = 0;
            ulong endereco = 0x10000;
            Regiao r;
            while (endereco < 0x7FFFFFFF0000UL &&
                   VirtualQueryEx(acesso, new IntPtr((long)endereco), out r, new IntPtr(sizeof(Regiao))) != IntPtr.Zero)
            {
                ulong fim = r.Base + r.Tamanho;
                if (r.Estado == 0x1000 && r.Tipo != 0x1000000 && r.Protecao == 0x04)
                {
                    for (ulong p = r.Base; p < fim; p += Bloco)
                    {
                        int pedir = (int)Math.Min((ulong)Bloco, fim - p);
                        int n = Ler(p, bloco, pedir);
                        Procurar(p, bloco, n, saida);
                        lidos += n;
                        MegasLidos = (int)(lidos >> 20);
                    }
                }
                if (fim <= endereco) break;
                endereco = fim;
            }
        }

        private void Procurar(ulong origem, byte[] bloco, int n, BinaryWriter saida)
        {
            fixed (byte* b = bloco)
            {
                for (int i = 0; i + 4 <= n; i += 4)
                {
                    uint v = *(uint*)(b + i);
                    if (!filtro[v & 0xFFFF]) continue;
                    if (!objetos.ContainsKey(v)) continue;
                    Gravar(v, origem + (ulong)i, saida);
                }
            }
        }

        private bool Cabe(uint uid, ulong onde, byte[] trecho)
        {
            for (int d = 4; d <= AlcanceDoTipo; d += 4)
            {
                ulong v = BitConverter.ToUInt64(trecho, Antes - d);
                if (v < moduloBase || v >= moduloBase + moduloTamanho) continue;
                if (objetos[uid] >= MaxObjetos) return false;
                objetos[uid]++;
                return true;
            }
            ulong area = ((onde >> 20) << 32) | uid;
            int n;
            porArea.TryGetValue(area, out n);
            if (n >= MaxPorArea || outros[uid] >= MaxOutros) return false;
            porArea[area] = n + 1;
            outros[uid]++;
            return true;
        }

        private void Gravar(uint uid, ulong onde, BinaryWriter saida)
        {
            var trecho = new byte[Tamanho];
            if (Ler(onde - Antes, trecho, Tamanho) < Tamanho || !Cabe(uid, onde, trecho)) return;
            var posicoes = new List<int>();
            var alvos = new List<byte[]>();
            // Ponteiros sao alinhados em 8 pelo endereco, nao pela distancia ate o uid.
            int primeiro = PonteirosDe + (int)((8 - ((onde + 64) & 7)) & 7);
            for (int d = primeiro; d < PonteirosAte; d += 8)
            {
                ulong alvo = BitConverter.ToUInt64(trecho, Antes + d);
                if (alvo < 0x10000 || alvo > 0x7FFFFFFEFFFFUL || (alvo & 3) != 0) continue;
                var dados = new byte[TamanhoAlvo];
                if (Ler(alvo, dados, TamanhoAlvo) < TamanhoAlvo) continue;
                posicoes.Add(d);
                alvos.Add(dados);
            }
            saida.Write(uid);
            saida.Write(onde);
            saida.Write(trecho);
            saida.Write(posicoes.Count);
            for (int i = 0; i < posicoes.Count; i++)
            {
                saida.Write(posicoes[i]);
                saida.Write(alvos[i]);
            }
            Achados++;
        }

        private int Ler(ulong de, byte[] para, int quanto)
        {
            IntPtr lidos;
            fixed (byte* p = para)
            {
                bool ok = ReadProcessMemory(acesso, new IntPtr((long)de), p, new IntPtr(quanto), out lidos);
                return ok ? (int)lidos.ToInt64() : 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Regiao
        {
            public ulong Base;
            public ulong BaseAlocacao;
            public uint ProtecaoInicial;
            public uint Folga1;
            public ulong Tamanho;
            public uint Estado;
            public uint Protecao;
            public uint Tipo;
            public uint Folga2;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr VirtualQueryEx(IntPtr processo, IntPtr endereco, out Regiao r, IntPtr tamanho);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(int direitos, bool herdar, int processo);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr alca);

        [DllImport("kernel32.dll")]
        private static extern bool ReadProcessMemory(IntPtr processo, IntPtr de, byte* para, IntPtr quanto, out IntPtr lidos);
    }
}
