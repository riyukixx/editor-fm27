// Testa mod\Memoria.cs com jogadores e clubes falsos na memoria deste proprio programa. Nao toca no FM.
// Uso: TesteMemoria.exe CAMINHO_DO_mapa.json CAMINHO_DO_mapa-clube.json
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace EditorInGame
{
    internal static class TesteMemoria
    {
        private const ulong BaseFalsa = 0x7FF000000000;
        private static int falhas;

        private static void Ok(bool certo, string nome)
        {
            Console.WriteLine((certo ? "ok    " : "FALHA ") + nome);
            if (!certo) falhas++;
        }

        // Aloca um jogador falso e devolve o endereco do uid.
        // O veterano tem outro tipo, e tudo que fica antes do ponteiro de tipo recua.
        private static ulong Criar(Mapa m, uint uid, byte valor, bool veterano = false)
        {
            long r = veterano ? m.Recuo : 0;
            long b = Marshal.AllocHGlobal(2048).ToInt64();
            for (int i = 0; i < 2048; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            long tipo = ((b + 15) & ~15L) + 1024;
            Marshal.WriteInt64(new IntPtr(tipo), (long)(BaseFalsa + (veterano ? m.TipoVeterano : m.TipoNoModulo)));
            long onde = tipo + m.DistanciaDoTipo;
            Marshal.WriteInt32(new IntPtr(onde), unchecked((int)uid));
            foreach (int p in m.Atributos.Values) Marshal.WriteByte(new IntPtr(onde + p - r), valor);
            foreach (int p in m.Extras.Values) Marshal.WriteByte(new IntPtr(onde + (p < 0 ? p - r : p)), 10);
            Marshal.WriteInt16(new IntPtr(onde + m.Habilidade["CA"] - r), 100);
            Marshal.WriteInt16(new IntPtr(onde + m.Habilidade["PA"] - r), 150);
            return (ulong)onde;
        }

        // Clube falso com as financas em outro objeto. Devolve o endereco do clube; "financas" recebe o outro.
        private static ulong CriarClube(MapaClube m, uint uid, int saldo, int verba, int folha, bool comFinancas, out ulong financas)
        {
            long b = Marshal.AllocHGlobal(8192).ToInt64();
            for (int i = 0; i < 8192; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            long clube = (b + 15) & ~15L, f = clube + 1024;
            Marshal.WriteInt64(new IntPtr(clube), (long)(BaseFalsa + m.TipoClube));
            Marshal.WriteInt32(new IntPtr(clube + m.Uid), unchecked((int)uid));
            Marshal.WriteInt64(new IntPtr(clube + m.Financas), f);
            Marshal.WriteInt64(new IntPtr(f), (long)(BaseFalsa + m.TipoFinancas) + (comFinancas ? 0 : 8));
            Marshal.WriteInt32(new IntPtr(f + m.Campos["Saldo"]), saldo);
            Marshal.WriteInt32(new IntPtr(f + m.Campos["Verba"]), verba);
            Marshal.WriteInt32(new IntPtr(f + m.Campos["Folha"]), folha);
            financas = (ulong)f;
            return (ulong)clube;
        }

        private static List<Mudanca> Uma(string campo, int antes, int depois)
        {
            return new List<Mudanca> { new Mudanca { Atributo = campo, Antes = antes, Depois = depois } };
        }

        private static void TestarClube(MapaClube m, Memoria mem, ulong clube, ulong f, ulong outro)
        {
            const uint Uid = 900000319;
            Ok(mem.OndeClube(Uid) == clube && mem.OndeClube(900000320) == outro, "acha os clubes certos");
            Ok(mem.OndeClube(900000321) == 0, "recusa clube repetido");
            Ok(mem.OndeClube(900000322) == 0, "ignora time sem financas");
            Ok(mem.OndeClube(900000323) != 0 && mem.LerFinancas(900000323, mem.OndeClube(900000323))["Verba"] == -1, "aceita clube com verba negativa, que existe no jogo");
            Ok(mem.GravarFinancas(900000323, mem.OndeClube(900000323), Uma("Verba", -1, 9)) == null && mem.GravarFinancas(900000323, mem.OndeClube(900000323), Uma("Verba", 9, -1)) == null, "devolve a verba negativa original");
            Ok(mem.OndeClube(900000324) == 0, "recusa clube com folha negativa");
            Dictionary<uint, int> indices = mem.IndicesDosClubes();
            Ok(indices.ContainsKey(Uid) && !indices.ContainsKey(900000321) && !indices.ContainsKey(900000322), "indices: so clubes com financas e sem repetir");
            Dictionary<string, int> v = mem.LerFinancas(Uid, clube);
            Ok(v != null && v["Saldo"] == -1184322 && v["Verba"] == 1573350 && v["Folha"] == 360375, "le saldo negativo, verba e folha");
            var antes = new byte[4096];
            Marshal.Copy(new IntPtr((long)f - 512), antes, 0, antes.Length);
            var tres = Uma("Saldo", -1184322, 50000000);
            tres.AddRange(Uma("Verba", 1573350, 30000000));
            tres.AddRange(Uma("Folha", 360375, 1000000));
            Ok(mem.GravarFinancas(Uid, clube, tres) == null, "grava saldo, verba e folha");
            v = mem.LerFinancas(Uid, clube);
            Ok(v != null && v["Saldo"] == 50000000 && v["Verba"] == 30000000 && v["Folha"] == 1000000, "valores do clube gravados");
            bool so = true;
            for (int i = 0; i < antes.Length; i++)
            {
                bool campo = false;
                foreach (int p in m.Campos.Values) campo |= i - 512 >= p && i - 512 < p + 4;
                so &= campo || antes[i] == Marshal.ReadByte(new IntPtr((long)f - 512 + i));
            }
            Ok(so, "nada mais mudou nas financas");
            Ok(mem.GravarFinancas(Uid, clube, tres) != null, "recusa se o dinheiro mudou desde a leitura");
            Ok(mem.GravarFinancas(Uid, clube, Uma("Verba", 30000000, Memoria.Teto("Verba") + 1)) != null, "recusa verba acima do teto");
            Ok(mem.GravarFinancas(Uid, clube, Uma("Folha", 1000000, -1)) != null, "recusa folha negativa");
            var mista = Uma("Saldo", 50000000, 60000000);
            mista.AddRange(Uma("Folha", 1000000, Memoria.Teto("Folha") + 1));
            Ok(mem.GravarFinancas(Uid, clube, mista) != null && mem.LerFinancas(Uid, clube)["Saldo"] == 50000000, "um valor invalido: nao grava nenhum");
            Ok(mem.GravarFinancas(900000320, clube, Uma("Saldo", 50000000, 1)) != null, "recusa uid de outro clube");
            Marshal.WriteInt64(new IntPtr((long)f), 0);
            Ok(mem.LerFinancas(Uid, clube) == null, "percebe financas que deixaram de existir");
        }

        private static MapaEstadio MapaDeMentira()
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{ \"build\": \"b\", \"tipo_estadio\": \"0x4faf128\", \"indice\": 8, \"nome\": 64, \"campos\": { \"Capacidade\": 124, \"Sentados\": 128, \"Limite\": 132, \"Expansao\": 140, \"Comprimento\": 152, \"Largura\": 154, \"Gramado\": 168 } }");
            MapaEstadio m = MapaEstadio.Carregar(arquivo);
            File.Delete(arquivo);
            return m;
        }

        private static long CriarEstadio(MapaEstadio m, int indice, int capacidade)
        {
            long b = (Marshal.AllocHGlobal(1024).ToInt64() + 15) & ~15L;
            for (int i = 0; i < 700; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            Marshal.WriteInt64(new IntPtr(b), (long)(BaseFalsa + m.Tipo));
            Marshal.WriteInt32(new IntPtr(b + 8), indice);
            Marshal.WriteInt64(new IntPtr(b + 64), b + 400);
            byte[] nome = System.Text.Encoding.UTF8.GetBytes("Estádio São Jorge");
            Marshal.WriteInt32(new IntPtr(b + 400), nome.Length);
            Marshal.Copy(nome, 0, new IntPtr(b + 404), nome.Length);
            int[] v = { capacidade, capacidade / 2, capacidade, 0, 60000 };
            for (int i = 0; i < v.Length; i++) Marshal.WriteInt32(new IntPtr(b + 124 + i * 4), v[i]);
            Marshal.WriteInt16(new IntPtr(b + 152), 1050);
            Marshal.WriteInt16(new IntPtr(b + 154), 680);
            Marshal.WriteInt16(new IntPtr(b + 168), 79);
            return b;
        }

        private static void TestarEstadio(MapaEstadio m, Memoria mem, long e)
        {
            Ok(mem.OndeEstadio(7) == (ulong)e && mem.OndeEstadio(8) == 0 && mem.OndeEstadio(9) == 0 && mem.OndeEstadio(99) == 0, "acha o estadio; recusa repetido e absurdo");
            Dictionary<string, int> v = mem.LerEstadio(7, (ulong)e);
            Ok(v != null && v["Capacidade"] == 40000 && v["Sentados"] == 20000 && v["Comprimento"] == 1050 && v["Gramado"] == 79, "le o estadio");
            Ok(mem.NomeDoEstadio((ulong)e) == "Estádio São Jorge", "le o nome do estadio");
            Dictionary<string, int> novos = Memoria.ComCapacidade(v, new Dictionary<string, int> { { "Gramado", 200 } }, 80000);
            Ok(novos["Capacidade"] == 80000 && novos["Sentados"] == 40000 && novos["Limite"] == 80000 && novos["Expansao"] == 80000 && novos["Gramado"] == 200, "capacidade leva junto sentados e limites");
            Ok(Memoria.ComCapacidade(v, novos, 40000).Count == 1 && Memoria.ComCapacidade(v, novos, 999999)["Capacidade"] == 120000, "voltar a capacidade desfaz; respeita o teto");
            var antes = new byte[192];
            Marshal.Copy(new IntPtr(e), antes, 0, 192);
            var mud = new List<Mudanca>();
            foreach (KeyValuePair<string, int> n in novos) mud.Add(new Mudanca { Atributo = n.Key, Antes = v[n.Key], Depois = n.Value });
            Ok(mem.GravarEstadio(7, (ulong)e, mud) == null && mem.LerEstadio(7, (ulong)e)["Capacidade"] == 80000, "grava o estadio");
            bool so = true;
            for (int i = 0; i < 192; i++)
            {
                bool campo = false;
                foreach (KeyValuePair<string, int> c in m.Campos) campo |= i >= c.Value && i < c.Value + MapaEstadio.Tamanho(c.Key);
                so &= campo || antes[i] == Marshal.ReadByte(new IntPtr(e + i));
            }
            Ok(so, "nada mais mudou no estadio");
            Ok(mem.GravarEstadio(7, (ulong)e, Uma("Gramado", 200, 201)) != null && mem.GravarEstadio(7, (ulong)e, Uma("Comprimento", 1050, 890)) != null &&
               mem.GravarEstadio(7, (ulong)e, Uma("Gramado", 79, 100)) != null && mem.GravarEstadio(6, (ulong)e, Uma("Gramado", 200, 100)) != null, "recusa faixa, valor velho e indice errados");
        }

        private static MapaComissao MapaDaComissao()
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{\n \"build\": \"b\",\n \"tipo_comissao\": \"0x4f49ea8\",\n \"distancia\": 12,\n \"habilidade\": {\n  \"CA\": -50,\n  \"PA\": -48\n },\n \"cem\": {\n  \"Attacking\": -218,\n  \"Physiotherapy\": -220\n },\n \"vinte\": {\n  \"Authority\": -248,\n  \"Adaptability\": 100\n }\n}\n");
            MapaComissao m = MapaComissao.Carregar(arquivo);
            File.Delete(arquivo);
            return m;
        }

        private static ulong CriarMembro(MapaComissao m, uint uid, short ca, short pa)
        {
            long b = (Marshal.AllocHGlobal(1024).ToInt64() + 15) & ~15L;
            for (int i = 0; i < 1000; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            long onde = b + 512 + m.Distancia;
            Marshal.WriteInt64(new IntPtr(b + 512), (long)(BaseFalsa + m.Tipo));
            Marshal.WriteInt32(new IntPtr(onde), unchecked((int)uid));
            foreach (KeyValuePair<string, int> c in m.Campos) if (!MapaComissao.EhHabilidade(c.Key)) Marshal.WriteByte(new IntPtr(onde + c.Value), 10);
            Marshal.WriteInt16(new IntPtr(onde - 50), ca);
            Marshal.WriteInt16(new IntPtr(onde - 48), pa);
            return (ulong)onde;
        }

        private static void TestarComissao(MapaComissao m, Memoria mem, ulong a)
        {
            const uint Uid = 700000001;
            Ok(m.Campos.Count == 6 && m.Teto("CA") == 200 && m.Teto("Attacking") == 100 && m.Teto("Authority") == 20, "le o mapa da comissao");
            Ok(m.Exibido("Attacking", 48) == 10 && m.Bruto("Attacking", 20) == 100 && m.Exibido("Authority", 12) == 12 && m.Bruto("Authority", 20) == 20, "as duas escalas da comissao");
            var antesCA = new Dictionary<string, int> { { "CA", 100 }, { "PA", 120 }, { "Attacking", 48 }, { "Physiotherapy", 48 }, { "Authority", 10 }, { "Adaptability", 10 } };
            var depoisCA = new Dictionary<string, int>(antesCA);
            Ok(m.PedidoDeCA(antesCA, depoisCA) == 100, "sem mudanca, pede o mesmo CA");
            depoisCA["Attacking"] = 63; depoisCA["Authority"] = 12; depoisCA["Physiotherapy"] = 13; depoisCA["CA"] = 150;
            Ok(m.PedidoDeCA(antesCA, depoisCA) == 110, "pede 2 de CA por ponto a mais; ponto a menos nao desconta");
            Ok(mem.OndeComissao(Uid) == a && mem.OndeComissao(700000002) == 0 && mem.OndeComissao(700000003) == 0 && mem.QuantosNaComissao == 2, "acha a comissao; recusa repetido e CA maior que PA");
            var antes = new byte[900];
            Marshal.Copy(new IntPtr((long)a - 500), antes, 0, 900);
            var tres = Uma("Attacking", 10, 100);
            tres.AddRange(Uma("Authority", 10, 20));
            tres.AddRange(Uma("CA", 100, 160));
            Ok(mem.GravarComissao(Uid, a, tres) != null && Byte(a, -218) == 10, "comissao: PA menor que CA nao grava nada");
            tres.AddRange(Uma("PA", 120, 170));
            Ok(mem.GravarComissao(Uid, a, tres) == null && Byte(a, -218) == 100 && Byte(a, -248) == 20 && Curto(a, -50) == 160 && Curto(a, -48) == 170, "grava a comissao");
            int mudou = 0;
            for (int i = 0; i < 900; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)a - 500 + i))) mudou++;
            Ok(mudou == 4, "nada mais mudou na comissao");
            Ok(mem.GravarComissao(Uid, a, tres) != null && mem.GravarComissao(Uid, a, Uma("Authority", 20, 21)) != null && mem.GravarComissao(Uid, a, Uma("Attacking", 100, 101)) != null &&
               mem.GravarComissao(Uid, a, Uma("PA", 170, 201)) != null && mem.GravarComissao(Uid, a, Uma("Nada", 1, 2)) != null && mem.GravarComissao(700000009, a, Uma("Attacking", 100, 1)) != null, "recusa valor velho, faixa, campo e uid errados");
            Marshal.WriteInt64(new IntPtr((long)a - m.Distancia), 0);
            Ok(mem.LerComissao(Uid, a) == null, "percebe pessoa que deixou de existir");
        }

        private static MapaInstalacoes MapaDasInstalacoes()
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{\n \"build\": \"b\",\n \"tipo_time\": \"0x4e9e6b8\",\n \"times\": 24,\n \"bloco\": 256,\n \"alvo\": 360,\n \"clube_do_time\": 48,\n \"reputacao\": 168,\n \"no_bloco\": {\n  \"Treino\": 288,\n  \"Base\": 299,\n  \"Jovens\": 300,\n  \"Recrutamento\": 301\n },\n \"nas_financas\": {\n  \"Comercial\": 2221\n },\n \"copias\": {\n  \"Jovens\": 2218,\n  \"Recrutamento\": 2219\n }\n}\n");
            MapaInstalacoes m = MapaInstalacoes.Carregar(arquivo);
            File.Delete(arquivo);
            return m;
        }

        // Pendura no clube falso a lista de times, o time principal e o bloco das instalacoes. Devolve o endereco do time.
        private static long PorInstalacoes(MapaInstalacoes m, ulong clube, ulong financas)
        {
            long c = (long)clube, f = (long)financas, b = (Marshal.AllocHGlobal(2048).ToInt64() + 15) & ~15L;
            for (int i = 0; i < 2000; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            long time = b + 64, bloco = b + 1024;
            Marshal.WriteInt64(new IntPtr(b), time);
            Marshal.WriteInt64(new IntPtr(c + m.Times), b);
            Marshal.WriteInt64(new IntPtr(c + m.Bloco), bloco);
            Marshal.WriteInt16(new IntPtr(c + m.Alvo), 8000);
            Marshal.WriteInt64(new IntPtr(time), (long)(BaseFalsa + m.TipoTime));
            Marshal.WriteInt64(new IntPtr(time + m.ClubeDoTime), c);
            Marshal.WriteInt16(new IntPtr(time + m.Reputacao), 7395);
            foreach (int p in m.NoBloco.Values) Marshal.WriteByte(new IntPtr(bloco + p), 14);
            foreach (int p in m.Copias.Values) Marshal.WriteByte(new IntPtr(f + p), 13); // a copia pode estar um ponto atras
            foreach (int p in m.NasFinancas.Values) Marshal.WriteByte(new IntPtr(f + p), 11);
            return time;
        }

        private static void TestarInstalacoes(MapaInstalacoes m, Memoria mem, ulong clube, ulong f, long time)
        {
            const uint Uid = 900000319;
            ulong bloco = (ulong)Marshal.ReadInt64(new IntPtr((long)clube + m.Bloco));
            Ok(MapaInstalacoes.Palavra(18) == 19 && MapaInstalacoes.Palavra(19) == 19 && MapaInstalacoes.Palavra(2) == 11 && MapaInstalacoes.Palavra(20) == 20, "a palavra que o jogo mostra");
            Dictionary<string, int> v = mem.LerInstalacoes(Uid, clube);
            Ok(v != null && v.Count == 7 && v["Reputacao"] == 7395 && v["Alvo"] == 8000 && v["Treino"] == 14 && v["Comercial"] == 11, "le reputacao e instalacoes");
            Ok(mem.LerInstalacoes(900000320, clube) == null, "instalacoes: recusa uid de outro clube");
            var antesTime = new byte[900]; var antesBloco = new byte[400]; var antesF = new byte[2300];
            Marshal.Copy(new IntPtr(time), antesTime, 0, 900); Marshal.Copy(new IntPtr((long)bloco), antesBloco, 0, 400); Marshal.Copy(new IntPtr((long)f), antesF, 0, 2300);
            var ruim = Uma("Treino", 14, 20); ruim.AddRange(Uma("Reputacao", 7395, 10001));
            Ok(mem.GravarInstalacoes(Uid, clube, ruim) != null && Byte(bloco, 288) == 14, "instalacoes: um valor invalido, nao grava nenhum");
            var tudo = Uma("Reputacao", 7395, 9000);
            foreach (string c in m.NoBloco.Keys) tudo.AddRange(Uma(c, 14, 20));
            tudo.AddRange(Uma("Comercial", 11, 20));
            Ok(mem.GravarInstalacoes(Uid, clube, tudo) == null, "grava reputacao e instalacoes");
            v = mem.LerInstalacoes(Uid, clube);
            Ok(v["Reputacao"] == 9000 && v["Base"] == 20 && v["Comercial"] == 20 && Byte(f, 2218) == 20 && Byte(f, 2219) == 20, "as copias acompanham");
            int mudou = 0;
            for (int i = 0; i < 900; i++) if (antesTime[i] != Marshal.ReadByte(new IntPtr(time + i))) mudou++;
            for (int i = 0; i < 400; i++) if (antesBloco[i] != Marshal.ReadByte(new IntPtr((long)bloco + i))) mudou++;
            for (int i = 0; i < 2300; i++) if (antesF[i] != Marshal.ReadByte(new IntPtr((long)f + i))) mudou++;
            Ok(mudou == 2 + 4 + 3, "nada mais mudou nas instalacoes");
            Ok(mem.GravarInstalacoes(Uid, clube, tudo) != null && mem.GravarInstalacoes(Uid, clube, Uma("Base", 20, 21)) != null, "instalacoes: recusa valor velho e acima de 20");
            Marshal.WriteInt64(new IntPtr(time + m.ClubeDoTime), 0);
            Ok(mem.LerInstalacoes(Uid, clube) == null, "percebe time que nao e do clube");
        }

        private static int Curto(ulong onde, int p) { return Marshal.ReadInt16(new IntPtr((long)onde + p)); }

        private static List<Mudanca> Hab(int ca, int novoCa, int pa, int novoPa)
        {
            return new List<Mudanca> {
                new Mudanca { Atributo = "CA", Antes = ca, Depois = novoCa },
                new Mudanca { Atributo = "PA", Antes = pa, Depois = novoPa } };
        }

        private static byte Byte(ulong onde, int p) { return Marshal.ReadByte(new IntPtr((long)onde + p)); }

        // Mapa de extras de mentira: testa a leitura do arquivo sem depender do mapa aprovado.
        private static bool Juntar(Mapa m, string build)
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{ \"build\": \"" + build + "\", \"pes\": { \"PeEsquerdo\": -285 }, \"ocultos\": { \"Consistency\": -265 }, \"personalidade\": { \"Loyalty\": 90 }, \"posicoes\": { \"PosST\": -312, \"PosDC\": -321 }, \"goleiro\": { \"Reflexes\": -288 }, \"medidas\": { \"Altura\": -102, \"Condicao\": -56, \"Cansaco\": -58 }, \"moral\": { \"Moral\": -40 }, \"lesao\": { \"Ponteiro\": -412, \"Inicio\": 32, \"Dias\": 40 }, \"contrato\": { \"tipo\": \"0x4cb6e48\", \"Ponteiro\": 156, \"Salario\": 32, \"InicioDia\": 68, \"InicioAno\": 70, \"FimDia\": 72, \"FimAno\": 74 } }");
            bool r = m.JuntarExtras(arquivo);
            File.Delete(arquivo);
            return r;
        }

        private static void TestarExtras(Mapa m, Memoria mem, ulong a)
        {
            const uint Uid = 2000000001;
            var antes = new byte[700];
            Marshal.Copy(new IntPtr((long)a - 500), antes, 0, 700);
            var tres = Uma("PosDC", 10, 20);
            tres.AddRange(Uma("Loyalty", 10, 1));
            tres.AddRange(Uma("Consistency", 10, 100));
            Ok(mem.Gravar(Uid, a, tres) == null && Byte(a, -321) == 20 && Byte(a, 90) == 1 && Byte(a, -265) == 100, "grava posicao, personalidade e oculto");
            int mudou = 0;
            for (int i = 0; i < 700; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)a - 500 + i))) mudou++;
            Ok(mudou == 3, "extras nao mexem em mais nada");
            var fisico = Uma("Altura", 0, 205);
            fisico.AddRange(Uma("Condicao", 0, 9500));
            fisico.AddRange(Uma("Cansaco", 0, -300));
            Ok(mem.Gravar(Uid, a, fisico) == null && Byte(a, -102) == 205 && Byte(a, -101) == 0 && Curto(a, -56) == 9500 && Curto(a, -58) == -300, "grava altura, condicao e cansaco negativo");
            Ok(mem.LerAtributos(a)["Altura"] == 205 && mem.LerAtributos(a)["Cansaco"] == -300, "le altura e cansaco");
            Ok(mem.Gravar(Uid, a, Uma("Altura", 205, 211)) != null && mem.Gravar(Uid, a, Uma("Altura", 205, 149)) != null && mem.Gravar(Uid, a, Uma("Condicao", 9500, 10001)) != null, "recusa medida fora da faixa");
            Ok(mem.Gravar(Uid, a, Uma("PosST", 10, 21)) != null && Byte(a, -312) == 10, "recusa posicao acima de 20");
            Ok(mem.Gravar(Uid, a, Uma("Loyalty", 1, 21)) != null, "recusa personalidade acima de 20");
            Ok(mem.Gravar(Uid, a, Uma("PosST", 10, 0)) != null, "recusa posicao abaixo de 1");
            Ok(mem.Gravar(Uid, a, Uma("Moral", 10, 20)) == null && Byte(a, -40) == 20 && mem.Gravar(Uid, a, Uma("Moral", 20, 21)) != null, "grava a moral ate 20");
            Ok(mem.Gravar(Uid, a, Uma("PeEsquerdo", 10, 100)) == null && Byte(a, -285) == 100, "grava o pe esquerdo");
            Ok(Memoria.PePreferido(100, 37) == 0 && Memoria.PePreferido(100, 38) == 1 && Memoria.PePreferido(37, 100) == 2 &&
               Memoria.PePreferido(85, 100) == 3 && Memoria.PePreferido(90, 100) == 4 && Memoria.PePreferido(100, 90) == 4, "pe preferido como o jogo mostra");
            Ok(Memoria.NivelPe(20) == 0 && Memoria.NivelPe(37) == 0 && Memoria.NivelPe(38) == 1 && Memoria.NivelPe(50) == 1 &&
               Memoria.NivelPe(75) == 2 && Memoria.NivelPe(87) == 2 && Memoria.NivelPe(88) == 3 && Memoria.NivelPe(100) == 3, "niveis do pe");
            Ok(Memoria.PePreferido(Memoria.Bruto(4), 100) == 2 && Memoria.PePreferido(Memoria.Bruto(10), 100) == 3 &&
               Memoria.PePreferido(Memoria.Bruto(15), 100) == 3 && Memoria.PePreferido(Memoria.Bruto(20), 100) == 4, "cada nivel da o pe preferido certo");
        }

        private static bool JuntarCarac(Mapa m, string build)
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{\n \"build\": \"" + build + "\",\n \"lugar\": 180,\n \"nomes\": {\n  \"0\": \"Corre com a Bola pela Esquerda\",\n  \"9\": \"Remata com Força\",\n  \"60\": \"Conduz a bola\"\n }\n}\n");
            bool r = m.JuntarCaracteristicas(arquivo);
            File.Delete(arquivo);
            return r;
        }

        private static void TestarCaracteristicas(Mapa m, Memoria mem, ulong a)
        {
            const uint Uid = 2000000001;
            Marshal.WriteInt64(new IntPtr((long)a + 180), 1L << 9 | 1L << 49 | 1L << 60);
            Dictionary<string, int> v = mem.LerAtributos(a);
            Func<string, int> valor = delegate(string c) { return v[c]; };
            Ok(m.Caracteristicas.Count == 3 && m.Caracteristicas[9] == "Remata com Força" && m.Chaves.Count == 8 && Mapa.CampoDoBit(63) == "Carac7", "le os nomes das caracteristicas");
            Ok(Mapa.Ligada(valor, 9) && Mapa.Ligada(valor, 60) && !Mapa.Ligada(valor, 0) && !Mapa.Ligada(valor, 8) && !Mapa.Ligada(valor, 10), "sabe quais estao ligadas");
            var antes = new byte[700];
            Marshal.Copy(new IntPtr((long)a - 500), antes, 0, 700);
            var duas = Uma("Carac0", 0, 1);
            duas.AddRange(Uma("Carac7", v["Carac7"], v["Carac7"] ^ 1 << 4));
            Ok(mem.Gravar(Uid, a, duas) == null && Marshal.ReadInt64(new IntPtr((long)a + 180)) == (1L | 1L << 9 | 1L << 49), "poe uma, tira outra e nao mexe nas ocultas");
            int mudou = 0;
            for (int i = 0; i < 700; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)a - 500 + i))) mudou++;
            Ok(mudou == 2, "caracteristicas nao mexem em mais nada");
            Ok(mem.Gravar(Uid, a, Uma("Carac0", 1, 256)) != null && mem.Gravar(Uid, a, Uma("Carac0", 0, 2)) != null && mem.Gravar(Uid, a, Uma("Carac0", 1, 0)) == null, "recusa valor fora da faixa ou velho; aceita zerar");
        }

        private static bool JuntarVeteranos(Mapa m, string build)
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{\n \"build\": \"" + build + "\",\n \"tipo_veterano\": \"0x5142d78\",\n \"recuo\": 248\n}\n");
            bool r = m.JuntarVeteranos(arquivo);
            File.Delete(arquivo);
            return r;
        }

        private static void TestarVeterano(Mapa m, Memoria mem, ulong v)
        {
            const uint Uid = 2000000005;
            Ok(mem.Onde(Uid) == v && mem.AindaEh(Uid, v) && !mem.AindaEh(2000000006, v), "acha o veterano");
            Marshal.WriteInt16(new IntPtr((long)v - 50), 77); Marshal.WriteInt16(new IntPtr((long)v - 48), 88); // CA e PA de comissao
            Dictionary<string, int> l = mem.LerAtributos(v);
            Ok(l != null && l["Finishing"] == 70 && l["CA"] == 100 && l["PA"] == 150 && l["PosDC"] == 10 && l["Loyalty"] == 10, "le os atributos no lugar recuado e a personalidade no lugar de sempre");
            var antes = new byte[1000];
            Marshal.Copy(new IntPtr((long)v - 700), antes, 0, 1000);
            var seis = Uma("Finishing", 70, 95);
            seis.AddRange(Hab(100, 180, 150, 190));
            seis.AddRange(Uma("Altura", 0, 190));
            seis.AddRange(Uma("PosDC", 10, 20));
            seis.AddRange(Uma("Loyalty", 10, 3));
            seis.AddRange(Uma("Carac1", 0, 2));
            Ok(mem.Gravar(Uid, v, seis) == null && Byte(v, m.Atributos["Finishing"] - 248) == 95 && Curto(v, -48 - 248) == 180 && Curto(v, -46 - 248) == 190 && Byte(v, -102 - 248) == 190 &&
               Byte(v, -321 - 248) == 20 && Byte(v, 90) == 3 && Byte(v, 181) == 2, "grava o veterano no lugar certo");
            int mudou = 0;
            for (int i = 0; i < 1000; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)v - 700 + i))) mudou++;
            Ok(mudou == 7 && Curto(v, -50) == 77 && Curto(v, -48) == 88, "nada mais mudou no veterano, nem o CA de comissao");
            IntPtr c = Marshal.AllocHGlobal(256);
            for (int i = 0; i < 256; i++) Marshal.WriteByte(c, i, 0);
            long b = c.ToInt64();
            Marshal.WriteInt64(new IntPtr((long)v - 412 - 248), b);
            Marshal.WriteInt64(c, b + 32); Marshal.WriteInt64(c, 8, b + 40); Marshal.WriteInt64(c, 16, b + 40); Marshal.WriteInt64(c, 32, b + 64);
            Marshal.WriteInt16(c, 96, 40); Marshal.WriteInt16(c, 98, 2027); Marshal.WriteInt16(c, 104, 30); Marshal.WriteInt16(c, 106, 20);
            Ok(mem.LerLesoes(Uid, v)["Lesao0"] == (30 | 20 << 16), "acha a lesao do veterano");
        }

        private static void TestarLesao(Memoria mem, ulong a)
        {
            const uint Uid = 2000000001;
            Ok(mem.LerLesoes(Uid, a).Count == 0, "sem lista: sadio");
            IntPtr l = Marshal.AllocHGlobal(256);
            for (int i = 0; i < 256; i++) Marshal.WriteByte(l, i, 0);
            long b = l.ToInt64();
            Marshal.WriteInt64(l, b + 32); Marshal.WriteInt64(l, 8, b + 32); Marshal.WriteInt64(l, 16, b + 40);
            Marshal.WriteInt64(new IntPtr((long)a - 412), b);
            Ok(mem.LerLesoes(Uid, a).Count == 0 && mem.GravarLesoes(Uid, a, Uma("Lesao0", 5, 5 | 1 << 16)) != null, "lista vazia: sadio, e nada para gravar");
            Marshal.WriteInt64(l, 8, b + 40);
            Marshal.WriteInt64(l, 32, b + 64);
            Marshal.WriteInt16(l, 96, -31676); Marshal.WriteInt16(l, 98, 2027);
            Marshal.WriteInt16(l, 104, 270); Marshal.WriteInt16(l, 106, 240);
            const int Longa = 270 | 240 << 16;
            Ok(mem.LerLesoes(Uid, a)["Lesao0"] == Longa, "le a duracao da lesao");
            var antes = new byte[256];
            Marshal.Copy(l, antes, 0, 256);
            Ok(mem.InicioDasLesoes(Uid, a)["Lesao0"] == new DateTime(2027, 3, 9), "le o dia da lesao");
            int curada = Memoria.DuracaoCurada(Longa, 200);
            Ok(curada == (203 | 201 << 16) && Memoria.DuracaoCurada(Longa, 250) == (253 | 240 << 16), "a cura antecipa os dois prazos e nunca aumenta um deles");
            Ok(Memoria.PrecisaCurar(Longa, 200) && Memoria.PrecisaCurar(Longa, 250) && !Memoria.PrecisaCurar(Longa, 267) && !Memoria.PrecisaCurar(curada, 200) && !Memoria.PrecisaCurar(curada, 230), "sabe quem ainda precisa de cura");
            Ok(mem.GravarLesoes(Uid, a, Uma("Lesao0", Longa, curada)) == null && Marshal.ReadInt16(l, 104) == 203 && Marshal.ReadInt16(l, 106) == 201, "grava a cura");
            bool so = true;
            for (int i = 0; i < 256; i++) so &= (i >= 104 && i < 108) || antes[i] == Marshal.ReadByte(l, i);
            Ok(so, "nada mais mudou na lesao");
            Ok(mem.GravarLesoes(Uid, a, Uma("Lesao0", Longa, curada)) != null && mem.GravarLesoes(Uid, a, Uma("Lesao0", curada, 5 << 16)) != null, "recusa duracao velha ou absurda");
            Marshal.WriteInt64(l, 8, b + 4000);
            Ok(mem.LerLesoes(Uid, a) == null, "recusa lista absurda");
            Marshal.WriteInt64(new IntPtr((long)a - 412), 0);
        }

        private static void TestarContrato(Mapa m, Memoria mem, ulong a)
        {
            const uint Uid = 2000000001;
            Ok(mem.LerContrato(Uid, a) == null, "jogador sem contrato");
            IntPtr c = Marshal.AllocHGlobal(256);
            for (int i = 0; i < 256; i++) Marshal.WriteByte(c, i, 0);
            Marshal.WriteInt64(c, (long)(BaseFalsa + m.TipoContrato));
            Marshal.WriteInt32(c, 32, 16397);
            Marshal.WriteInt16(c, 68, 6); Marshal.WriteInt16(c, 70, 2023);
            Marshal.WriteInt16(c, 72, 365); Marshal.WriteInt16(c, 74, 2027);
            Marshal.WriteInt64(new IntPtr((long)a + 156), c.ToInt64());
            Dictionary<string, int> v = mem.LerContrato(Uid, a);
            Ok(v != null && v["Salario"] == 16397 && v["FimDia"] == 365 && v["FimAno"] == 2027, "le o contrato");
            var antes = new byte[256];
            Marshal.Copy(c, antes, 0, 256);
            var duas = Uma("Salario", 16397, 50000);
            duas.AddRange(Uma("FimAno", 2027, 2031));
            Ok(mem.GravarContrato(Uid, a, duas) == null && mem.LerContrato(Uid, a)["Salario"] == 50000 && mem.LerContrato(Uid, a)["FimAno"] == 2031, "grava salario e fim");
            bool so = true;
            for (int i = 0; i < 256; i++) so &= (i >= 32 && i < 36) || i == 74 || i == 75 || antes[i] == Marshal.ReadByte(c, i);
            Ok(so, "nada mais mudou no contrato");
            Ok(mem.GravarContrato(Uid, a, duas) != null && mem.GravarContrato(Uid, a, Uma("FimAno", 2031, 2039)) != null && mem.GravarContrato(Uid, a, Uma("Salario", 50000, -1)) != null &&
               mem.GravarContrato(Uid, a, Uma("FimDia", 365, 367)) != null && mem.GravarContrato(Uid, a, Uma("InicioAno", 2023, 2024)) != null && mem.GravarContrato(2000000009, a, Uma("Salario", 50000, 1)) != null, "recusa contrato com valor velho, faixa, campo ou uid errado");
            Ok(Memoria.Idade(2008, 151, new DateTime(2027, 5, 29)) == 18 && Memoria.Idade(2008, 151, new DateTime(2027, 5, 30)) == 19 && Memoria.Idade(2007, 365, new DateTime(2027, 1, 1)) == 19, "idade em anos completos, com ano bissexto");
            Ok(Memoria.DiaEmOutroAno(365, 2027, 2028) == 366 && Memoria.DiaEmOutroAno(366, 2028, 2029) == 365 && Memoria.DiaEmOutroAno(181, 2027, 2028) == 182 &&
               Memoria.DiaEmOutroAno(60, 2028, 2029) == 59 && Memoria.DiaEmOutroAno(31, 2027, 2028) == 31, "mesmo dia em outro ano, com bissexto");
            Marshal.WriteInt64(c, 0);
            Ok(mem.LerContrato(Uid, a) == null, "percebe contrato que deixou de existir");
        }

        // O contrato com premio de lealdade, camisa, tempo de jogo e listas de 3 itens (cabe mais um), de 4 (cheia) e vazia.
        private static void TestarDetalhes(Mapa m, Memoria mem, ulong a)
        {
            const uint Uid = 2000000001;
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{ \"build\": \"b\", \"campos\": { \"Lealdade\": 56, \"EntrouDia\": 76, \"EntrouAno\": 78, \"Tempo\": 84, \"TempoAntes\": 85, \"Felicidade\": 90, \"Satisfacao\": 92, \"Camisa\": 93, \"TempoFuturo\": 184, \"AnoDoFuturo\": 188 }, \"lista\": 104, \"vaga\": true, \"itens\": [ \"0|dinheiro|MinimumFeeReleaseClauseValue||Rescisão\", \"3|porcento|YearlyWageIncrease||Aumento\", \"30|fixo|||Lesão\" ], \"tempos\": [ \"1|24|Estrela\", \"15|21|Goleiro Titular\" ] }");
            MapaContrato mapa = MapaContrato.Carregar(arquivo);
            File.Delete(arquivo);
            Ok(mapa.Itens.Count == 3 && mapa.Itens[3].Forma == "porcento" && mapa.Itens[30].Fixo && mapa.Itens[0].Vence && !mapa.Itens[3].Vence && mapa.Ordem.Count == 2 && mapa.Tempos[15] == "Goleiro Titular" && mapa.Vaga && mapa.Lista == 104, "le o mapa do contrato");
            Ok(mapa.Itens[0].Aceita(1000, 65535) && mapa.Itens[0].Aceita(1000, 400) && !mapa.Itens[0].Aceita(0, 65535) && mapa.Itens[3].Aceita(-1, 15) && !mapa.Itens[3].Aceita(-1, 101) && !mapa.Itens[3].Aceita(5, 15) && !mapa.Itens[30].Aceita(-1, 65535), "o que cada tipo aceita");
            long c = Bloco(256), lista = Bloco(48), antigo = L((long)a + 156);
            P(c, (long)(BaseFalsa + m.TipoContrato));
            P(lista + 32, 0x5AFE);
            P((long)a + 156, c);
            Ok(mem.LerDetalhes(Uid, a) == null, "sem o mapa, sem detalhes");
            mem.Detalhes = mapa;
            Marshal.WriteInt32(new IntPtr(c), 56, 2735);
            Marshal.WriteInt16(new IntPtr(c), 76, (short)(2 | 0x4000)); Marshal.WriteInt16(new IntPtr(c), 78, 2034);
            Marshal.WriteByte(new IntPtr(c), 84, 1); Marshal.WriteByte(new IntPtr(c), 90, 100); Marshal.WriteByte(new IntPtr(c), 92, 0xCE); Marshal.WriteByte(new IntPtr(c), 93, 47);
            Marshal.WriteByte(new IntPtr(c), 185, 7); Marshal.WriteInt32(new IntPtr(c), 188, 2036);
            Dictionary<string, int> v = mem.LerDetalhes(Uid, a);
            Ok(v != null && v["Itens"] == 0 && v["Lugares"] == 0 && v["Lealdade"] == 2735 && v["EntrouDia"] == 2 && v["EntrouAno"] == 2034 && v["Tempo"] == 1 && v["Felicidade"] == 100 && v["Satisfacao"] == -50 && v["Camisa"] == 47 && v["Futuro0"] == 0 && v["Futuro1"] == 7 && v["AnoDoFuturo"] == 2036, "le os detalhes, com a lista vazia");
            Ok(mem.GravarDetalhes(Uid, a, Uma("Itens", 0, 1)) != null, "lista vazia nao aceita item");
            Action<int, int, int, int> item = delegate(int i, int valor, int extra, int tipo) { Marshal.WriteInt32(new IntPtr(lista + i * 8), valor); Marshal.WriteInt16(new IntPtr(lista + i * 8 + 4), unchecked((short)extra)); Marshal.WriteInt16(new IntPtr(lista + i * 8 + 6), (short)tipo); };
            item(0, 5898, 65535, 32); item(1, -1, 15, 3); item(2, 395641536, 65535, 0);
            P(c + 104, lista); P(c + 112, lista + 24); P(c + 120, lista + 24);
            v = mem.LerDetalhes(Uid, a);
            Ok(v["Itens"] == 3 && v["Lugares"] == 4 && v["Item1Valor"] == -1 && v["Item1Extra"] == 15 && v["Item1Tipo"] == 3 && v["Item2Valor"] == 395641536 && v["Item2Extra"] == 65535, "le os bonus e as clausulas");
            var antes = new byte[256];
            Marshal.Copy(new IntPtr(c), antes, 0, 256);
            var mais = Uma("Itens", 3, 4);
            mais.AddRange(Uma("Item3Tipo", 0, 33)); mais.AddRange(Uma("Item3Valor", 0, 700)); mais.AddRange(Uma("Item3Extra", 0, 65535));
            mais.AddRange(Uma("Camisa", 47, 10)); mais.AddRange(Uma("Satisfacao", -50, 90)); mais.AddRange(Uma("Futuro0", 0, 1)); mais.AddRange(Uma("Lealdade", 2735, 3000));
            Ok(mem.GravarDetalhes(Uid, a, mais) == null, "acrescenta no lugar vago e muda os outros campos");
            v = mem.LerDetalhes(Uid, a);
            Ok(v["Itens"] == 4 && v["Lugares"] == 4 && v["Item3Valor"] == 700 && v["Item3Tipo"] == 33 && v["Camisa"] == 10 && v["Satisfacao"] == 90 && v["Futuro0"] == 1 && v["Futuro1"] == 7 && v["Lealdade"] == 3000 && L(c + 112) == lista + 32 && L(c + 120) == lista + 32 && L(lista + 32) == 0x5AFE, "e nada passa do fim do bloco");
            bool so = true;
            for (int i = 0; i < 256; i++) so &= (i >= 56 && i < 60) || i == 92 || i == 93 || (i >= 112 && i < 128) || i == 184 || antes[i] == Marshal.ReadByte(new IntPtr(c), i);
            Ok(so, "nada mais mudou no contrato, nem os vizinhos");
            Ok(mem.GravarDetalhes(Uid, a, Uma("Itens", 4, 5)) != null && mem.GravarDetalhes(Uid, a, Uma("Itens", 4, 0)) != null && mem.GravarDetalhes(Uid, a, Uma("Item4Valor", 0, 5)) != null && mem.GravarDetalhes(Uid, a, Uma("Camisa", 47, 11)) != null &&
               mem.GravarDetalhes(Uid, a, Uma("Felicidade", 100, 101)) != null && mem.GravarDetalhes(Uid, a, Uma("EntrouAno", 2034, 2033)) != null && mem.GravarDetalhes(2000000009, a, Uma("Camisa", 10, 11)) != null, "recusa lugar que nao existe, valor velho, faixa, campo e uid errados");
            // Tira o primeiro: os outros descem um lugar, e o espaco continua o mesmo.
            var menos = Uma("Item0Tipo", 32, 3);
            menos.AddRange(Uma("Item0Valor", 5898, -1)); menos.AddRange(Uma("Item0Extra", 65535, 15)); menos.AddRange(Uma("Itens", 4, 3));
            Ok(mem.GravarDetalhes(Uid, a, menos) == null && mem.LerDetalhes(Uid, a)["Itens"] == 3 && mem.LerDetalhes(Uid, a)["Lugares"] == 4 && L(c + 120) == lista + 32, "tira um item e guarda o lugar");
            P(c + 112, lista + 4);
            Ok(mem.LerDetalhes(Uid, a) == null, "recusa lista torta");
            P(c + 112, lista + 24); P(c + 104, 0);
            Ok(mem.LerDetalhes(Uid, a) == null, "recusa lista pela metade");
            P((long)a + 156, antigo);
        }

        private static MapaMercado MapaDoMercado()
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{ \"build\": \"b\", \"sexo\": 13, \"bit_mulher\": 4, \"valor\": -96, \"preco\": -92, \"fora_de_venda\": 300000000, \"contrato\": { \"Situacao\": 87, \"Lista\": 80, \"MotivoLista\": 88, \"MotivoEmprestimo\": 89, \"DataInicio\": 68 }, \"titulos\": 128, \"tamanho_do_titulo\": 32, \"valor_no_titulo\": 24, \"trofeus\": 152, \"tamanho_do_trofeu\": 16, \"valor_no_trofeu\": 8 }");
            MapaMercado m = MapaMercado.Carregar(arquivo);
            File.Delete(arquivo);
            return m;
        }

        // Dois titulos no contrato e um trofeu fora dele. vet: o valor e o preco dele ficam mais atras.
        private static void TestarMercado(Mapa m, Memoria mem, ulong a, ulong vet)
        {
            const uint Uid = 2000000001, UidVet = 2000000005;
            Ok(mem.LerMercado(Uid, a) == null && mem.LerValor(Uid, a) == null, "sem o mapa, sem mercado");
            mem.Mercado = MapaDoMercado();
            long c = Bloco(256), titulos = Bloco(80), caixa = Bloco(32), trofeus = Bloco(16), antigo = L((long)a + 156);
            P(c, (long)(BaseFalsa + m.TipoContrato));
            Marshal.WriteInt32(new IntPtr((long)a - 96), 7200000); Marshal.WriteInt32(new IntPtr((long)a - 92), -1);
            Ok(mem.LerValor(Uid, a) == 7200000 && mem.LerValor(2000000009, a) == null, "le o valor de mercado");
            Marshal.WriteInt32(new IntPtr((long)vet - 96 - m.Recuo), 300000000);
            Ok(mem.LerValor(UidVet, vet) == 300000000, "o valor do veterano fica mais atras");
            Ok(mem.LerMercado(Uid, a) == null, "sem contrato, sem situacao");
            P((long)a + 156, c);
            Marshal.WriteByte(new IntPtr(c + 87), 128);
            Marshal.WriteInt32(new IntPtr(c + 80), MapaMercado.SemData); Marshal.WriteInt32(new IntPtr(c + 68), MapaMercado.Data(12 | 0x4000, 2025));
            Dictionary<string, int> v = mem.LerMercado(Uid, a);
            Ok(v != null && v["Situacao"] == 128 && v["Lista"] == MapaMercado.SemData && MapaMercado.Dia(v["DataInicio"]) == new DateTime(2025, 1, 12) && v["Preco"] == -1 && !v.ContainsKey("Premio0"), "le a situacao, sem premios");
            P(c + 128, titulos); P(c + 136, titulos + 64); P(c + 144, titulos + 64);
            Marshal.WriteInt32(new IntPtr(titulos + 24), 900000); Marshal.WriteInt32(new IntPtr(titulos + 56), 800000);
            P(c + 152, caixa); P(caixa, trofeus); P(caixa + 8, trofeus + 16); P(caixa + 16, trofeus + 16);
            Marshal.WriteInt32(new IntPtr(trofeus + 8), 700);
            v = mem.LerMercado(Uid, a);
            Ok(v["Premio0"] == 900000 && v["Premio1"] == 800000 && v["Premio2"] == 700 && !v.ContainsKey("Premio3"), "le os premios: os titulos e depois os trofeus");
            var antes = new byte[256];
            Marshal.Copy(new IntPtr(c), antes, 0, 256);
            int hoje = MapaMercado.Data(164, 2027), comeco = MapaMercado.Data(12 | 0x4000, 2025);
            var varias = Uma("Situacao", 128, 129);
            varias.AddRange(Uma("Lista", MapaMercado.SemData, hoje)); varias.AddRange(Uma("MotivoLista", 0, 2)); varias.AddRange(Uma("Preco", -1, 90000000)); varias.AddRange(Uma("Premio1", 800000, 5)); varias.AddRange(Uma("Premio2", 700, 1000)); varias.AddRange(Uma("DataInicio", comeco, MapaMercado.Data(40, 2024)));
            Ok(mem.GravarMercado(Uid, a, varias) == null, "grava situacao, preco, premios e comeco");
            v = mem.LerMercado(Uid, a);
            Ok(v["Situacao"] == 129 && v["Lista"] == hoje && v["MotivoLista"] == 2 && v["Premio0"] == 900000 && v["Premio1"] == 5 && v["Premio2"] == 1000 && Marshal.ReadInt32(new IntPtr((long)a - 92)) == 90000000 && Marshal.ReadInt32(new IntPtr((long)a - 96)) == 7200000, "e o resto fica igual");
            bool so = true;
            for (int i = 0; i < 256; i++) so &= (i >= 68 && i < 72) || (i >= 80 && i < 84) || i == 87 || i == 88 || antes[i] == Marshal.ReadByte(new IntPtr(c), i);
            Ok(so, "nada mais mudou no contrato com o mercado");
            Ok(mem.GravarMercado(Uid, a, Uma("Situacao", 128, 0)) != null && mem.GravarMercado(Uid, a, Uma("Premio3", 0, 5)) != null && mem.GravarMercado(Uid, a, Uma("Preco", 90000000, -2)) != null && mem.GravarMercado(Uid, a, Uma("DataInicio", MapaMercado.Data(40, 2024), 0)) != null &&
               mem.GravarMercado(Uid, a, Uma("Situacao", 129, 256)) != null && mem.GravarMercado(Uid, a, Uma("Valor", 7200000, 1)) != null && mem.GravarMercado(2000000009, a, Uma("Situacao", 129, 0)) != null, "recusa valor velho, premio que nao existe, faixa, campo e uid errados");
            P(c + 136, titulos + 40);
            Ok(mem.LerMercado(Uid, a) == null, "recusa lista de premios torta");
            P((long)a + 156, antigo);
            Marshal.WriteInt32(new IntPtr((long)a - 96), 0); Marshal.WriteInt32(new IntPtr((long)a - 92), 0); Marshal.WriteInt32(new IntPtr((long)vet - 96 - m.Recuo), 0);
            mem.Mercado = null;
        }

        private static MapaTransferencia MapaDaTransferencia()
        {
            string arquivo = Path.GetTempFileName();
            File.WriteAllText(arquivo, "{ \"build\": \"b\", \"tipo_time\": \"0x4e9e6b8\", \"itens\": [\"0x4ee6638\", \"0x5136fa8\"], \"objeto\": 648, \"time\": -344, \"contrato\": 168, \"emprestimo\": 176, \"jogador_no_contrato\": 8, \"time_no_contrato\": 16, \"outro_time_no_contrato\": 24, \"clube_do_time\": 48, \"lista\": 56, \"times\": 24 }");
            MapaTransferencia m = MapaTransferencia.Carregar(arquivo);
            File.Delete(arquivo);
            return m;
        }

        private static long Bloco(int n)
        {
            long b = (Marshal.AllocHGlobal(n + 16).ToInt64() + 15) & ~15L;
            for (int i = 0; i < n; i++) Marshal.WriteByte(new IntPtr(b + i), 0);
            return b;
        }

        private static void P(long onde, long valor) { Marshal.WriteInt64(new IntPtr(onde), valor); }
        private static long L(long onde) { return Marshal.ReadInt64(new IntPtr(onde)); }

        // Um time com a lista de jogadores (uids a partir de "de"), todos com contrato. E o principal do clube.
        private static long CriarTime(Mapa m, MapaTransferencia t, ulong clube, uint de, int quantos, int cabe, List<ulong> onde)
        {
            long time = Bloco(256), lista = Bloco(cabe * 8 + 8), times = Bloco(16);
            P(time, (long)(BaseFalsa + t.TipoTime));
            P(time + t.ClubeDoTime, (long)clube);
            P(time + t.Lista, lista); P(time + t.Lista + 8, lista + quantos * 8); P(time + t.Lista + 16, lista + cabe * 8);
            P(lista + cabe * 8, 0x5AFE);
            P(times, time);
            if (clube != 0) P((long)clube + t.Times, times);
            for (int i = 0; i < quantos; i++)
            {
                ulong a = Criar(m, de + (uint)i, 50);
                long o = (long)a - m.DistanciaDoTipo, contrato = Bloco(256);
                P(contrato, (long)(BaseFalsa + m.TipoContrato)); P(contrato + 8, o); P(contrato + 16, time); P(contrato + 24, time);
                P(o + t.Contrato, contrato); P(o + t.Time, time);
                P(o - t.Objeto, (long)(BaseFalsa + t.Itens[i % 7 == 6 ? 1 : 0]));
                P(lista + i * 8, o - t.Objeto);
                onde.Add(a);
            }
            return time;
        }

        private static List<long> Lista(MapaTransferencia t, long time)
        {
            var r = new List<long>();
            for (long p = L(time + t.Lista); p < L(time + t.Lista + 8); p += 8) r.Add(L(p));
            return r;
        }

        // Os garotos da fornada: o registro solto vale; o mesmo marcador dentro de um jogador comum, ou com valor impossivel, nao.
        private static long Garoto(MapaFornada f, long time, uint uid, long nome, long lugar)
        {
            long g = Bloco(f.Tamanho);
            for (int i = 8; i < f.FimDosAtributos; i++) Marshal.WriteByte(new IntPtr(g + i), (byte)(i == 8 ? 20 : 40));
            P(g, (long)(BaseFalsa + f.Tipo)); P(g + f.Time, time); P(g + f.Nacao, lugar); P(g + f.Primeiro, nome);
            Marshal.WriteInt16(new IntPtr(g + f.Nascimento), 70); Marshal.WriteInt16(new IntPtr(g + f.Nascimento + 2), 2021);
            Marshal.WriteByte(new IntPtr(g + f.Altura), 189); Marshal.WriteInt32(new IntPtr(g + f.Uid), (int)uid);
            Marshal.WriteInt16(new IntPtr(g + f.CA), 74); Marshal.WriteInt16(new IntPtr(g + f.PA), 156);
            return g;
        }

        private static void TestarFornada(Mapa m, MapaClube mc)
        {
            var f = new MapaFornada { Tipo = 0x4cf4508, Tamanho = 272, DoUid = 8 + 324, FimDosAtributos = 77, Nascimento = 240, Altura = 244, Uid = 248, CA = 254, PA = 256, Time = 112, Nacao = 176, Cidade = 192, Primeiro = 200, Sobrenome = 208, Conhecido = 216, NomeDoLugar = 24 };
            MapaTransferencia t = MapaDaTransferencia();
            ulong lixo, clube = CriarClube(mc, 910000009, 1, 1, 1, true, out lixo);
            long time = CriarTime(m, t, clube, 1970000000, 16, 16, new List<ulong>()), texto = Bloco(32), nome = Bloco(16), lugar = Bloco(64);
            byte[] ze = System.Text.Encoding.UTF8.GetBytes("José");
            Marshal.WriteInt32(new IntPtr(texto), ze.Length); Marshal.Copy(ze, 0, new IntPtr(texto + 4), ze.Length);
            P(nome, texto); P(lugar + f.NomeDoLugar, texto);
            Garoto(f, time, 2002000001, nome, lugar);
            Marshal.WriteInt16(new IntPtr(Garoto(f, time, 2002000002, nome, lugar) + f.CA), 157); // CA maior que o PA
            Marshal.WriteByte(new IntPtr(Garoto(f, time, 2002000003, nome, lugar) + 30), 101);
            Marshal.WriteInt16(new IntPtr(Garoto(f, time, 2002000004, nome, lugar) + f.Nascimento), 0);
            Garoto(f, lugar, 2002000005, nome, lugar); // o time nao e um time
            Garoto(f, time, 2002000006, 0, lugar); // sem nome
            Func<bool, List<Garoto>> ler = delegate(bool com)
            {
                var mem = new Memoria(m, mc, BaseFalsa, Process.GetCurrentProcess().Id);
                mem.ComTransferencia(t, BaseFalsa);
                if (com) { mem.Fornada = f; mem.TipoDaFornada = BaseFalsa + f.Tipo; }
                mem.Procurar();
                List<Garoto> r = mem.LerFornada();
                mem.Fechar();
                return r;
            };
            List<Garoto> g = ler(true);
            Ok(g.Count == 1 && g[0].Uid == 2002000001 && g[0].Nome == "José" && g[0].Nacao == "José" && g[0].Cidade == "" && g[0].CA == 74 && g[0].PA == 156 && g[0].Altura == 189 && g[0].NascDia == 70 && g[0].NascAno == 2021, "so o garoto com tudo no lugar");
            Ok(g.Count == 1 && g[0].Valores["PosDC"] == 40 && g[0].Valores["Finishing"] == 40 && g[0].Valores["Consistency"] == 40 && !g[0].Valores.ContainsKey("Loyalty"), "posicoes, atributos e ocultos dele, sem a personalidade");
            Ok(ler(false).Count == 0, "sem o mapa da fornada, ninguem");
        }

        private static void TestarTransferencia(Mapa m, MapaClube mc)
        {
            MapaTransferencia t = MapaDaTransferencia();
            ulong lixo, ca = CriarClube(mc, 910000001, 1, 1, 1, true, out lixo), cb = CriarClube(mc, 910000002, 1, 1, 1, true, out lixo), cc = CriarClube(mc, 910000003, 1, 1, 1, true, out lixo), cd = CriarClube(mc, 910000004, 1, 1, 1, true, out lixo);
            List<ulong> ja = new List<ulong>(), jb = new List<ulong>(), jc = new List<ulong>(), jd = new List<ulong>();
            long ta = CriarTime(m, t, ca, 1910000000, 20, 20, ja), tb = CriarTime(m, t, cb, 1920000000, 25, 26, jb), tc = CriarTime(m, t, cc, 1930000000, 18, 40, jc), td = CriarTime(m, t, cd, 1940000000, 16, 16, jd);
            // Dois contratos avulsos: uma renovacao com o clube atual e uma proposta de outro.
            for (int i = 8; i < 10; i++)
            {
                long avulso = Bloco(256);
                P(avulso, (long)(BaseFalsa + m.TipoContrato)); P(avulso + 8, (long)jb[i] - m.DistanciaDoTipo); P(avulso + 16, i == 8 ? tb : ta); P(avulso + 24, i == 8 ? tb : ta);
            }
            var mem = new Memoria(m, mc, BaseFalsa, Process.GetCurrentProcess().Id);
            uint clube;
            Ok(mem.PodeTransferir(1920000000, jb[0], out clube) != null, "sem o mapa, nao transfere");
            mem.ComTransferencia(t, BaseFalsa);
            mem.Procurar();
            Ok(mem.Erro == null && mem.QuantosComFolga == 2, "acha as listas com lugar sobrando");
            Ok(mem.PodeTransferir(1920000000, jb[0], out clube) == null && clube == 910000002, "sabe de que clube ele e");
            Ok(mem.PodeTransferir(1920000008, jb[8], out clube) != null, "recusa quem tem renovacao que ainda nao comecou");
            Ok(mem.PodeTransferir(1920000009, jb[9], out clube) == null, "proposta de outro clube nao impede");
            Ok(mem.Transferir(1920000000, jb[0], 910000002, cb) != null && mem.Transferir(1920000000, jb[0], 910000001, cb) != null, "recusa o mesmo clube e uid que nao e do clube");

            // Com lugar sobrando: a lista fica onde esta. De A (cheia) para B (cabe mais um).
            long o = (long)ja[3] - m.DistanciaDoTipo, contrato = L(o + t.Contrato), listaB = L(tb + t.Lista);
            Ok(mem.Transferir(1910000003, ja[3], 910000002, cb) == null, "transfere para lista com lugar");
            Ok(L(tb + t.Lista) == listaB && Lista(t, tb).Count == 26 && Lista(t, tb)[25] == o - t.Objeto && Lista(t, ta).Count == 19 && !Lista(t, ta).Contains(o - t.Objeto), "entrou em uma lista e saiu da outra");
            Ok(L(o + t.Time) == tb && L(contrato + 16) == tb && L(contrato + 24) == tb && mem.PodeTransferir(1910000003, ja[3], out clube) == null && clube == 910000002, "contrato e time atual acompanham");
            bool ordem = true;
            for (int i = 0, k = 0; i < 20; i++) if (i != 3) ordem &= Lista(t, ta)[k++] == (long)ja[i] - m.DistanciaDoTipo - t.Objeto;
            Ok(ordem, "os outros continuam na mesma ordem");

            // Agora B esta cheia: troca de lista com C, que cabe 40 e tem 18.
            long listaC = L(tc + t.Lista); listaB = L(tb + t.Lista);
            List<long> antesC = Lista(t, tc);
            Ok(mem.Transferir(1910000004, ja[4], 910000002, cb) == null, "transfere para lista cheia");
            List<long> depoisC = Lista(t, tc);
            bool igual = depoisC.Count == antesC.Count;
            for (int i = 0; igual && i < antesC.Count; i++) igual = antesC[i] == depoisC[i];
            Ok(igual && L(tc + t.Lista) == listaB && L(tc + t.Lista + 16) == listaB + 26 * 8, "quem cedeu a lista continua com os mesmos jogadores");
            Ok(L(tb + t.Lista) == listaC && L(tb + t.Lista + 16) == listaC + 40 * 8 && Lista(t, tb).Count == 27, "o destino ficou com a lista maior");
            Ok(L(listaB + 26 * 8) == 0x5AFE && L(listaC + 40 * 8) == 0x5AFE, "nada foi escrito depois do fim das listas");

            // Um veterano entra no elenco de B e vai para C: na lista, o objeto dele comeca mais atras.
            ulong vet = Criar(m, 1950000000, 50, true);
            long ov = (long)vet - m.DistanciaDoTipo, itemV = ov - t.Objeto - m.Recuo, ctV = Bloco(256), fimB = L(tb + t.Lista + 8);
            P(itemV, (long)(BaseFalsa + t.Itens[0])); P(ov + t.Contrato, ctV); P(ov + t.Time - m.Recuo, tb);
            P(ctV, (long)(BaseFalsa + m.TipoContrato)); P(ctV + 8, ov); P(ctV + 16, tb); P(ctV + 24, tb);
            P(fimB, itemV); P(tb + t.Lista + 8, fimB + 8);
            Ok(mem.Transferir(1950000000, vet, 910000003, cc) == null && Lista(t, tc).Contains(itemV) && !Lista(t, tb).Contains(itemV) && L(ov + t.Time - m.Recuo) == tc && L(ov + t.Time) == 0 && L(ctV + 16) == tc, "transfere o veterano");

            Ok(mem.Transferir(1940000000, jd[0], 910000001, ca) != null && Lista(t, td).Count == 16, "nao deixa o clube de origem sem time");
            P((long)jb[5] - m.DistanciaDoTipo + t.Emprestimo, 1);
            Ok(mem.PodeTransferir(1920000005, jb[5], out clube) != null, "recusa emprestado");
            P(L((long)jb[6] - m.DistanciaDoTipo + t.Contrato) + 24, ta);
            Ok(mem.PodeTransferir(1920000006, jb[6], out clube) != null, "recusa contrato que nao bate com o time");
            P((long)jb[7] - m.DistanciaDoTipo + t.Contrato, 0);
            Ok(mem.PodeTransferir(1920000007, jb[7], out clube) != null, "recusa quem esta sem clube");
            Ok(mem.Transferir(1920000009, jb[9], 910000001, ca) == null && Lista(t, ta).Count == 19, "transfere para o clube que ja tinha feito proposta");
            P(L(tb + t.Lista) + 8, 12345);
            Ok(mem.Transferir(1910000005, ja[5], 910000002, cb) != null && Lista(t, ta).Count == 19, "lista com coisa estranha: nao grava nada");
            mem.Fechar();
        }

        // A procura roda dentro do proprio jogo: ela nao pode achar as copias que ela mesma acabou de ler e tomar o jogador por repetido.
        private static void TestarCopias(Mapa m, MapaClube mc)
        {
            const int quantos = 6000;
            for (uint i = 0; i < quantos; i++) Criar(m, 1800000000 + i, 50);
            string sumiram = "";
            for (int vez = 0; vez < 8; vez++)
            {
                var mem = new Memoria(m, mc, BaseFalsa, Process.GetCurrentProcess().Id);
                mem.Procurar();
                int faltam = 0;
                for (uint i = 0; i < quantos; i++) if (mem.Onde(1800000000 + i) == 0) faltam++;
                sumiram += (vez > 0 ? " " : "") + faltam;
                mem.Fechar();
            }
            Ok(sumiram == "0 0 0 0 0 0 0 0", "nenhum jogador some em 8 procuras seguidas (" + sumiram + ")");
        }

        private static int Main(string[] args)
        {
            Mapa m = Mapa.Carregar(args[0]);
            Ok(!Juntar(m, "outra") && m.Extras.Count == 0, "ignora extras de outra versao do FM");
            Ok(Juntar(m, m.Build) && m.Extras.Count == 7 && m.Teto("Moral") == 20 && m.Teto("Reflexes") == 100 && m.Teto("PeEsquerdo") == 100 && m.Teto("PosST") == 20 && m.Teto("Loyalty") == 20 && m.Teto("Consistency") == 100 && m.Teto("PA") == 200, "le os extras e o teto de cada um");
            Ok(!JuntarCarac(m, "outra") && m.Chaves.Count == 0 && JuntarCarac(m, m.Build), "ignora caracteristicas de outra versao do FM");
            Ok(!JuntarVeteranos(m, "outra") && m.TipoVeterano == 0 && JuntarVeteranos(m, m.Build) && m.Recuo == 248, "ignora veteranos de outra versao do FM");
            Ok(m.Atributos.Count == 36 && m.Habilidade.Count == 2, "mapa com 36 atributos, CA e PA");
            ulong a = Criar(m, 2000000001, 50), b = Criar(m, 2000000002, 61);
            Criar(m, 2000000003, 50); Criar(m, 2000000003, 50); // repetido
            Criar(m, 2000000004, 0);                            // liberado: atributos zerados

            ulong vet = Criar(m, 2000000005, 70, true);

            MapaClube mc = MapaClube.Carregar(args[1]);
            Ok(mc.Build == m.Build, "os dois mapas sao da mesma versao do FM");
            ulong f, lixo;
            ulong clube = CriarClube(mc, 900000319, -1184322, 1573350, 360375, true, out f);
            ulong outro = CriarClube(mc, 900000320, 5, 0, 0, true, out lixo);
            CriarClube(mc, 900000321, 1, 1, 1, true, out lixo); CriarClube(mc, 900000321, 1, 1, 1, true, out lixo);
            CriarClube(mc, 900000322, 1, 1, 1, false, out lixo);
            CriarClube(mc, 900000323, 1, -1, 1, true, out lixo);
            CriarClube(mc, 900000324, 1, 1, -1, true, out lixo);

            MapaInstalacoes mi = MapaDasInstalacoes();
            long time = PorInstalacoes(mi, clube, f);

            MapaEstadio me = MapaDeMentira();
            long estadio = CriarEstadio(me, 7, 40000);
            CriarEstadio(me, 8, 100); CriarEstadio(me, 8, 100);
            CriarEstadio(me, 9, -5);

            MapaComissao ms = MapaDaComissao();
            ulong membro = CriarMembro(ms, 700000001, 100, 120);
            CriarMembro(ms, 700000002, 50, 60); CriarMembro(ms, 700000002, 50, 60);
            CriarMembro(ms, 700000003, 90, 60);

            var mem = new Memoria(m, mc, BaseFalsa, Process.GetCurrentProcess().Id, false, me, ms, mi);
            Ok(mem.Onde(2000000001) == 0, "nada antes de procurar");
            mem.Procurar();
            Ok(mem.Erro == null, "procura sem erro");
            Ok(mem.Onde(2000000001) == a && mem.Onde(2000000002) == b, "acha os jogadores certos");
            Ok(mem.Onde(2000000003) == 0, "recusa uid repetido");
            Ok(mem.Onde(2000000004) == 0, "recusa objeto com atributos invalidos");

            int pf = m.Atributos["Finishing"], pp = m.Atributos["Pace"];
            var antes = new byte[600];
            Marshal.Copy(new IntPtr((long)a - 500), antes, 0, 600);
            var duas = new List<Mudanca> {
                new Mudanca { Atributo = "Finishing", Antes = 50, Depois = 100 },
                new Mudanca { Atributo = "Pace", Antes = 50, Depois = 75 } };
            Ok(mem.Gravar(2000000001, a, duas) == null, "grava duas mudancas");
            Ok(Byte(a, pf) == 100 && Byte(a, pp) == 75, "valores gravados");
            int mudou = 0;
            for (int i = 0; i < 600; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)a - 500 + i))) mudou++;
            Ok(mudou == 2, "nenhum outro byte mudou");
            Ok(Byte(b, pf) == 61, "o outro jogador ficou igual");

            TestarExtras(m, mem, a);
            TestarCaracteristicas(m, mem, a);
            TestarContrato(m, mem, a);
            TestarDetalhes(m, mem, a);
            TestarLesao(mem, a);
            TestarVeterano(m, mem, vet);
            TestarMercado(m, mem, a, vet);

            int pca = m.Habilidade["CA"], ppa = m.Habilidade["PA"];
            Marshal.Copy(new IntPtr((long)a - 500), antes, 0, 600);
            Ok(mem.Gravar(2000000001, a, Hab(100, 180, 150, 200)) == null && Curto(a, pca) == 180 && Curto(a, ppa) == 200, "grava CA e PA");
            mudou = 0;
            for (int i = 0; i < 600; i++) if (antes[i] != Marshal.ReadByte(new IntPtr((long)a - 500 + i))) mudou++;
            Ok(mudou == 2, "CA e PA nao mexem em mais nada");
            Ok(mem.Gravar(2000000002, b, Hab(100, 160, 150, 155)) != null && Curto(b, pca) == 100 && Curto(b, ppa) == 150, "recusa PA menor que CA");
            Ok(mem.Gravar(2000000002, b, Hab(100, 100, 150, 201)) != null && Curto(b, ppa) == 150, "recusa PA acima de 200");
            Ok(mem.Gravar(2000000001, a, duas) != null, "recusa se o valor mudou desde a leitura");
            var mista = new List<Mudanca> {
                new Mudanca { Atributo = "Finishing", Antes = 61, Depois = 90 },
                new Mudanca { Atributo = "Pace", Antes = 61, Depois = 101 } };
            Ok(mem.Gravar(2000000002, b, mista) != null && Byte(b, pf) == 61, "valor fora da faixa: nao grava nada");
            Ok(mem.Gravar(2000000009, a, duas) != null, "recusa uid diferente do objeto");
            Marshal.WriteInt64(new IntPtr((long)b - m.DistanciaDoTipo), 0);
            Ok(!mem.AindaEh(2000000002, b), "percebe objeto que deixou de existir");

            TestarInstalacoes(mi, mem, clube, f, time);
            TestarClube(mc, mem, clube, f, outro);
            TestarEstadio(me, mem, estadio);
            TestarComissao(ms, mem, membro);

            TestarTransferencia(m, mc);
            TestarFornada(m, mc);
            TestarCopias(m, mc);

            bool escala = true;
            for (int v = 1; v <= 20; v++) escala &= Memoria.Exibido(Memoria.Bruto(v)) == v;
            Ok(escala && Memoria.Bruto(0) == 5 && Memoria.Bruto(99) == 100, "escala 1-20 vai e volta");
            mem.Fechar();
            Console.WriteLine(falhas == 0 ? "Tudo certo" : falhas + " falha(s)");
            return falhas == 0 ? 0 : 1;
        }
    }
}
