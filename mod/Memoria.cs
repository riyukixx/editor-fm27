// Acha jogadores e clubes na memoria do jogo e grava com conferencia antes e depois.
// Nao usa nada do Unity: _tools\TesteMemoria.cs testa este arquivo fora do FM.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace EditorInGame
{
    /// O mapa.json aprovado na etapa 01_mapear.
    internal class Mapa
    {
        public string Build, Escala;
        public int DistanciaDoTipo;
        public ulong TipoNoModulo;
        /// Os veteranos, do mapa-veteranos.json: quem o jogo trata tambem como comissao tem outro tipo, e nele tudo que fica antes do
        /// ponteiro de tipo recua. Zero se nao houver esse mapa.
        public ulong TipoVeterano;
        public int Recuo;
        public readonly Dictionary<string, int> Atributos = new Dictionary<string, int>();
        /// CA e PA (16 bits). Vazio se o analisador nao os encontrou.
        public readonly Dictionary<string, int> Habilidade = new Dictionary<string, int>();
        /// Pes, ocultos e goleiro (1-100), personalidade e posicoes em campo (1-20), do mapa-extra.json. Pode ficar vazio.
        public readonly Dictionary<string, int> Extras = new Dictionary<string, int>();
        /// Altura (cm, 8 bits), Condicao e Ritmo (centesimos de %, 16 bits), Cansaco (16 bits, com sinal), NascDia (dia do ano) e NascAno (16 bits), do mapa-extra.json.
        public readonly Dictionary<string, int> Medidas = new Dictionary<string, int>();
        /// Primeiro, Sobrenome e Conhecido: ponteiro para um item da tabela de nomes, que aponta para o texto.
        public readonly Dictionary<string, int> Nomes = new Dictionary<string, int>();
        /// Ponteiro (a partir do uid) para o contrato, e dentro dele Salario (32 bits, libras por semana), InicioDia, InicioAno, FimDia e FimAno (16 bits).
        public readonly Dictionary<string, int> Contrato = new Dictionary<string, int>();
        public ulong TipoContrato;
        /// Ponteiro (a partir do uid) para a lista de lesoes; em cada lesao, Inicio (dia e ano) e Dias (maximo e minimo, 16 bits cada).
        public readonly Dictionary<string, int> Lesao = new Dictionary<string, int>();
        /// As caracteristicas, do mapa-caracteristicas.json: o nome de cada bit, e o lugar de cada um dos 8 bytes (Carac0 a Carac7).
        public readonly Dictionary<int, string> Caracteristicas = new Dictionary<int, string>();
        public readonly Dictionary<string, int> Chaves = new Dictionary<string, int>();
        private readonly HashSet<string> ateVinte = new HashSet<string>();

        public static string CampoDoBit(int bit) { return "Carac" + (bit / 8).ToString(CultureInfo.InvariantCulture); }

        public static bool Ligada(Func<string, int> valor, int bit) { return (valor(CampoDoBit(bit)) >> bit % 8 & 1) == 1; }

        /// Junta o mapa-caracteristicas.json. Devolve false, sem mudar nada, se ele for de outra versao do FM.
        public bool JuntarCaracteristicas(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            if (Texto(t, "build") != Build) return false;
            int lugar = int.Parse(Regex.Match(t, "\"lugar\": (\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            foreach (Match a in Regex.Matches(t, "\"(\\d+)\": \"([^\"]+)\"")) Caracteristicas[int.Parse(a.Groups[1].Value, CultureInfo.InvariantCulture)] = a.Groups[2].Value;
            for (int i = 0; i < 64; i += 8) Chaves[CampoDoBit(i)] = lugar + i / 8;
            return true;
        }

        /// Junta o mapa-veteranos.json. Devolve false, sem mudar nada, se ele for de outra versao do FM.
        public bool JuntarVeteranos(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            if (Texto(t, "build") != Build) return false;
            ulong tipo = ulong.Parse(Texto(t, "tipo_veterano").Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Recuo = int.Parse(Regex.Match(t, "\"recuo\": (\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            TipoVeterano = tipo;
            return true;
        }

        /// O maior valor aceito no campo.
        public int Teto(string campo)
        {
            if (Chaves.ContainsKey(campo)) return 255;
            if (Medidas.ContainsKey(campo)) return campo == "Altura" ? 210 : campo == "Cansaco" ? 700 : campo == "NascDia" ? 366 : campo == "NascAno" ? 2200 : 10000;
            return Habilidade.ContainsKey(campo) ? 200 : ateVinte.Contains(campo) ? 20 : 100;
        }

        /// O menor. As faixas das medidas sao as que o jogo usa nos proprios jogadores.
        public int Piso(string campo)
        {
            if (Chaves.ContainsKey(campo)) return 0;
            if (!Medidas.ContainsKey(campo)) return 1;
            return campo == "Altura" ? 150 : campo == "Cansaco" ? -500 : campo == "Ritmo" ? 3500 : campo == "NascDia" ? 1 : campo == "NascAno" ? 1950 : 100;
        }

        /// Junta o mapa-extra.json. Devolve false, sem mudar nada, se ele for de outra versao do FM.
        public bool JuntarExtras(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            if (Texto(t, "build") != Build) return false;
            foreach (string secao in new[] { "pes", "ocultos", "personalidade", "posicoes", "goleiro", "medidas", "nomes", "moral", "lesao" })
            {
                Match s = Regex.Match(t, "\"" + secao + "\": \\{([^}]*)\\}");
                foreach (Match a in Regex.Matches(s.Groups[1].Value, "\"(\\w+)\": (-?\\d+)"))
                {
                    (secao == "medidas" ? Medidas : secao == "nomes" ? Nomes : secao == "lesao" ? Lesao : Extras)[a.Groups[1].Value] = int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (secao == "personalidade" || secao == "posicoes" || secao == "moral") ateVinte.Add(a.Groups[1].Value);
                }
            }
            Match c = Regex.Match(t, "\"contrato\": \\{([^}]*)\\}");
            if (c.Success)
            {
                foreach (Match a in Regex.Matches(c.Groups[1].Value, "\"(\\w+)\": (\\d+)"))
                    Contrato[a.Groups[1].Value] = int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
                TipoContrato = ulong.Parse(Regex.Match(c.Groups[1].Value, "\"tipo\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            return true;
        }

        public static Mapa Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new Mapa();
            m.Build = Texto(t, "build");
            m.Escala = Texto(t, "escala");
            m.TipoNoModulo = ulong.Parse(Texto(t, "tipo_no_modulo").Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            m.DistanciaDoTipo = int.Parse(Regex.Match(t, "\"distancia_do_tipo\": (\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            if (!Regex.IsMatch(t, "\"ponteiro_a_partir_do_uid\": null") || m.Escala != "1-100 arredondado")
                throw new InvalidDataException("mapa num formato que esta versao nao sabe gravar");
            string bloco = t.Substring(t.IndexOf("\"atributos\"", StringComparison.Ordinal) + 11);
            foreach (Match a in Regex.Matches(bloco, "\"(\\w+)\": (-?\\d+)"))
                m.Atributos[a.Groups[1].Value] = int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
            Match h = Regex.Match(t, "\"CA\": (-?\\d+),\\s*\"PA\": (-?\\d+)");
            if (h.Success)
            {
                m.Habilidade["CA"] = int.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture);
                m.Habilidade["PA"] = int.Parse(h.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            if (m.Atributos.Count == 0) throw new InvalidDataException("mapa sem atributos");
            return m;
        }

        private static string Texto(string t, string campo)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": \"([^\"]*)\"");
            if (!m.Success) throw new InvalidDataException("mapa sem o campo " + campo);
            return m.Groups[1].Value;
        }
    }

    /// O mapa-clube.json, escrito por _tools\mapear_clube.py.
    internal class MapaClube
    {
        public string Build;
        public ulong TipoClube, TipoFinancas;
        /// Uid e Financas (ponteiro) a partir do objeto do clube.
        public int Uid, Financas;
        /// O numero do clube no jogo (32 bits), a partir do objeto do clube.
        public int Indice = 8;
        /// Saldo, Verba e Folha (32 bits, em libras; a folha e por semana) a partir do objeto das financas.
        public readonly Dictionary<string, int> Campos = new Dictionary<string, int>();

        public static MapaClube Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaClube();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            m.TipoClube = Hexa(t, "tipo_clube");
            m.TipoFinancas = Hexa(t, "tipo_financas");
            m.Uid = Inteiro(t, "uid");
            m.Financas = Inteiro(t, "financas");
            m.Campos["Saldo"] = Inteiro(t, "saldo");
            m.Campos["Verba"] = Inteiro(t, "verba");
            m.Campos["Folha"] = Inteiro(t, "folha");
            return m;
        }

        private static string Valor(string t, string campo, string forma)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": " + forma);
            if (!m.Success) throw new InvalidDataException("mapa do clube sem o campo " + campo);
            return m.Groups[1].Value;
        }

        private static int Inteiro(string t, string campo) { return int.Parse(Valor(t, campo, "(\\d+)"), CultureInfo.InvariantCulture); }

        private static ulong Hexa(string t, string campo) { return ulong.Parse(Valor(t, campo, "\"0x([0-9a-f]+)\""), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
    }

    /// O mapa-estadio.json, escrito por _tools\mapear_estadio.py. As posicoes contam do comeco do objeto.
    internal class MapaEstadio
    {
        public string Build;
        public ulong Tipo;
        public int Indice, Nome;
        /// Capacidade, Sentados, Limite e Expansao (32 bits, pessoas); Comprimento e Largura (16 bits, em dezenas de cm); Gramado (16 bits, 0 a 200).
        public readonly Dictionary<string, int> Campos = new Dictionary<string, int>();
        public static readonly string[] Nomes = { "Capacidade", "Sentados", "Limite", "Expansao", "Comprimento", "Largura", "Gramado" };

        public static int Tamanho(string campo) { return campo == "Comprimento" || campo == "Largura" || campo == "Gramado" ? 2 : 4; }

        public static MapaEstadio Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaEstadio();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            m.Tipo = ulong.Parse(Regex.Match(t, "\"tipo_estadio\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            m.Indice = Inteiro(t, "indice");
            m.Nome = Inteiro(t, "nome");
            foreach (string c in Nomes) m.Campos[c] = Inteiro(t, c);
            return m;
        }

        private static int Inteiro(string t, string campo)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": (\\d+)");
            if (!m.Success) throw new InvalidDataException("mapa do estadio sem o campo " + campo);
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }

    /// O mapa-comissao.json, escrito por _tools\mapear_comissao.py. As posicoes contam do uid.
    internal class MapaComissao
    {
        public string Build;
        public ulong Tipo;
        public int Distancia;
        /// Atributos de 1 a 100 ou de 1 a 20 (1 byte), e CA e PA (16 bits).
        public readonly Dictionary<string, int> Campos = new Dictionary<string, int>();
        private readonly HashSet<string> ateVinte = new HashSet<string>();

        public static bool EhHabilidade(string campo) { return campo == "CA" || campo == "PA"; }

        public int Teto(string campo) { return EhHabilidade(campo) ? 200 : ateVinte.Contains(campo) ? 20 : 100; }

        /// Da memoria para a tela (1 a 20) e de volta.
        public int Exibido(string campo, int bruto) { return Teto(campo) == 100 ? Memoria.Exibido(bruto) : bruto; }

        public int Bruto(string campo, int exibido) { return Teto(campo) == 100 ? Memoria.Bruto(exibido) : exibido; }

        /// O CA que os atributos novos pedem: 2 para cada ponto (de 1 a 20) a mais. A conta do jogo muda com o cargo; esta tem folga.
        /// Medido no jogo: sem subir o CA ele baixa os atributos; subindo de 1,7 a 3 por ponto, em 253 pessoas, nenhuma teve queda geral.
        public int PedidoDeCA(Dictionary<string, int> antes, Dictionary<string, int> depois)
        {
            int pontos = 0;
            foreach (KeyValuePair<string, int> a in antes)
                if (!EhHabilidade(a.Key)) pontos += Math.Max(0, Exibido(a.Key, depois[a.Key]) - Exibido(a.Key, a.Value));
            return antes["CA"] + 2 * pontos;
        }

        public static MapaComissao Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaComissao();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            m.Tipo = ulong.Parse(Regex.Match(t, "\"tipo_comissao\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            m.Distancia = int.Parse(Regex.Match(t, "\"distancia\": (\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            foreach (string secao in new[] { "habilidade", "cem", "vinte" })
                foreach (Match a in Regex.Matches(Regex.Match(t, "\"" + secao + "\": \\{([^}]*)\\}").Groups[1].Value, "\"(\\w+)\": (-?\\d+)"))
                {
                    m.Campos[a.Groups[1].Value] = int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (secao == "vinte") m.ateVinte.Add(a.Groups[1].Value);
                }
            if (!m.Campos.ContainsKey("CA") || !m.Campos.ContainsKey("PA")) throw new InvalidDataException("mapa da comissao incompleto");
            return m;
        }
    }

    /// O mapa-instalacoes.json, conferido por _tools\mapear_instalacoes.py: reputacao e instalacoes do clube.
    internal class MapaInstalacoes
    {
        public string Build;
        public ulong TipoTime;
        /// A partir do clube: a lista de times, o bloco das instalacoes e o alvo da reputacao (16 bits, 0 se nao ha).
        public int Times, Bloco, Alvo;
        /// A partir do time principal: o ponteiro de volta para o clube e a reputacao (16 bits).
        public int ClubeDoTime, Reputacao;
        /// 1 byte, de 1 a 20. As copias, no objeto das financas, repetem dois valores do bloco.
        public Dictionary<string, int> NoBloco, NasFinancas, Copias;

        /// O jogo mostra uma palavra a cada 2 pontos, numeradas de 11 a 20.
        public static int Palavra(int valor) { return 10 + valor / 2; }

        public static int Teto(string campo) { return campo == "Reputacao" || campo == "Alvo" ? 10000 : 20; }

        public static MapaInstalacoes Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaInstalacoes();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            m.TipoTime = ulong.Parse(Regex.Match(t, "\"tipo_time\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            m.Times = Inteiro(t, "times");
            m.Bloco = Inteiro(t, "bloco");
            m.Alvo = Inteiro(t, "alvo");
            m.ClubeDoTime = Inteiro(t, "clube_do_time");
            m.Reputacao = Inteiro(t, "reputacao");
            m.NoBloco = Secao(t, "no_bloco");
            m.NasFinancas = Secao(t, "nas_financas");
            m.Copias = Secao(t, "copias");
            foreach (string c in new[] { "Treino", "Base", "Jovens", "Recrutamento" }) if (!m.NoBloco.ContainsKey(c)) throw new InvalidDataException("mapa das instalacoes sem " + c);
            if (!m.NasFinancas.ContainsKey("Comercial")) throw new InvalidDataException("mapa das instalacoes sem Comercial");
            return m;
        }

        private static int Inteiro(string t, string campo) { return int.Parse(Regex.Match(t, "\"" + campo + "\": (\\d+)").Groups[1].Value, CultureInfo.InvariantCulture); }

        private static Dictionary<string, int> Secao(string t, string nome)
        {
            var d = new Dictionary<string, int>();
            foreach (Match a in Regex.Matches(Regex.Match(t, "\"" + nome + "\": \\{([^}]*)\\}").Groups[1].Value, "\"(\\w+)\": (\\d+)"))
                d[a.Groups[1].Value] = int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
            return d;
        }
    }

    internal class Mudanca
    {
        public string Atributo;
        public int Antes, Depois;
        /// Tudo que este campo ja valeu antes de cada edicao nossa. So Guardado preenche.
        public HashSet<int> Velhos = null;
    }

    /// Le e escreve na memoria de um processo do Windows.
    internal unsafe class Processo
    {
        private const int Bloco = 4 * 1024 * 1024;

        private readonly IntPtr acesso;

        public Processo(int id, bool soLeitura)
        {
            acesso = OpenProcess(soLeitura ? 0x0410 : 0x0438, false, id); // consultar + ler (+ escrever)
            if (acesso == IntPtr.Zero) throw new InvalidOperationException("sem acesso a memoria do jogo");
        }

        public void Fechar() { CloseHandle(acesso); }

        public int Ler(ulong de, byte[] para, int quanto)
        {
            IntPtr n;
            fixed (byte* p = para)
                return ReadProcessMemory(acesso, new IntPtr((long)de), p, new IntPtr(quanto), out n) ? (int)n.ToInt64() : 0;
        }

        /// Escreve os primeiros bytes do numero (little-endian).
        public bool Escrever(ulong onde, int valor, int tamanho)
        {
            IntPtr n;
            return WriteProcessMemory(acesso, new IntPtr((long)onde), (byte*)&valor, new IntPtr(tamanho), out n) && n.ToInt64() == tamanho;
        }

        /// Um ponteiro inteiro, de uma vez.
        public bool EscreverLongo(ulong onde, ulong valor)
        {
            IntPtr n;
            return WriteProcessMemory(acesso, new IntPtr((long)onde), (byte*)&valor, new IntPtr(8), out n) && n.ToInt64() == 8;
        }

        /// Chamada para cada pedaco: endereco de b[0], os dados, e quantos bytes valem.
        public delegate void Visita(ulong endereco, byte[] b, int lido);

        // Dentro do jogo, a varredura passa tambem pela memoria do mod. O pedaco lido tem copias dos objetos do jogo: por isso ele e um
        // so, preso no lugar, pulado pela varredura e limpo no fim. Sem isso, ate 2% dos jogadores pareciam repetidos e sumiam.
        private static readonly byte[] bloco = new byte[Bloco];
        private static readonly ulong bloqueado = (ulong)GCHandle.Alloc(bloco, GCHandleType.Pinned).AddrOfPinnedObject().ToInt64();

        /// Percorre toda a memoria comum de leitura e escrita. Uma varredura de cada vez.
        public void Varrer(Visita visita)
        {
            lock (bloco)
            {
                try { VarrerTudo(visita); }
                finally { Array.Clear(bloco, 0, bloco.Length); }
            }
        }

        private void VarrerTudo(Visita visita)
        {
            ulong endereco = 0x10000;
            Regiao r;
            while (endereco < 0x7FFFFFFF0000UL &&
                   VirtualQueryEx(acesso, new IntPtr((long)endereco), out r, new IntPtr(sizeof(Regiao))) != IntPtr.Zero)
            {
                ulong fim = r.Base + r.Tamanho;
                if (r.Estado == 0x1000 && r.Tipo != 0x1000000 && r.Protecao == 0x04)
                    for (ulong p = r.Base; p < fim; )
                    {
                        if (p >= bloqueado && p < bloqueado + Bloco) { p = bloqueado + Bloco; continue; }
                        ulong pedir = Math.Min((ulong)Bloco, fim - p);
                        if (p < bloqueado) pedir = Math.Min(pedir, bloqueado - p);
                        int n = Ler(p, bloco, (int)pedir);
                        if (n > 0) visita(p, bloco, n);
                        p += pedir;
                    }
                if (fim <= endereco) break;
                endereco = fim;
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
        private static extern bool ReadProcessMemory(IntPtr processo, IntPtr de, byte* para, IntPtr quanto, out IntPtr n);

        [DllImport("kernel32.dll")]
        private static extern bool WriteProcessMemory(IntPtr processo, IntPtr onde, byte* de, IntPtr quanto, out IntPtr n);
    }

    internal unsafe partial class Memoria
    {
        public readonly Mapa Mapa;
        public readonly MapaClube Clube;
        public readonly MapaEstadio Estadio;
        public readonly MapaComissao Comissao;
        public readonly MapaInstalacoes Instalacoes;
        public volatile bool Terminou;
        public volatile string Erro;

        private readonly ulong tipo, tipoVeterano, tipoClube, tipoFinancas, tipoEstadio, tipoContrato, tipoComissao, tipoTime;
        private readonly Processo processo;
        private readonly int menor, maior;
        private readonly Dictionary<uint, ulong> enderecos = new Dictionary<uint, ulong>();
        private readonly HashSet<uint> repetidos = new HashSet<uint>();
        private readonly Dictionary<uint, ulong> clubes = new Dictionary<uint, ulong>();
        private readonly HashSet<uint> clubesRepetidos = new HashSet<uint>();
        private readonly Dictionary<int, ulong> estadios = new Dictionary<int, ulong>();
        private readonly HashSet<int> estadiosRepetidos = new HashSet<int>();
        private readonly Dictionary<uint, ulong> comissao = new Dictionary<uint, ulong>();
        private readonly HashSet<uint> comissaoRepetida = new HashSet<uint>();

        /// clube, estadio, comissao e instalacoes podem ser null: sem o mapa, o editor nao mexe neles.
        public Memoria(Mapa mapa, MapaClube clube, ulong moduloBase, int id, bool soLeitura = false, MapaEstadio estadio = null, MapaComissao comissao = null, MapaInstalacoes instalacoes = null)
        {
            Mapa = mapa;
            Clube = clube;
            Estadio = estadio;
            if (estadio != null) tipoEstadio = moduloBase + estadio.Tipo;
            Instalacoes = instalacoes;
            tipoTime = instalacoes == null ? 0 : moduloBase + instalacoes.TipoTime;
            Comissao = comissao;
            if (comissao != null) tipoComissao = moduloBase + comissao.Tipo;
            tipo = moduloBase + mapa.TipoNoModulo;
            if (mapa.TipoVeterano != 0) tipoVeterano = moduloBase + mapa.TipoVeterano;
            if (mapa.TipoContrato != 0) tipoContrato = moduloBase + mapa.TipoContrato;
            if (clube != null)
            {
                tipoClube = moduloBase + clube.TipoClube;
                tipoFinancas = moduloBase + clube.TipoFinancas;
            }
            menor = int.MaxValue;
            maior = int.MinValue;
            foreach (int p in mapa.Atributos.Values)
            {
                menor = Math.Min(menor, p);
                maior = Math.Max(maior, p);
            }
            foreach (int p in mapa.Habilidade.Values)
            {
                menor = Math.Min(menor, p);
                maior = Math.Max(maior, p + 1);
            }
            foreach (int p in mapa.Extras.Values)
            {
                menor = Math.Min(menor, p);
                maior = Math.Max(maior, p);
            }
            foreach (int p in mapa.Chaves.Values)
            {
                menor = Math.Min(menor, p);
                maior = Math.Max(maior, p);
            }
            foreach (int p in mapa.Medidas.Values)
            {
                menor = Math.Min(menor, p);
                maior = Math.Max(maior, p + 1);
            }
            processo = new Processo(id, soLeitura);
        }

        public static ulong BaseDoJogo()
        {
            foreach (ProcessModule m in Process.GetCurrentProcess().Modules)
                if (string.Equals(m.ModuleName, "game_plugin.dll", StringComparison.OrdinalIgnoreCase))
                    return (ulong)m.BaseAddress.ToInt64();
            throw new InvalidOperationException("game_plugin.dll nao esta carregado");
        }

        public void Iniciar()
        {
            var t = new Thread(Procurar);
            t.IsBackground = true;
            t.Name = "EditorInGame procura";
            t.Start();
        }

        /// Acha todos os objetos de jogador e de clube. Os resultados so valem depois de Terminou.
        public void Procurar()
        {
            try
            {
                processo.Varrer(delegate(ulong onde, byte[] bloco, int lido)
                {
                    fixed (byte* b = bloco)
                        for (int i = 0; i + 8 <= lido; i += 8)
                        {
                            ulong v = *(ulong*)(b + i);
                            if (v == tipo || (v == tipoVeterano && tipoVeterano != 0)) Anotar(onde + (ulong)i + (ulong)Mapa.DistanciaDoTipo);
                            else if (v == tipoClube && tipoClube != 0) AnotarClube(onde + (ulong)i);
                            else if (v == TipoDaFornada && TipoDaFornada != 0) AnotarGaroto(b + i, lido - i, onde + (ulong)i);
                            else if (v == tipoEstadio && tipoEstadio != 0) AnotarEstadio(onde + (ulong)i);
                            else if (v == tipoDoTime && tipoDoTime != 0) AnotarTime(b + i, lido - i, onde + (ulong)i);
                            else if (v == tipoDoContrato && tipoDoContrato != 0) AnotarContrato(onde + (ulong)i);
                            else if (v == tipoComissao && tipoComissao != 0) AnotarComissao(onde + (ulong)i + (ulong)Comissao.Distancia);
                        }
                });
            }
            catch (Exception e) { Erro = e.Message; }
            Terminou = true;
        }

        private void Anotar(ulong onde)
        {
            var b = new byte[4];
            if (Ler(onde, b, 4) < 4) return;
            uint uid = BitConverter.ToUInt32(b, 0);
            // Objeto liberado ou coincidencia: os atributos nao estao todos entre 1 e 100.
            if (uid == 0 || LerAtributos(onde) == null) return;
            if (enderecos.ContainsKey(uid)) repetidos.Add(uid);
            else enderecos[uid] = onde;
        }

        private void AnotarComissao(ulong onde)
        {
            var b = new byte[4];
            if (processo.Ler(onde, b, 4) < 4) return;
            uint uid = BitConverter.ToUInt32(b, 0);
            if (uid == 0 || LerComissao(uid, onde) == null) return;
            if (comissao.ContainsKey(uid)) comissaoRepetida.Add(uid);
            else comissao[uid] = onde;
        }

        public int QuantosNaComissao { get { return comissao.Count; } }

        /// 0 se a pessoa nao foi achada ou se ha mais de um objeto com o mesmo UID.
        public ulong OndeComissao(uint uid)
        {
            ulong e;
            return Terminou && !comissaoRepetida.Contains(uid) && comissao.TryGetValue(uid, out e) ? e : 0;
        }

        /// Os atributos, o CA e o PA de quem e da comissao, ou null se a pessoa sumiu ou algum valor for absurdo.
        public Dictionary<string, int> LerComissao(uint uid, ulong onde)
        {
            var b = new byte[8];
            if (Comissao == null || onde == 0 || processo.Ler(onde - (ulong)Comissao.Distancia, b, 8) < 8 || BitConverter.ToUInt64(b, 0) != tipoComissao) return null;
            if (processo.Ler(onde, b, 4) < 4 || BitConverter.ToUInt32(b, 0) != uid) return null;
            var v = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> c in Comissao.Campos)
            {
                int n = MapaComissao.EhHabilidade(c.Key) ? 2 : 1;
                if (processo.Ler(Somar(onde, c.Value), b, n) < n) return null;
                int x = n == 2 ? BitConverter.ToInt16(b, 0) : b[0];
                // O jogo tem gente com atributo zerado; mais que o maximo so acontece se o lugar estiver errado.
                if (x < 0 || x > Math.Max(100, Comissao.Teto(c.Key))) return null;
                v[c.Key] = x;
            }
            return v["CA"] <= v["PA"] ? v : null;
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarComissao(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerComissao(uid, onde);
            if (atual == null) return "a pessoa mudou de lugar na memoria; feche e abra o editor";
            var final = new Dictionary<string, int>(atual);
            foreach (Mudanca m in mudancas)
            {
                if (!atual.ContainsKey(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                // Voltar ao original pode passar da faixa: o proprio jogo tem gente com 0.
                if (m.Depois < 0 || m.Depois > Comissao.Teto(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
                final[m.Atributo] = m.Depois;
            }
            if (final["PA"] < final["CA"]) return "o PA ficaria menor que o CA";
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (EscreverComissao(onde, mudancas[i].Atributo, mudancas[i].Depois)) continue;
                for (int j = 0; j < i; j++) EscreverComissao(onde, mudancas[j].Atributo, mudancas[j].Antes);
                return "o Windows recusou a gravacao";
            }
            atual = LerComissao(uid, onde);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        private bool EscreverComissao(ulong onde, string campo, int valor)
        {
            return processo.Escrever(Somar(onde, Comissao.Campos[campo]), valor, MapaComissao.EhHabilidade(campo) ? 2 : 1);
        }

        private void AnotarClube(ulong onde)
        {
            var b = new byte[4];
            if (processo.Ler(onde + (ulong)Clube.Uid, b, 4) < 4) return;
            uint uid = BitConverter.ToUInt32(b, 0);
            // Selecoes e outros times usam o mesmo tipo, mas nao tem financas.
            if (uid == 0 || LerFinancas(uid, onde) == null) return;
            if (clubes.ContainsKey(uid)) clubesRepetidos.Add(uid);
            else clubes[uid] = onde;
        }

        public int QuantosClubes { get { return clubes.Count; } }

        /// 0 se o clube nao foi achado ou se ha mais de um objeto com o mesmo UID.
        public ulong OndeClube(uint uid)
        {
            ulong e;
            if (!Terminou || clubesRepetidos.Contains(uid) || !clubes.TryGetValue(uid, out e)) return 0;
            return e;
        }

        // Endereco das financas, ou 0 se o objeto nao for mais esse clube.
        private ulong OndeFinancas(uint uid, ulong clube)
        {
            var b = new byte[8];
            if (clube == 0 || processo.Ler(clube, b, 8) < 8 || BitConverter.ToUInt64(b, 0) != tipoClube) return 0;
            if (processo.Ler(clube + (ulong)Clube.Uid, b, 4) < 4 || BitConverter.ToUInt32(b, 0) != uid) return 0;
            if (processo.Ler(clube + (ulong)Clube.Financas, b, 8) < 8) return 0;
            ulong f = BitConverter.ToUInt64(b, 0);
            return f != 0 && processo.Ler(f, b, 8) == 8 && BitConverter.ToUInt64(b, 0) == tipoFinancas ? f : 0;
        }

        /// Saldo, Verba e Folha em libras, ou null se o clube sumiu ou algum valor for absurdo.
        public Dictionary<string, int> LerFinancas(uint uid, ulong clube)
        {
            ulong f = OndeFinancas(uid, clube);
            if (f == 0) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[4];
            foreach (KeyValuePair<string, int> c in Clube.Campos)
            {
                if (processo.Ler(f + (ulong)c.Value, b, 4) < 4) return null;
                int x = BitConverter.ToInt32(b, 0);
                // Saldo e verba ficam negativos em clubes de verdade; folha negativa so se o lugar estiver errado.
                if (x < 0 && c.Key == "Folha") return null;
                v[c.Key] = x;
            }
            return v;
        }

        private ulong Ponteiro(ulong onde)
        {
            var b = new byte[8];
            return onde != 0 && processo.Ler(onde, b, 8) == 8 ? BitConverter.ToUInt64(b, 0) : 0;
        }

        // Endereco de cada valor, ou null se o clube, o time principal ou o bloco nao forem os esperados.
        private Dictionary<string, ulong> OndeInstalacoes(uint uid, ulong clube)
        {
            if (Instalacoes == null || Clube == null) return null;
            ulong f = OndeFinancas(uid, clube);
            if (f == 0) return null;
            ulong time = Ponteiro(Ponteiro(clube + (ulong)Instalacoes.Times)), bloco = Ponteiro(clube + (ulong)Instalacoes.Bloco);
            if (time == 0 || bloco == 0 || Ponteiro(time) != tipoTime || Ponteiro(time + (ulong)Instalacoes.ClubeDoTime) != clube) return null;
            var onde = new Dictionary<string, ulong>();
            onde["Reputacao"] = time + (ulong)Instalacoes.Reputacao;
            onde["Alvo"] = clube + (ulong)Instalacoes.Alvo;
            foreach (KeyValuePair<string, int> c in Instalacoes.NoBloco) onde[c.Key] = bloco + (ulong)c.Value;
            foreach (KeyValuePair<string, int> c in Instalacoes.NasFinancas) onde[c.Key] = f + (ulong)c.Value;
            foreach (KeyValuePair<string, int> c in Instalacoes.Copias) onde["copia " + c.Key] = f + (ulong)c.Value;
            return onde;
        }

        private static int TamanhoDaInstalacao(string campo) { return campo == "Reputacao" || campo == "Alvo" ? 2 : 1; }

        /// Reputacao, Alvo, Treino, Base, Jovens, Recrutamento e Comercial; null se algo sumiu ou for absurdo.
        public Dictionary<string, int> LerInstalacoes(uint uid, ulong clube)
        {
            Dictionary<string, ulong> onde = OndeInstalacoes(uid, clube);
            if (onde == null) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[2];
            foreach (KeyValuePair<string, ulong> c in onde)
            {
                int n = TamanhoDaInstalacao(c.Key);
                if (processo.Ler(c.Value, b, n) < n) return null;
                int x = n == 2 ? BitConverter.ToUInt16(b, 0) : b[0];
                if (x > MapaInstalacoes.Teto(c.Key)) return null;
                v[c.Key] = x;
            }
            // O jogo mostra o do bloco. A copia as vezes esta um ponto atras, e isso nao e erro.
            foreach (string c in Instalacoes.Copias.Keys) v.Remove("copia " + c);
            return v;
        }

        /// Grava tudo ou nada, e as copias junto. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarInstalacoes(uint uid, ulong clube, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerInstalacoes(uid, clube);
            Dictionary<string, ulong> onde = OndeInstalacoes(uid, clube);
            if (atual == null || onde == null) return "o clube mudou de lugar na memoria; feche e abra o editor";
            var passos = new List<Mudanca>();
            foreach (Mudanca m in mudancas)
            {
                if (!atual.ContainsKey(m.Atributo) || m.Depois < 0 || m.Depois > MapaInstalacoes.Teto(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
                passos.Add(m);
                if (!Instalacoes.Copias.ContainsKey(m.Atributo)) continue;
                var b = new byte[1];
                if (processo.Ler(onde["copia " + m.Atributo], b, 1) < 1) return "nao li a copia de " + m.Atributo;
                passos.Add(new Mudanca { Atributo = "copia " + m.Atributo, Antes = b[0], Depois = m.Depois });
            }
            for (int i = 0; i < passos.Count; i++)
            {
                if (processo.Escrever(onde[passos[i].Atributo], passos[i].Depois, TamanhoDaInstalacao(passos[i].Atributo))) continue;
                for (int j = 0; j < i; j++) processo.Escrever(onde[passos[j].Atributo], passos[j].Antes, TamanhoDaInstalacao(passos[j].Atributo));
                return "o Windows recusou a gravacao";
            }
            atual = LerInstalacoes(uid, clube);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        /// O maximo que o editor grava, em libras. Longe do limite de 32 bits, para o jogo poder somar.
        public static int Teto(string campo)
        {
            return campo == "Saldo" ? 1000000000 : campo == "Verba" ? 500000000 : 20000000;
        }

        /// O minimo que o editor grava. So o saldo pode ser negativo (divida).
        public static int Piso(string campo) { return campo == "Saldo" ? -1000000000 : 0; }

        /// UID e numero no jogo de cada clube achado, sem os repetidos. So depois de Terminou.
        public Dictionary<uint, int> IndicesDosClubes()
        {
            var r = new Dictionary<uint, int>();
            var b = new byte[4];
            foreach (KeyValuePair<uint, ulong> c in clubes)
                if (!clubesRepetidos.Contains(c.Key) && processo.Ler(c.Value + (ulong)Clube.Indice, b, 4) == 4 && BitConverter.ToInt32(b, 0) >= 0) r[c.Key] = BitConverter.ToInt32(b, 0);
            return r;
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarFinancas(uint uid, ulong clube, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerFinancas(uid, clube);
            if (atual == null) return "o clube mudou de lugar na memoria; feche e abra o editor";
            foreach (Mudanca m in mudancas)
            {
                if (!atual.ContainsKey(m.Atributo) || (m.Depois < Piso(m.Atributo) && !(m.Atributo == "Verba" && m.Depois >= -Teto("Verba"))) || m.Depois > Teto(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
            }
            ulong f = OndeFinancas(uid, clube);
            if (f == 0) return "o clube mudou de lugar na memoria; feche e abra o editor";
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (processo.Escrever(f + (ulong)Clube.Campos[mudancas[i].Atributo], mudancas[i].Depois, 4)) continue;
                for (int j = 0; j < i; j++) processo.Escrever(f + (ulong)Clube.Campos[mudancas[j].Atributo], mudancas[j].Antes, 4);
                return "o Windows recusou a gravacao";
            }
            atual = LerFinancas(uid, clube);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        /// Null ate a leitura dos nomes terminar.
        public volatile List<Nomeado> Nomes;
        private volatile bool lendoNomes;
        public volatile int MsDosNomes;
        private readonly Dictionary<ulong, string> textos = new Dictionary<ulong, string>();

        /// Le os nomes de todos em outra thread. So depois de Terminou; chamar de novo nao faz nada.
        public void IniciarNomes()
        {
            if (!Terminou || lendoNomes || Nomes != null) return;
            lendoNomes = true;
            var t = new Thread(delegate()
            {
                try
                {
                    var relogio = System.Diagnostics.Stopwatch.StartNew();
                    List<Nomeado> lidos = LerNomes();
                    MsDosNomes = (int)relogio.ElapsedMilliseconds;
                    Nomes = lidos;
                }
                catch (Exception e) { Erro = e.Message; }
                lendoNomes = false;
            });
            t.IsBackground = true;
            t.Name = "EditorInGame nomes";
            t.Start();
        }

        /// Se da para soltar a memoria: nenhuma outra thread esta lendo.
        public bool Parada { get { return Terminou && !lendoNomes; } }

        /// Os atributos que LerNomes guarda de cada um, junto com o salario. Null: nenhum dos dois. So o app usa.
        public string[] ParaFiltrar = null;

        public List<Nomeado> LerNomes()
        {
            var lista = new List<Nomeado>();
            if (Mapa.Nomes.Count < 3) return lista;
            int ca, pa = 0, dia = 0, ano = 0, contrato = 0, de = -4, ate = 0;
            bool temCA = Mapa.Habilidade.TryGetValue("CA", out ca) && Mapa.Habilidade.TryGetValue("PA", out pa);
            bool temNascimento = Mapa.Medidas.TryGetValue("NascDia", out dia) && Mapa.Medidas.TryGetValue("NascAno", out ano);
            bool temContrato = tipoContrato != 0 && Mapa.Contrato.TryGetValue("Ponteiro", out contrato);
            if (temCA) de = Math.Min(de, Math.Min(ca, pa));
            foreach (int p in Mapa.Nomes.Values) ate = Math.Max(ate, p + 8);
            if (temNascimento) ate = Math.Max(ate, Math.Max(dia, ano) + 2);
            if (temContrato) ate = Math.Max(ate, contrato + 8);
            var posicoes = new int[Busca.Posicoes.GetLength(0)];
            bool temPosicoes = true;
            for (int i = 0; i < posicoes.Length; i++) temPosicoes &= Mapa.Extras.TryGetValue(Busca.Posicoes[i, 0], out posicoes[i]);
            if (temPosicoes) foreach (int p in posicoes) de = Math.Min(de, p);
            var atributos = new int[ParaFiltrar == null ? 0 : ParaFiltrar.Length];
            for (int i = 0; i < atributos.Length; i++)
            {
                if (!Mapa.Atributos.TryGetValue(ParaFiltrar[i], out atributos[i]) && !Mapa.Extras.TryGetValue(ParaFiltrar[i], out atributos[i])) { atributos[i] = int.MinValue; continue; }
                de = Math.Min(de, atributos[i]);
                ate = Math.Max(ate, atributos[i] + 1);
            }
            if (Mercado != null)
            {
                de = Math.Min(de, Mercado.Valor);
                ate = Math.Max(ate, Mercado.Sexo + 1);
            }
            var b = new byte[ate - de];
            foreach (KeyValuePair<uint, ulong> j in Todos())
            {
                if (!LerCampos(j.Value, de, b)) continue;
                string conhecido = Texto(b, Mapa.Nomes["Conhecido"] - de);
                string completo = (Texto(b, Mapa.Nomes["Primeiro"] - de) + " " + Texto(b, Mapa.Nomes["Sobrenome"] - de)).Trim();
                string nome = conhecido.Length > 0 ? conhecido : completo;
                int indice = BitConverter.ToInt32(b, -4 - de); // o indice do jogo fica logo antes do uid
                if (nome.Length == 0 || indice < 0) continue;
                var n = new Nomeado { Uid = j.Key, Indice = indice, CA = temCA ? BitConverter.ToInt16(b, ca - de) : 0, Nome = nome, Chave = Busca.Chave(nome, completo) };
                if (temCA) n.PA = BitConverter.ToInt16(b, pa - de);
                if (temNascimento)
                {
                    n.NascDia = BitConverter.ToUInt16(b, dia - de) & 0x1FF;
                    n.NascAno = BitConverter.ToUInt16(b, ano - de);
                }
                for (int i = 0; temPosicoes && i < posicoes.Length; i++)
                {
                    int v = b[posicoes[i] - de];
                    if (v >= PosicaoBoa) n.Posicoes |= 1 << i;
                    if (v >= PosicaoNatural) n.Naturais |= 1 << i;
                }
                if (ParaFiltrar != null)
                {
                    n.Atributos = new byte[atributos.Length];
                    for (int i = 0; i < atributos.Length; i++) if (atributos[i] != int.MinValue) n.Atributos[i] = b[atributos[i] - de];
                }
                if (Mercado != null)
                {
                    n.Mulher = (b[Mercado.Sexo - de] >> Mercado.BitMulher & 1) == 1;
                    n.Valor = Math.Max(-1, BitConverter.ToInt32(b, Mercado.Valor - de));
                    if (n.Valor == Mercado.ForaDeVenda) n.Valor = MapaMercado.ForaDoMercado;
                }
                if (temContrato) LerFimDoContrato(BitConverter.ToUInt64(b, contrato - de), n);
                lista.Add(n);
            }
            return lista;
        }

        /// O jogo lista a posicao a partir de 15 e a chama de natural a partir de 18.
        public const int PosicaoBoa = 15, PosicaoNatural = 18;
        private readonly byte[] doContrato = new byte[2];
        private readonly byte[] doTipo = new byte[8], doSalario = new byte[4];

        private void LerFimDoContrato(ulong c, Nomeado n)
        {
            if (c == 0) { n.FimAno = 0; return; }
            if (Ler(c, doTipo, 8) < 8 || BitConverter.ToUInt64(doTipo, 0) != tipoContrato) return;
            if (Ler(c + (ulong)Mapa.Contrato["FimDia"], doContrato, 2) < 2) return;
            int dia = BitConverter.ToUInt16(doContrato, 0) & 0x1FF;
            if (Ler(c + (ulong)Mapa.Contrato["FimAno"], doContrato, 2) < 2) return;
            int ano = BitConverter.ToUInt16(doContrato, 0);
            if (ParaFiltrar != null && Ler(c + (ulong)Mapa.Contrato["Salario"], doSalario, 4) == 4)
            {
                int salario = BitConverter.ToInt32(doSalario, 0);
                if (salario >= 0 && salario <= 50000000) n.Salario = salario;
            }
            if (Mercado != null && Ler(c + (ulong)Mercado.Campos["Situacao"], doSalario, 1) == 1) n.Situacao = doSalario[0];
            // O jogo guarda 01/01/1900 em contrato sem data de fim, comum em garotos e em clubes amadores.
            if (dia < 1 || dia > 366 || ano <= 1900 || ano > 3000) return;
            n.FimDia = dia;
            n.FimAno = ano;
        }

        // Muita gente divide o mesmo nome, entao cada texto e lido uma vez so. Vazio se nao houver.
        private string Texto(byte[] objeto, int onde)
        {
            ulong item = BitConverter.ToUInt64(objeto, onde);
            if (item < 0x10000 || item > 0x7FFFFFFFFFFFUL) return "";
            string t;
            if (textos.TryGetValue(item, out t)) return t;
            t = "";
            var b = new byte[132];
            if (Ler(item, b, 8) == 8)
            {
                ulong texto = BitConverter.ToUInt64(b, 0);
                if (texto >= 0x10000 && texto <= 0x7FFFFFFFFFFFUL && Ler(texto, b, 4) == 4)
                {
                    int n = BitConverter.ToInt32(b, 0);
                    if (n > 0 && n <= 128 && Ler(texto + 4, b, n) == n) t = System.Text.Encoding.UTF8.GetString(b, 0, n).Trim();
                }
            }
            textos[item] = t;
            return t;
        }

        /// Em quantos dias acaba o prazo depois da cura.
        public const int DiasAteAlta = 3;

        /// O jogo para o jogador ate o minimo de dias e encerra a lesao depois do maximo (medido em 24/12/2026). A cura antecipa os
        /// dois: so o minimo nao basta, e um prazo que ja passou deixa o jogador preso. Conta do dia em que ele se machucou.
        public static int DuracaoCurada(int dias, int decorridos)
        {
            return Math.Min(dias & 0xFFFF, decorridos + DiasAteAlta) | Math.Min(dias >> 16, decorridos + 1) << 16;
        }

        public static bool PrecisaCurar(int dias, int decorridos) { return (dias & 0xFFFF) - decorridos > DiasAteAlta; }

        /// O dia em que cada lesao comecou, com os mesmos nomes de LerLesoes. Null se nao der para ler.
        public Dictionary<string, DateTime> InicioDasLesoes(uint uid, ulong onde)
        {
            List<ulong> lesoes = OndeLesoes(uid, onde);
            if (lesoes == null) return null;
            var v = new Dictionary<string, DateTime>();
            var b = new byte[4];
            for (int i = 0; i < lesoes.Count; i++)
            {
                if (lesoes[i] < 0x10000 || Ler(lesoes[i] + (ulong)Mapa.Lesao["Inicio"], b, 4) < 4) return null;
                int dia = BitConverter.ToUInt16(b, 0) & 0x1FF, ano = BitConverter.ToUInt16(b, 2);
                if (dia < 1 || dia > 366 || ano < 1900 || ano > 3000) return null;
                v["Lesao" + i] = new DateTime(ano, 1, 1).AddDays(dia - 1);
            }
            return v;
        }

        // Os enderecos das lesoes em aberto; vazia se ele esta sadio, null se algo na lista for absurdo.
        private List<ulong> OndeLesoes(uint uid, ulong onde)
        {
            var b = new byte[64];
            if (Mapa.Lesao.Count == 0 || !AindaEh(uid, onde) || Ler(Lugar(onde, Mapa.Lesao["Ponteiro"]), b, 8) < 8) return null;
            var r = new List<ulong>();
            ulong lista = BitConverter.ToUInt64(b, 0);
            if (lista == 0) return r;
            if (Ler(lista, b, 16) < 16) return null;
            ulong inicio = BitConverter.ToUInt64(b, 0), fim = BitConverter.ToUInt64(b, 8);
            if (fim < inicio || fim - inicio > 64 || (fim - inicio) % 8 != 0) return null;
            int n = (int)(fim - inicio);
            if (n > 0 && Ler(inicio, b, n) < n) return null;
            for (int i = 0; i < n; i += 8) r.Add(BitConverter.ToUInt64(b, i));
            return r;
        }

        /// As lesoes em aberto: "Lesao0", "Lesao1"... com a duracao em dias, o maximo nos 16 bits de baixo e o minimo nos de cima.
        public Dictionary<string, int> LerLesoes(uint uid, ulong onde)
        {
            List<ulong> lesoes = OndeLesoes(uid, onde);
            if (lesoes == null) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[4];
            for (int i = 0; i < lesoes.Count; i++)
            {
                if (lesoes[i] < 0x10000 || Ler(lesoes[i] + (ulong)Mapa.Lesao["Inicio"], b, 4) < 4) return null;
                int dia = BitConverter.ToUInt16(b, 0) & 0x1FF, ano = BitConverter.ToUInt16(b, 2);
                if (dia > 366 || ano < 1900 || ano > 3000 || Ler(lesoes[i] + (ulong)Mapa.Lesao["Dias"], b, 4) < 4) return null;
                int dias = BitConverter.ToInt32(b, 0);
                if (!DuracaoCerta(dias)) return null;
                v["Lesao" + i] = dias;
            }
            return v;
        }

        private static bool DuracaoCerta(int dias)
        {
            int maximo = dias & 0xFFFF, minimo = dias >> 16;
            return minimo >= 0 && minimo <= maximo && maximo >= 1 && maximo <= 2000;
        }

        /// Muda a duracao das lesoes. Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarLesoes(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerLesoes(uid, onde);
            List<ulong> lesoes = OndeLesoes(uid, onde);
            if (atual == null || lesoes == null || lesoes.Count != atual.Count) return "a lesao mudou de lugar na memoria; feche e abra o editor";
            foreach (Mudanca m in mudancas)
            {
                int agora;
                if (!DuracaoCerta(m.Depois)) return "duracao invalida";
                if (!atual.TryGetValue(m.Atributo, out agora) || agora != m.Antes) return "a lesao mudou desde que foi lida; feche e abra o editor";
            }
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (EscreverLesao(lesoes, mudancas[i].Atributo, mudancas[i].Depois)) continue;
                for (int k = 0; k < i; k++) EscreverLesao(lesoes, mudancas[k].Atributo, mudancas[k].Antes);
                return "o Windows recusou a gravacao";
            }
            atual = LerLesoes(uid, onde);
            foreach (Mudanca m in mudancas)
                if (atual == null || !atual.ContainsKey(m.Atributo) || atual[m.Atributo] != m.Depois) return "a duracao da lesao nao ficou gravada";
            return null;
        }

        private bool EscreverLesao(List<ulong> lesoes, string qual, int dias)
        {
            return processo.Escrever(lesoes[int.Parse(qual.Substring(5), CultureInfo.InvariantCulture)] + (ulong)Mapa.Lesao["Dias"], dias, 4);
        }

        private static readonly string[] CamposDoContrato = { "Salario", "InicioDia", "InicioAno", "FimDia", "FimAno" };

        // Endereco do contrato, ou 0 se o jogador nao tiver um ou o objeto nao for mais ele.
        private ulong OndeContrato(uint uid, ulong onde)
        {
            var b = new byte[8];
            if (tipoContrato == 0 || !AindaEh(uid, onde) || Ler(onde + (ulong)Mapa.Contrato["Ponteiro"], b, 8) < 8) return 0;
            ulong c = BitConverter.ToUInt64(b, 0);
            return c != 0 && Ler(c, b, 8) == 8 && BitConverter.ToUInt64(b, 0) == tipoContrato ? c : 0;
        }

        /// Os campos do contrato, ou null se nao houver contrato ou algum valor for absurdo.
        public Dictionary<string, int> LerContrato(uint uid, ulong onde)
        {
            ulong c = OndeContrato(uid, onde);
            if (c == 0) return null;
            var v = new Dictionary<string, int>();
            var b = new byte[4];
            foreach (string campo in CamposDoContrato)
            {
                int n = campo == "Salario" ? 4 : 2;
                if (Ler(c + (ulong)Mapa.Contrato[campo], b, n) < n) return null;
                v[campo] = n == 4 ? BitConverter.ToInt32(b, 0) : BitConverter.ToUInt16(b, 0);
            }
            bool certo = v["Salario"] >= 0 && v["Salario"] <= 50000000 && v["FimDia"] >= 1 && v["FimDia"] <= 366 && v["FimAno"] >= v["InicioAno"] && v["FimAno"] < 3000 && v["InicioAno"] > 1900;
            return certo ? v : null;
        }

        /// O mesmo dia do calendario em outro ano: 31/12 e o dia 365, ou 366 em ano bissexto.
        public static int DiaEmOutroAno(int dia, int de, int para)
        {
            DateTime d = new DateTime(de, 1, 1).AddDays(dia - 1);
            return new DateTime(para, d.Month, Math.Min(d.Day, DateTime.DaysInMonth(para, d.Month))).DayOfYear;
        }

        /// O contrato dura de 1 a 15 anos.
        public static int PisoDoContrato(string campo, Dictionary<string, int> naMemoria) { return campo == "FimAno" ? naMemoria["InicioAno"] + 1 : campo == "FimDia" ? 1 : 0; }

        public static int TetoDoContrato(string campo, Dictionary<string, int> naMemoria) { return campo == "FimAno" ? naMemoria["InicioAno"] + 15 : campo == "FimDia" ? 366 : 2000000; }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarContrato(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerContrato(uid, onde);
            if (atual == null) return "o contrato mudou de lugar na memoria; feche e abra o editor";
            foreach (Mudanca m in mudancas)
            {
                if ((m.Atributo != "Salario" && m.Atributo != "FimAno" && m.Atributo != "FimDia") || m.Depois < PisoDoContrato(m.Atributo, atual) || m.Depois > TetoDoContrato(m.Atributo, atual)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
            }
            ulong c = OndeContrato(uid, onde);
            if (c == 0) return "o contrato mudou de lugar na memoria; feche e abra o editor";
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (EscreverContrato(c, mudancas[i].Atributo, mudancas[i].Depois)) continue;
                for (int k = 0; k < i; k++) EscreverContrato(c, mudancas[k].Atributo, mudancas[k].Antes);
                return "o Windows recusou a gravacao";
            }
            atual = LerContrato(uid, onde);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        private bool EscreverContrato(ulong contrato, string campo, int valor)
        {
            return processo.Escrever(contrato + (ulong)Mapa.Contrato[campo], valor, campo == "Salario" ? 4 : 2);
        }

        private void AnotarEstadio(ulong onde)
        {
            var b = new byte[4];
            if (processo.Ler(onde + (ulong)Estadio.Indice, b, 4) < 4) return;
            int indice = BitConverter.ToInt32(b, 0);
            if (indice < 0 || LerEstadio(indice, onde) == null) return;
            if (estadios.ContainsKey(indice)) estadiosRepetidos.Add(indice);
            else estadios[indice] = onde;
        }

        /// 0 se o estadio nao foi achado ou se ha mais de um objeto com o mesmo indice.
        public ulong OndeEstadio(int indice)
        {
            ulong e;
            return Terminou && !estadiosRepetidos.Contains(indice) && estadios.TryGetValue(indice, out e) ? e : 0;
        }

        /// Os campos do estadio, ou null se o objeto nao for mais ele ou algum valor for absurdo.
        public Dictionary<string, int> LerEstadio(int indice, ulong onde)
        {
            var b = new byte[8];
            if (onde == 0 || processo.Ler(onde, b, 8) < 8 || BitConverter.ToUInt64(b, 0) != tipoEstadio) return null;
            if (processo.Ler(onde + (ulong)Estadio.Indice, b, 4) < 4 || BitConverter.ToInt32(b, 0) != indice) return null;
            var v = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> c in Estadio.Campos)
            {
                int n = MapaEstadio.Tamanho(c.Key);
                if (processo.Ler(onde + (ulong)c.Value, b, n) < n) return null;
                int x = n == 2 ? BitConverter.ToInt16(b, 0) : BitConverter.ToInt32(b, 0);
                if (x < 0 || (n == 4 && x > 1000000)) return null;
                v[c.Key] = x;
            }
            return v;
        }

        public string NomeDoEstadio(ulong onde)
        {
            var b = new byte[204];
            if (processo.Ler(onde + (ulong)Estadio.Nome, b, 8) < 8) return "";
            ulong texto = BitConverter.ToUInt64(b, 0);
            if (texto < 0x10000 || texto > 0x7FFFFFFFFFFFUL || processo.Ler(texto, b, 4) < 4) return "";
            int n = BitConverter.ToInt32(b, 0);
            return n > 0 && n <= 200 && processo.Ler(texto + 4, b, n) == n ? System.Text.Encoding.UTF8.GetString(b, 0, n) : "";
        }

        /// O campo vai de 90 x 55 m a 120 x 90 m, como nos proprios estadios do jogo.
        public static int PisoDoEstadio(string campo) { return campo == "Comprimento" ? 900 : campo == "Largura" ? 550 : campo == "Capacidade" ? 500 : 0; }

        public static int TetoDoEstadio(string campo)
        {
            return campo == "Comprimento" ? 1200 : campo == "Largura" ? 900 : campo == "Gramado" ? 200 : campo == "Expansao" ? 200000 : 120000;
        }

        /// As mudancas para o estadio ficar com esta capacidade: os sentados seguem a mesma proporcao, e o limite em vigor
        /// e o limite de obras nao podem ficar abaixo do total. Mantem o que ja estava escolhido nos outros campos.
        public static Dictionary<string, int> ComCapacidade(Dictionary<string, int> naMemoria, Dictionary<string, int> escolhidos, int nova)
        {
            nova = Math.Max(PisoDoEstadio("Capacidade"), Math.Min(TetoDoEstadio("Capacidade"), nova));
            int total = naMemoria["Capacidade"], sentados = naMemoria["Sentados"];
            var v = new Dictionary<string, int>(escolhidos);
            v["Capacidade"] = nova;
            v["Sentados"] = total <= 0 ? nova : (int)Math.Min(nova, Math.Round((double)sentados * nova / total));
            v["Limite"] = naMemoria["Limite"] == 0 ? 0 : nova;
            v["Expansao"] = Math.Max(naMemoria["Expansao"], nova);
            if (nova == total) foreach (string c in new[] { "Capacidade", "Sentados", "Limite", "Expansao" }) v.Remove(c);
            foreach (string c in new List<string>(v.Keys)) if (v[c] == naMemoria[c]) v.Remove(c);
            return v;
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string GravarEstadio(int indice, ulong onde, List<Mudanca> mudancas)
        {
            Dictionary<string, int> atual = LerEstadio(indice, onde);
            if (atual == null) return "o estadio mudou de lugar na memoria; feche e abra o editor";
            foreach (Mudanca m in mudancas)
            {
                if (!atual.ContainsKey(m.Atributo) || m.Depois < PisoDoEstadio(m.Atributo) || m.Depois > TetoDoEstadio(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
            }
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (EscreverEstadio(onde, mudancas[i].Atributo, mudancas[i].Depois)) continue;
                for (int j = 0; j < i; j++) EscreverEstadio(onde, mudancas[j].Atributo, mudancas[j].Antes);
                return "o Windows recusou a gravacao";
            }
            atual = LerEstadio(indice, onde);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        private bool EscreverEstadio(ulong onde, string campo, int valor)
        {
            return processo.Escrever(onde + (ulong)Estadio.Campos[campo], valor, MapaEstadio.Tamanho(campo));
        }

        public int Quantos { get { return enderecos.Count; } }

        /// Uid e endereco de cada jogador sem repeticao.
        public IEnumerable<KeyValuePair<uint, ulong>> Todos()
        {
            foreach (KeyValuePair<uint, ulong> j in enderecos)
                if (!repetidos.Contains(j.Key)) yield return j;
        }

        public int QuantosRepetidos { get { return repetidos.Count; } }

        /// 0 se o jogador nao foi achado ou se ha mais de um objeto com o mesmo UID.
        public ulong Onde(uint uid)
        {
            ulong e;
            if (!Terminou || repetidos.Contains(uid) || !enderecos.TryGetValue(uid, out e)) return 0;
            return e;
        }

        public static int Exibido(int bruto) { return Math.Max(1, (bruto + 2) / 5); }

        public static int Bruto(int exibido) { return Math.Max(1, Math.Min(20, exibido)) * 5; }

        /// O PreferredFoot do jogo: 0 so esquerdo, 1 esquerdo, 2 so direito, 3 direito, 4 os dois.
        public static int PePreferido(int esquerdo, int direito)
        {
            if (Exibido(Math.Min(esquerdo, direito)) >= 18) return 4;
            return esquerdo > direito ? (Exibido(direito) < 8 ? 0 : 1) : (Exibido(esquerdo) < 8 ? 2 : 3);
        }

        /// Nivel de um pe para a tela: 0 fraco, 1 mais ou menos, 2 bom, 3 forte. O 8 e o 18 sao cortes do jogo; o 13 e nosso.
        public static int NivelPe(int bruto)
        {
            int v = Exibido(bruto);
            return v >= 18 ? 3 : v >= 13 ? 2 : v >= 8 ? 1 : 0;
        }

        /// Anos completos no dia de hoje. O dia e o do ano, de 1 a 366.
        public static int Idade(int nascAno, int nascDia, DateTime hoje)
        {
            DateTime n = new DateTime(nascAno, 1, 1).AddDays(Math.Max(1, nascDia) - 1);
            int anos = hoje.Year - n.Year;
            return hoje.Month < n.Month || (hoje.Month == n.Month && hoje.Day < n.Day) ? anos - 1 : anos;
        }

        public static bool EhHabilidade(string campo) { return campo == "CA" || campo == "PA"; }

        // Tira da copia o ponteiro que faz dela um jogador, para a proxima varredura nao a achar. Ver Processo.Varrer.
        private void ApagarTipo(byte[] b, int de)
        {
            int i = -Mapa.DistanciaDoTipo - de;
            if (i > -8 && i < b.Length) Array.Clear(b, Math.Max(0, i), Math.Min(b.Length, i + 8) - Math.Max(0, i));
        }

        // Quanto recua o que fica antes do ponteiro de tipo: 0 no jogador comum.
        private int RecuoDe(ulong onde)
        {
            return tipoVeterano != 0 && Ponteiro(onde - (ulong)Mapa.DistanciaDoTipo) == tipoVeterano ? Mapa.Recuo : 0;
        }

        private ulong Lugar(ulong onde, int campo) { return Somar(onde, campo < -Mapa.DistanciaDoTipo ? campo - RecuoDe(onde) : campo); }

        // Le do campo "de" em diante e deixa tudo nas distancias do jogador comum, sem o ponteiro de tipo.
        private bool LerCampos(ulong onde, int de, byte[] b)
        {
            int recuo = RecuoDe(onde), antes = Math.Min(b.Length, Math.Max(0, -Mapa.DistanciaDoTipo - de));
            if (recuo == 0 || antes == 0)
            {
                if (Ler(Somar(onde, de), b, b.Length) < b.Length) return false;
            }
            else
            {
                var resto = new byte[b.Length - antes];
                if (resto.Length > 0 && Ler(Somar(onde, de + antes), resto, resto.Length) < resto.Length) return false;
                if (Ler(Somar(onde, de - recuo), b, antes) < antes) return false;
                Array.Copy(resto, 0, b, antes, resto.Length);
                Array.Clear(resto, 0, resto.Length);
            }
            ApagarTipo(b, de);
            return true;
        }

        /// Atributos (1-100) e, se mapeados, extras, medidas e CA e PA (0-200). Null se algum estiver fora da faixa.
        public Dictionary<string, int> LerAtributos(ulong onde)
        {
            var b = new byte[maior - menor + 1];
            if (!LerCampos(onde, menor, b)) return null;
            var v = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> a in Mapa.Atributos)
            {
                byte x = b[a.Value - menor];
                if (x < 1 || x > 100) return null;
                v[a.Key] = x;
            }
            foreach (KeyValuePair<string, int> a in Mapa.Extras)
            {
                byte x = b[a.Value - menor];
                if (x < 1 || x > Mapa.Teto(a.Key)) return null;
                v[a.Key] = x;
            }
            foreach (KeyValuePair<string, int> a in Mapa.Habilidade)
            {
                int x = BitConverter.ToInt16(b, a.Value - menor);
                if (x < 0 || x > 200) return null;
                v[a.Key] = x;
            }
            foreach (KeyValuePair<string, int> a in Mapa.Chaves) v[a.Key] = b[a.Value - menor];
            foreach (KeyValuePair<string, int> a in Mapa.Medidas)
                v[a.Key] = a.Key == "Altura" ? b[a.Value - menor] : BitConverter.ToInt16(b, a.Value - menor);
            return v;
        }

        public bool AindaEh(uint uid, ulong onde)
        {
            var b = new byte[8];
            if (onde == 0) return false;
            ulong v = Ponteiro(onde - (ulong)Mapa.DistanciaDoTipo);
            if (v == 0 || (v != tipo && v != tipoVeterano)) return false;
            return Ler(onde, b, 4) == 4 && BitConverter.ToUInt32(b, 0) == uid;
        }

        /// Grava tudo ou nada. Devolve null se deu certo, ou o motivo de nao ter gravado.
        public string Gravar(uint uid, ulong onde, List<Mudanca> mudancas)
        {
            if (!AindaEh(uid, onde)) return "o jogador mudou de lugar na memoria; feche e abra o editor";
            Dictionary<string, int> atual = LerAtributos(onde);
            if (atual == null) return "valores fora da faixa esperada";
            var final = new Dictionary<string, int>(atual);
            foreach (Mudanca m in mudancas)
            {
                if (!atual.ContainsKey(m.Atributo) || m.Depois < Mapa.Piso(m.Atributo) || m.Depois > Mapa.Teto(m.Atributo)) return "mudanca invalida em " + m.Atributo;
                if (atual[m.Atributo] != m.Antes) return m.Atributo + " mudou desde que foi lido; feche e abra o editor";
                final[m.Atributo] = m.Depois;
            }
            if (Mapa.Habilidade.Count > 0 && final["PA"] < final["CA"]) return "o PA ficaria menor que o CA";
            for (int i = 0; i < mudancas.Count; i++)
            {
                if (Escrever(onde, mudancas[i].Atributo, mudancas[i].Depois)) continue;
                for (int j = 0; j < i; j++) Escrever(onde, mudancas[j].Atributo, mudancas[j].Antes);
                return "o Windows recusou a gravacao";
            }
            atual = LerAtributos(onde);
            foreach (Mudanca m in mudancas)
                if (atual == null || atual[m.Atributo] != m.Depois) return "o valor de " + m.Atributo + " nao ficou gravado";
            return null;
        }

        public void Fechar() { processo.Fechar(); }

        private static ulong Somar(ulong e, int d) { return (ulong)((long)e + d); }

        private bool Escrever(ulong onde, string campo, int valor)
        {
            if (EhHabilidade(campo)) return processo.Escrever(Lugar(onde, Mapa.Habilidade[campo]), valor, 2);
            int p;
            if (Mapa.Medidas.TryGetValue(campo, out p)) return processo.Escrever(Lugar(onde, p), valor, campo == "Altura" ? 1 : 2);
            if (!Mapa.Atributos.TryGetValue(campo, out p) && !Mapa.Chaves.TryGetValue(campo, out p)) p = Mapa.Extras[campo];
            return processo.Escrever(Lugar(onde, p), valor, 1);
        }

        private int Ler(ulong de, byte[] para, int quanto) { return processo.Ler(de, para, quanto); }
    }
}
