// Testa o app inteiro sem o FM: um mod de mentira atende o canal e o teste faz os pedidos que a janela faria.
// Recebe a pasta dos mapas. Com "ver" depois dela, nao testa: deixa o app de mentira no ar e escreve o endereco, para olhar a tela.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace EditorInGame
{
    internal static class TesteApp
    {
        private static int falhas;
        private static string recusa;       // o mod de mentira responde este erro
        private static bool semElenco, caiu, semTime;
        private static int processa = -1;   // em qual das duas conferencias o jogo de mentira esta ocupado
        private static bool olhar;          // deixa o app no ar para olhar as telas
        private static int maiorPedido;
        private const int Quantos = 90;     // mais de 3000 perguntas, para obrigar a dividir

        private static void Ok(bool certo, string nome)
        {
            Console.WriteLine((certo ? "ok " : "FALHOU ") + nome);
            if (!certo) falhas++;
        }

        private static void ModDeMentira(string nome)
        {
            while (true)
                try
                {
                    using (var c = new NamedPipeServerStream(nome, PipeDirection.InOut, 1))
                    {
                        c.WaitForConnection();
                        var e = new StreamReader(c, new UTF8Encoding(false));
                        var s = new StreamWriter(c, new UTF8Encoding(false));
                        var pedido = new List<string>();
                        string l;
                        while ((l = e.ReadLine()) != null)
                        {
                            if (l.Length > 0) { pedido.Add(l); continue; }
                            maiorPedido = Math.Max(maiorPedido, pedido.Count);
                            if (caiu) { caiu = false; break; }
                            pedidos.Add(string.Join("|", pedido.ToArray()));
                            if (recusa != null && pedido[0] != "ola") s.Write("erro\t" + recusa + "\n");
                            else if (pedido[0] == "treinar") Treinar(pedido, s);
                            else if (pedido[0].IndexOf('\t') > 0) Editar(pedido, s);
                            else foreach (string p in pedido) Responder(p, s);
                            pedido.Clear();
                            s.Write("fim\n");
                            s.Flush();
                        }
                    }
                }
                catch (IOException) { }
        }

        // O treino: respostas de verdade do FM, guardadas em exemplo-treino.txt. O foco pedido aparece na leitura seguinte.
        private static Dictionary<string, string> doTreino;
        private static readonly Dictionary<string, string> focos = new Dictionary<string, string>();

        private static void Treinar(List<string> p, StreamWriter s)
        {
            for (int i = 1; i < p.Count; i++)
            {
                string[] c = p[i].Split((char)9);
                bool nao = c[0] != "semana" && c[0] != "sessao" && c[2] == "1003";
                if (c[0] == "foco" && !nao) focos[c[1]] = c[4];
                s.Write("treino:" + (i - 1) + "\t" + (nao ? "o jogo não deixa mudar o treino dele agora" : "ok") + "\n");
            }
        }

        private static bool Treino(string p, StreamWriter s)
        {
            if (!p.StartsWith("treino:") && !p.StartsWith("semana:") && !p.StartsWith("tatica/")) return false;
            if (doTreino == null)
            {
                doTreino = new Dictionary<string, string>();
                foreach (string l in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Acima + "_tools", "exemplo-treino.txt"), Encoding.UTF8)) doTreino[l.Split((char)9)[0]] = l.Split((char)9)[1];
            }
            string q = p, r, f;
            if (p.StartsWith("treino:"))
            {
                int barra = p.IndexOf((char)47);
                string n = p.Substring(7, barra - 7);
                if (n == "102") return true; // emprestado
                q = (int.Parse(n) % 14 == 8 ? "goleiro" : "linha") + p.Substring(barra);
                if (doTreino.TryGetValue(q, out r))
                {
                    if (q.EndsWith("/AdditionalFocus") && focos.TryGetValue(n, out f)) r = r.Replace("\"IndividualTrainingTypeRow\":{\"PropertyValue\":-1", "\"IndividualTrainingTypeRow\":{\"PropertyValue\":" + f);
                    s.Write(p + "\t" + r + "\n");
                }
                return true;
            }
            if (doTreino.TryGetValue(q, out r)) s.Write(p + "\t" + r + "\n");
            return true;
        }

        // Faz o papel de _tools\refazer_mapas.py: para quando a entrada fecha.
        private static int Medir(bool devagar)
        {
            var t = new Thread(delegate() { Console.In.ReadToEnd(); Environment.Exit(3); });
            t.IsBackground = true;
            t.Start();
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            Action<string> diz = delegate(string l) { Console.WriteLine("@\t" + l); Console.Out.Flush(); Thread.Sleep(devagar ? 3000 : 300); };
            Console.WriteLine("Versao do FM: teste");
            diz("mapa-clube.json\tfila\t");
            diz("mapa-ca.json\tfila\t");
            diz("mapa-clube.json\tfazendo\t");
            diz("mapa-clube.json\tpassou\t");
            diz("mapa-ca.json\tfazendo\t");
            diz("mapa-ca.json\tfalhou\tfail: só 3 de 10 conferem");
            return 1;
        }

        private static Dictionary<string, object> EsperarMapas(Servidor s, Predicate<Dictionary<string, object>> ate)
        {
            for (int i = 0; ; i++) { var r = Json(s, "api/mapas"); if (i == 100 || ate(r)) return r; Thread.Sleep(50); }
        }

        private static void OsMapas(Servidor s, string doMod)
        {
            var r = Json(s, "api/mapas");
            Ok(A(r["linhas"]).Count == 14 && (int)r["faltam"] == 2 && (bool)r["pode"] && (string)D(A(r["linhas"])[1])["estado"] == "velho" && (string)D(A(r["linhas"])[0])["estado"] == "ok", "mapas desta versao e de outra");
            Ok((bool)Enviar(s, "api/refazer", new Dictionary<string, object>(), s.Chave)["rodando"], "comeca a refazer");
            Ok(((string)Json(s, "api/atualizar")["erro"]).StartsWith("Os mapas estão sendo refeitos") && !(bool)Json(s, "api/mapas")["pode"], "ninguem fala com o mod enquanto mede");
            r = EsperarMapas(s, delegate(Dictionary<string, object> x) { return !(bool)x["rodando"]; });
            Ok((string)D(A(r["linhas"])[1])["passo"] == "passou" && (string)D(A(r["linhas"])[12])["motivo"] == "fail: só 3 de 10 conferem" && ((string)r["fim"]).StartsWith("Pronto, menos"), "acompanha cada mapa ate o fim");
            Ok((string)Json(s, "api/estado")["mod"] == "9.9", "volta a falar com o mod");
            Enviar(s, "api/refazer", new Dictionary<string, object>(), s.Chave);
            EsperarMapas(s, delegate(Dictionary<string, object> x) { return (string)D(A(x["linhas"])[1])["passo"] != ""; });
            Enviar(s, "api/parar", new Dictionary<string, object>(), s.Chave);
            r = EsperarMapas(s, delegate(Dictionary<string, object> x) { return !(bool)x["rodando"]; });
            Ok(((string)r["fim"]).StartsWith("Cancelado") && Json(s, "api/estado").ContainsKey("mod"), "cancela e devolve a ligacao");
            File.WriteAllText(Path.Combine(doMod, "mapa-clube.json"), "{\"build\": \"teste\"}");
            File.WriteAllText(Path.Combine(doMod, "mapa-ca.json"), "{\"build\": \"teste\"}");
            File.WriteAllText(Path.Combine(doMod, "mapa-extra.json"), "{\"build\": \"teste\", \"sem_prova\": [\n \"ocultos\"]}");
            r = Json(s, "api/mapas");
            Ok((int)r["faltam"] == 1 && (bool)r["pode"] && (string)D(A(r["linhas"])[2])["estado"] == "parte", "mapa com uma parte de fora ainda conta como falta");
            File.WriteAllText(Path.Combine(doMod, "mapa-extra.json"), "{\"build\": \"teste\", \"sem_prova\": []}");
            File.Delete(Path.Combine(doMod, "mapa-treino.json"));
            r = Json(s, "api/mapas");
            Ok((int)r["faltam"] == 1 && !(bool)r["pode"] && ((string)D(A(r["linhas"])[13])["dica"]).Length > 0, "so o do treino falta: nada para o botao");
        }

        private static void OsTimes(Servidor s, Dictionary<string, object> tudo)
        {
            var times = A(tudo["times"]);
            Ok(times.Count == 2 && (int)D(times[0])["id"] == 40 && (string)D(times[0])["nome"] == "Clube A Sub-19", "os outros times do clube, sem o principal");
            int codigo;
            var l = A(Json(s, "api/time?id=40")["linhas"]);
            Ok(l.Count == 3 && (int)D(l[0])["pessoa"] == 720 && Convert.ToInt64(D(l[0])["uid"]) == 1620 && D(l[0])["ca"] != null, "quem joga no Sub-19");
            int antes = pedidos.Count;
            Ok(A(Json(s, "api/time?id=40")["linhas"]).Count == 3 && A(Json(s, "api/time?id=41")["linhas"]).Count == 0, "guarda o time lido; time vazio");
            Pedir(s, "api/time?id=0", s.Chave, out codigo);
            Ok(codigo == 404, "time que nao e do clube");
        }

        // A fornada: semRelatorio e o comeco da temporada, quando o jogo ainda nao criou ninguem.
        private static bool semRelatorio = false;

        private static bool Fornada(string p, StreamWriter s)
        {
            if (p == "jogo/GameCurrentManagerClubTeam/Club") { s.Write(p + "\tclube:70\n"); return true; }
            if (!p.Contains("YouthIntake")) return false;
            string raiz = p.Split((char)124)[0];
            if (p.EndsWith("/DaysUntilYouthIntake")) s.Write(p + "\t" + (semRelatorio ? 266 : 20) + "\n");
            else if (semRelatorio) return true;
            else if (p.Contains("PositionPreviews")) s.Write(raiz + "\t2\n" + raiz + "#0\t\n" + raiz + "#1\t\n" + raiz + "#0/YouthIntakeStatus\tNão temos centrais.\n" + raiz + "#0/YouthIntakeGrade\t-1\n" + raiz + "#1/YouthIntakeStatus\tUm guarda-redes promete.\n" + raiz + "#1/YouthIntakeGrade\t6\n");
            else s.Write(p + "\t" + (p.EndsWith("Status") ? "Fornada excelente" : "Uma das melhores fornadas dos últimos anos.") + "\n");
            return true;
        }

        private static void AFornada(Servidor s, MemoriaDeMentira m)
        {
            var r = Json(s, "api/fornada");
            var g = A(r["garotos"]);
            var um = D(g[0]);
            Ok(g.Count == 2 && (string)um["nome"] == "Garoto 0" && (int)um["pa"] == 160 && (int)um["idade"] == 15 && (string)um["nasceu"] == "2012-02-09" && (int)um["natural"] == 1 && (int)D(um["valores"])["Reflexes"] == 70, "so os garotos do clube dele, com a idade no dia do jogo");
            Ok((int)r["dias"] == 20 && (string)r["nota"] == "Fornada excelente" && A(r["frases"]).Count == 2 && (int)D(A(r["frases"])[0])["nota"] == -1, "o relatorio do jogo");
            Enviar(s, "api/preferencias", new Dictionary<string, object> { { "legit", true } }, s.Chave);
            int codigo;
            string cru = Pedir(s, "api/fornada", s.Chave, out codigo);
            Ok(!cru.Contains("Garoto") && !cru.Contains("\"pa\"") && Json(s, "api/fornada")["garotos"] == null && A(Json(s, "api/fornada")["frases"]).Count == 2, "no legit os garotos nem saem do app");
            Enviar(s, "api/preferencias", new Dictionary<string, object> { { "legit", false } }, s.Chave);
            semRelatorio = true; m.SemGarotos = true;
            r = Json(s, "api/fornada");
            Ok(A(r["garotos"]).Count == 0 && (int)r["dias"] == 266 && (string)r["nota"] == "" && A(r["frases"]).Count == 0, "antes de o jogo criar a fornada");
            m.SemMapaDaFornada = true;
            Ok(Json(s, "api/fornada")["garotos"] == null, "sem o mapa da fornada");
            semRelatorio = m.SemGarotos = m.SemMapaDaFornada = false;
        }

        private static void OTreino(Servidor s)
        {
            var r = Json(s, "api/treino?parte=individual");
            var linhas = A(r["linhas"]);
            var um = D(linhas[0]);
            var focosDele = A(A(r["listas"])[(int)um["focos"]]);
            Ok(linhas.Count == Quantos - 2 && (int)um["pessoa"] == 100 && (string)um["foco"] == "-1" && (string)um["intensidade"] == "-1" && (string)um["posicao"] == "4:0" && (string)um["semBola"] == "50" && (bool)um["edita"] && (bool)um["mudaIntensidade"], "treino de cada um, sem o emprestado");
            Ok(A(r["listas"]).Count < 10 && focosDele.Count == 25 && (string)D(focosDele[1])["v"] == "9" && ((string)D(focosDele[1])["d"]).StartsWith("Velocidade"), "as opcoes vao uma vez so");
            var posicoes = A(A(r["listas"])[(int)um["posicoes"]]);
            Ok((string)D(posicoes[0])["v"] == "4:4" && (string)D(posicoes[0])["g"] == "Defesa (Direito)" && (string)D(posicoes[3])["v"] == "4:4503599627370496" && (string)D(A(um["propria"])[0])["v"] == "4:0", "posicao e funcao, com numero grande inteiro");
            r = Json(s, "api/treino?parte=semanas");
            var semanas = A(r["semanas"]);
            var w = D(semanas[1]);
            Ok(semanas.Count == 6 && !(bool)D(semanas[0])["edita"] && (bool)w["edita"] && (string)w["inicio"] == "2027-06-14" && A(w["dias"]).Count == 7 && A(w["planos"]).Count == 11, "semanas do treino e os planos");
            var domingo = A(D(A(w["dias"])[6])["sessoes"]);
            Ok((string)D(domingo[1])["jogo"] == "Rival" && !(bool)D(domingo[0])["e"] && (string)D(A(D(A(w["dias"])[1])["sessoes"])[1])["t"] == "1", "o jogo no meio da semana");
            Ok(A(r["areas"]).Count == 8 && (int)D(A(r["areas"])[1])["valor"] == 70 && (int)A(w["previsao"])[0] == 5, "areas da tatica e a previsao do jogo");
            r = Json(s, "api/treino?parte=tatica");
            Ok((int)r["geral"] == 65 && A(r["partes"]).Count == 4 && (int)A(A(D(A(r["partes"])[2])["fatores"])[0])[1] == 39 && (string)D(A(r["partes"])[3])["conselho"] == "", "eficacia da tatica");
            Func<object[], Dictionary<string, object>> mudar = delegate(object[] l) { return Enviar(s, "api/treinar", new Dictionary<string, object> { { "linhas", l } }, s.Chave); };
            Func<string, uint, Dictionary<string, object>> foco = delegate(string depois, uint uid) { return new Dictionary<string, object> { { "tipo", "foco" }, { "pessoa", 101 }, { "uid", uid }, { "antes", "-1" }, { "depois", depois } }; };
            var resp = A(mudar(new object[] { foco("23", uint.MaxValue - 1), foco("23", 1003) })["respostas"]);
            Ok(pedidos[pedidos.Count - 1] == "treinar|foco\t101\t-2\t-1\t23|foco\t101\t1003\t-1\t23" && (string)resp[0] == "" && ((string)resp[1]).Contains("não deixa"), "pedido de treino, com o UID como o jogo escreve");
            int antes = pedidos.Count;
            Ok(((string)mudar(new object[] { foco("23\nfoco", 1) })["erro"]).Length > 0 && ((string)mudar(new object[] { new Dictionary<string, object> { { "tipo", "outro" } } })["erro"]).Length > 0 && pedidos.Count == antes, "pedido de treino estranho nem chega ao mod");
            focos.Clear();
        }
        private static readonly List<string> pedidos = new List<string>();
        private static bool semCopia;
        private static readonly Dictionary<string, int> gravados = new Dictionary<string, int>();

        // Uma ficha com todos os campos, no formato de mod\Gravador.cs. O que foi gravado aparece na leitura seguinte.
        private static void Editar(List<string> p, StreamWriter s)
        {
            string[] c = p[0].Split('\t');
            if (c[0] == "moeda")
            {
                s.Write("info:cambio\t1.16\n");
                for (int i = 1; i < c.Length; i++) s.Write("moeda:" + c[i] + "\t" + (c[i] == "50" ? "58 €" : "X" + c[i] + " €") + "\n");
                return;
            }
            if (c[0] == "gravar" || c[0] == "transferir")
            {
                if (semCopia && c[c.Length - 1] == "0") { s.Write("semcopia\to disco está cheio\n"); return; }
                for (int i = 1; i < p.Count; i++) { string[] m = p[i].Split('\t'); gravados[c[1] + m[0]] = int.Parse(m[2]); }
                s.Write("gravado\t" + (c[0] == "gravar" ? "Gravado. Salve o jogo para manter." : "Transferido.") + "\n");
            }
            string tipo = c[0] == "transferir" ? "jogador" : c[1], uid = c[0] == "transferir" ? c[2] : c[3];
            var v = new Dictionary<string, int>();
            Action<string[,], int> por = delegate(string[,] t, int valor) { for (int i = 0; i < t.GetLength(0); i++) v[t[i, 0]] = valor + i % 7; };
            if (tipo == "jogador")
            {
                v = Memorizado(uint.Parse(uid));
                por(Rotulos.Ocultos, 11);
                por(Rotulos.DoGoleiro, 10);
                foreach (var x in new Dictionary<string, int> { { "Altura", 181 }, { "Condicao", 9100 }, { "Ritmo", 7000 }, { "Cansaco", 150 }, { "NascAno", 2004 }, { "NascDia", 60 }, { "Moral", 12 }, { "Salario", 20000 }, { "FimAno", 2030 }, { "FimDia", 181 }, { "InicioAno", 2025 }, { "Lesao0", 1966100 } }) v[x.Key] = x.Value;
                for (int i = 0; i < 8; i++) v["Carac" + i] = i == 0 ? 8 : 0;
                foreach (var x in new Dictionary<string, int> { { "Lealdade", 2735 }, { "Camisa", 47 }, { "Tempo", 11 }, { "TempoAntes", 13 }, { "Felicidade", 80 }, { "Satisfacao", -20 }, { "AnoDoFuturo", 2026 }, { "Futuro0", 0 }, { "Futuro1", 7 }, { "Futuro2", 0 }, { "Futuro3", 0 }, { "Itens", 7 }, { "Lugares", 8 } }) v[x.Key] = x.Value;
                int[,] itens = { { 5898, 65535, 32 }, { 2949, 65535, 39 }, { 20000, 10, 10 }, { -1, 15, 3 }, { 395641536, 900, 0 }, { -1, 65535, 30 }, { -1, 65535, 28 }, { 0, 0, 0 } };
                for (int i = 0; i < 8; i++) { v["Item" + i + "Valor"] = itens[i, 0]; v["Item" + i + "Extra"] = itens[i, 1]; v["Item" + i + "Tipo"] = itens[i, 2]; }
                s.Write("valor:Situacao\t128\nvalor:Lista\t124518401\nvalor:MotivoLista\t0\nvalor:MotivoEmprestimo\t0\nvalor:DataInicio\t132710625\nvalor:Preco\t-1\nvalor:Premio0\t900000\nvalor:Premio1\t140824\ninfo:premio0\tCampeonato\ninfo:premio1\tMelhor jogador do ano\ninfo:valor\t23400000\ninfo:faixaDeValor\t24M € - 30M €\ninfo:daqui\t1\ninfo:inicio\t2025-08-13\ninfo:entrou\t2024-01-02\ninfo:tipoDeContrato\tTempo Inteiro\ninfo:tempoReal\tTitular Regular\n");
                s.Write("info:desvio\t0.5\ninfo:idade\t23\ninfo:posicao\tST\ninfo:clube\tClube A\ninfo:clubeUid\t7\ninfo:meuClube\t9\ninfo:inicioDoContrato\t2025\ninfo:doElenco\t1\ninfo:lesao\tEntorse no tornozelo\ninfo:lesaoMin\t12\ninfo:lesaoMax\t20\ncurada:Lesao0\t65539\nbloqueio:goleiro\tO jogo só mostrou 3 dos 11 atributos de goleiro deste jogador. Sem conferência, não edito.\n");
            }
            else if (tipo == "comissao") { foreach (string[,] g in Rotulos.DaComissao) por(g, 12); v["CA"] = 120; v["PA"] = 140; s.Write("info:cargo\tPreparador\n"); }
            else foreach (var x in new Dictionary<string, int> { { "Saldo", 21000000 }, { "Verba", 3400000 }, { "Folha", 900000 }, { "Capacidade", 48000 }, { "Sentados", 47000 }, { "Limite", 48000 }, { "Expansao", 48000 }, { "Comprimento", 1055 }, { "Largura", 680 }, { "Gramado", 181 }, { "Reputacao", 6400 }, { "Alvo", 6500 }, { "Treino", 14 }, { "Base", 13 }, { "Jovens", 12 }, { "Recrutamento", 9 }, { "Comercial", 11 } }) v[x.Key] = x.Value;
            foreach (var x in new List<string>(v.Keys))
            {
                int novo;
                if (!gravados.TryGetValue(tipo + x, out novo) || novo == v[x]) continue;
                s.Write("original:" + x + "\t" + v[x] + "\n");
                v[x] = novo;
            }
            foreach (var x in v) s.Write("valor:" + x.Key + "\t" + x.Value + "\n");
            s.Write("info:hoje\t2027-06-13\ninfo:nome\t" + (tipo == "clube" ? "Clube A" : "Pessoa " + uid) + "\ninfo:estadio\tArena de Teste\ninfo:uid\t" + (uid == "0" ? "9" : uid) + "\n");
        }

        private static Dictionary<string, int> Memorizado(uint uid)
        {
            var v = new Dictionary<string, int>();
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) v[Rotulos.Campos[i, 0]] = 30 + (int)((uid + i) * 13 % 61);
            for (int i = 0; i < Rotulos.DoGoleiro.GetLength(0); i++) v[Rotulos.DoGoleiro[i, 0]] = 10 + i;
            for (int i = 0; i < Busca.Posicoes.GetLength(0); i++) v[Busca.Posicoes[i, 0]] = 1;
            v["PosST"] = uid % 2 == 0 ? 20 : 1;
            v["PosDC"] = 18;
            v["PeEsquerdo"] = 42;
            v["PeDireito"] = 100;
            v["CA"] = 118;
            v["PA"] = 140;
            if (!olhar) return v;
            v["CA"] = 90 + (int)(uid * 37 % 71);
            v["PA"] = v["CA"] + (int)(uid * 17 % 30);
            v["Moral"] = 6 + (int)(uid * 7 % 14);
            v["PosDC"] = v["PosST"] = 1;
            if (uid % 14 == 0) for (int i = 0; i < Rotulos.PrimeiroDoEstilo; i++) v[Rotulos.DoGoleiro[i, 0]] = 60 + (int)((uid + i) * 13 % 31);
            v[Busca.Posicoes[uid % 14, 0]] = 20;
            v[Busca.Posicoes[(uid * 5 + 3) % 14, 0]] = 16;
            return v;
        }

        private class MemoriaDeMentira : IMemoria
        {
            public string Motivo;
            public readonly List<uint> Uids = new List<uint>();
            public Mapas Reais;
            public Mapas Mapas { get { return Motivo == null ? Reais : null; } }
            public string Preparar(string build) { return build == "teste" ? Motivo : "versao errada"; }
            public Dictionary<string, int> Valores(uint uid) { Uids.Add(uid); return Motivo != null || uid == 1851 ? null : Memorizado(uid); }
            public Dictionary<string, int> Contrato(uint uid) { return new Dictionary<string, int> { { "Salario", 12000 }, { "FimAno", 2030 }, { "FimDia", 181 } }; }
            public Dictionary<string, int> Mercado(uint uid) { return new Dictionary<string, int> { { "Valor", uid % 11 == 0 ? MapaMercado.ForaDoMercado : (int)(uid % 90) * 700000 }, { "Situacao", uid % 6 == 0 ? 1 : uid % 7 == 0 ? 2 : 0 }, { "Preco", -1 } }; }
            public bool SemGarotos, SemMapaDaFornada;
            public List<Garoto> Fornada()
            {
                if (SemMapaDaFornada) return null;
                var r = new List<Garoto>();
                for (int i = 0; i < 3 && !SemGarotos; i++)
                {
                    var g = new Garoto { Uid = (uint)(2002000000 + i), Clube = i == 2 ? 80 : 70, CA = 80 - i, PA = 160 - i, Altura = 189, NascDia = 40 + i * 200, NascAno = 2012, Nome = "Garoto " + i, Nacao = "Brasil", Cidade = "Bauru" };
                    foreach (string c in Rotulos.Buscaveis) g.Valores[c] = c == "Reflexes" ? 70 : 45;
                    for (int p = 0; p < Busca.Posicoes.GetLength(0); p++) g.Valores[Busca.Posicoes[p, 0]] = p == (i == 0 ? 0 : 7) ? 20 : 1;
                    g.Valores["PeEsquerdo"] = 40; g.Valores["PeDireito"] = 100;
                    r.Add(g);
                }
                return r;
            }
            public Dictionary<uint, int> Clubes() { return new Dictionary<uint, int> { { 7, 70 }, { 8, 80 } }; }
            public List<string> Registro(int quantas)
            {
                return new List<string> { "2026-12-24 21:57:16 Transferido Zé Açaí UID 1000: clube 722>319", "linha estragada", "2026-12-24 23:05:34 contrato de Zé Açaí uid=1000 Salario 7700>9912 FimAno 2031>2033",
                    "2026-12-24 23:05:51 clube Clube A uid=319 Saldo -5>155493629", "2026-12-24 23:05:55 comissao Ana Lima uid=501 Motivating 66>90", "2026-12-24 23:06:58 Jogador 2 uid=1002 CA 170>182 Finishing 60>90" };
            }
            public List<Nomeado> Nomes()
            {
                var r = new List<Nomeado>();
                for (int i = 0; i < 200 && Motivo == null; i++)
                {
                    string nome = i == 0 ? "Zé Açaí" : "Jogador " + i;
                    r.Add(new Nomeado { Uid = (uint)(1000 + i), Indice = 100 + i, CA = 50 + i % 100, PA = 60 + i % 130, NascAno = 1990 + i % 20, NascDia = 10, FimAno = i % 5 == 0 ? 0 : 2028, FimDia = i % 5 == 0 ? 0 : 181, Mulher = i >= 150 && i < 160, Valor = i == 7 ? -1 : i == 8 || i == 108 ? MapaMercado.ForaDoMercado : i * 100000, Situacao = i % 10 == 0 ? 1 : i % 10 == 1 ? 8 : i % 10 == 2 ? 2 : 0, Posicoes = i % 2 == 0 ? 1 << 13 : 1 << 1, Salario = i % 7 == 0 ? -1 : i * 100, Atributos = Array.ConvertAll(Rotulos.Buscaveis, delegate(string c) { return (byte)(c == "Finishing" ? i % 101 : c == "Reflexes" ? 0 : 50); }), Nome = nome, Chave = Busca.Chave(nome, "") });
                }
                return r;
            }
        }

        // As listas: "raiz" com o total, cada item e, se foi pedido, as propriedades de cada um.
        private static bool Listas(string p, StreamWriter s)
        {
            const string T = "jogo/GameCurrentManagerClubTeam/";
            string raiz = p.Split('|')[0];
            if (raiz.EndsWith("/StaffAllList"))
            {
                s.Write(raiz + "\t2\n");
                for (int i = 0; i < 2; i++) s.Write(raiz + "#" + i + "\tpessoa:" + (50 + i) + "\n" + raiz + "#" + i + "/UniqueId\t" + (500 + i) + "\n" + raiz + "#" + i + "/Name\tAjudante " + i + "\n" + raiz + "#" + i + "/PrimaryClubJobRecord/JobString\t" + (i == 0 ? "Preparador" : "Médico") + "\n");
                return true;
            }
            if (raiz.EndsWith("/SeasonStatsList"))
            {
                s.Write(raiz + "\t2\n" + raiz + "#0/Competition/Name\tLiga\n" + raiz + "#0/Appearances\t10\n" + raiz + "#0/Goals\t3\n" + raiz + "#0/AverageRating\t7.129\n" + raiz + "#1/Competition/Name\tCopa\n" + raiz + "#1/Appearances\t0\n");
                return true;
            }
            if (raiz == T + "Club/Division/TeamList" || raiz == "clube:80/Division/TeamList")
            {
                bool outra = raiz.StartsWith("clube:");
                s.Write(raiz + "\t2\n");
                for (int i = 0; i < 2; i++)
                {
                    s.Write(raiz + "#" + i + "\ttime:" + i + "\n" + raiz + "#" + i + "/Name\t" + (i == 0 ? "Clube A" : "Rival") + "\n" + raiz + "#" + i + "/Players\t" + 20 + "\n");
                    for (int k = 0; k < 20; k++) s.Write(raiz + "#" + i + "/Players#" + k + "\tpessoa:" + ((i == 0 ? outra ? 640 : 100 : outra ? 660 : 600) + k) + "\n");
                }
                return true;
            }
            if (raiz == T + "Club/Teams")
            {
                s.Write(raiz + "\t3\n" + raiz + "#0\ttime:0\n" + raiz + "#0/Name\tClube A\n" + raiz + "#0/UniqueId\t9\n" + raiz + "#1\ttime:40\n" + raiz + "#1/Name\tClube A Sub-19\n" + raiz + "#1/UniqueId\t10\n" + raiz + "#2\ttime:41\n" + raiz + "#2/Name\tJúpiter\n" + raiz + "#2/UniqueId\t11\n");
                return true;
            }
            // A carreira: duas temporadas no clube 70 (a de agora ainda aberta) e uma selecao, que nao conta.
            if (raiz == "pessoa:900/JobHistory")
            {
                string[,] e = { { "2026/27", "-", "0", "9", "clube:70", "Liga" }, { "2025/26", "2nd", "2", "9", "clube:70", "Liga" }, { "2024/25", "1st", "1", "9", "clube:70", "Liga 2" }, { "2024/25", "-", "1", "77", "", "" } };
                string[] c = { "Year", "Position", "Trophies", "Team/UniqueId", "Team/Club", "League/Name" };
                s.Write(raiz + "\t4\n");
                for (int i = 0; i < 4; i++)
                {
                    s.Write(raiz + "#" + i + "\tx\n" + raiz + "#" + i + "/ManagerHistoryTeam\ttime:0\n" + raiz + "#" + i + "/ManagerHistoryTeam/Club/Name\tClube A\n");
                    for (int k = 0; k < c.Length; k++) if (e[i, k].Length > 0) s.Write(raiz + "#" + i + "/ManagerHistory" + c[k] + "\t" + e[i, k] + "\n");
                }
                return true;
            }
            // Os principais de 2025/26: um que ja parou e nao tem carreira, um do elenco e um vendido. Num ano fora da lista, o jogo da os de sempre.
            if (raiz == "clube:70/MainTeam") { s.Write(raiz + "\ttime:0\n"); return true; }
            if (raiz.StartsWith("clube:70@") && raiz.EndsWith("SeasonList")) { s.Write(raiz + "\t2\n" + raiz + "#0/PropertyValue\t-1\n" + raiz + "#0\tx\n" + raiz + "#1\tx\n" + raiz + "#1/PropertyValue\t2025\n"); return true; }
            if (raiz.StartsWith("clube:70@") && raiz.EndsWith("Team")) { s.Write(raiz + "\t3\n" + raiz + "#0\tx\n" + raiz + "#0/Position\t1\n" + raiz + "#1\tx\n" + raiz + "#1/Position\t2097168\n" + raiz + "#2\tx\n" + raiz + "#2/Position\t1048592\n"); return true; }
            if (raiz.StartsWith("clube:70@") && raiz.EndsWith("Squad"))
            {
                string[,] e = { { "951", "1851", "Parou Já", "38", "0", "7.2781", "1" }, { "100", "1000", "Zé Açaí", "44", "31", "7.5199", "16" }, { "950", "1850", "Vendido", "40", "9", "6.9", "16" } };
                string[] c = { "", "/UniqueId", "/Name", "/BestXIAppearances", "/BestXIGoals", "/BestXIRating", "/BestXIPosition/Position" };
                s.Write(raiz + "\t3\n");
                for (int i = 0; i < 3; i++) for (int k = 0; k < c.Length; k++) s.Write(raiz + "#" + i + c[k] + "\t" + (k == 0 ? "pessoa:" : "") + e[i, k] + "\n");
                return true;
            }
            if (raiz == "pessoa:951/CareerStatsPerSeason") { s.Write(raiz + "\t0\n"); return true; }
            if (raiz == "clube:70/HistoryHonours/HistoryHonoursList")
            {
                string[,] e = { { "Copa do Mundo de Clubes", "55", "2025" }, { "Liga 2", "56", "2025, 1950" }, { "Supercopa", "57", "2026" }, { "Copa", "58", "1999" }, { "Vazia", "59", "" } };
                s.Write(raiz + "\t5\n");
                for (int i = 0; i < 5; i++) s.Write(raiz + "#" + i + "\tx\n" + raiz + "#" + i + "/Competition/Name\t" + e[i, 0] + "\n" + raiz + "#" + i + "/Competition/UniqueId\t" + e[i, 1] + "\n" + raiz + "#" + i + "/Winners/Years\t" + e[i, 2] + "\n");
                return true;
            }
            if (raiz == T + "Club/Squad") { s.Write(raiz + "\t1\n" + raiz + "#0\tpessoa:180\n" + raiz + "#0/UniqueId\t1080\n"); return true; }
            if (raiz == T + "Club/Icons") { s.Write(raiz + "\t1\n" + raiz + "#0\tx\n" + raiz + "#0/Person\tpessoa:195\n" + raiz + "#0/Person/UniqueId\t1095\n"); return true; }
            if (raiz.EndsWith("/CareerStatsPerSeason"))
            {
                int n = int.Parse(raiz.Substring(7, raiz.IndexOf('/') - 7)) - 100;
                if (n % 4 != 0 && n < Quantos && !olhar) { s.Write(raiz + "\t0\n"); return true; }
                // temporada, time, jogos, gols, taxa
                string[,] e = { { "2026/27", "9", n == 4 ? "99" : "3", "1", "-1" }, { "2025/26", "9", "30", n == 0 ? "25" : "5", "-1" }, { "2024/25", "9", n == 8 ? "0" : "20", "4", n == 0 ? "5000000" : n == 4 ? "0" : "-1" }, { "2023/24", "300", "12", "3", "-1" } };
                s.Write(raiz + "\t4\n");
                for (int i = 0; i < 4; i++)
                    s.Write(raiz + "#" + i + "\tx\n" + raiz + "#" + i + "/SeasonYearLong\t" + e[i, 0] + "\n" + raiz + "#" + i + "/Team/UniqueId\t" + e[i, 1] + "\n" + raiz + "#" + i + "/Appearances\t" + e[i, 2] + "\n" + raiz + "#" + i + "/Goals\t" + (olhar ? (n * 7 + i * 3) % 23 : int.Parse(e[i, 3])) + "\n"
                        + raiz + "#" + i + "/Assists\t" + (olhar ? (n * 5 + i) % 14 : 2) + "\n" + raiz + "#" + i + "/CleanSheets\t11\n" + raiz + "#" + i + "/PlayerOfTheMatchAwards\t3\n" + raiz + "#" + i + "/SeasonStatLeagueOnly/AverageRating\t" + (olhar ? "7." + (n * 13 + i * 7) % 60 : "7.156") + "\n" + raiz + "#" + i + "/Fee\t" + e[i, 4] + "\n");
                return true;
            }
            if (raiz == T + "UniqueId") { s.Write(p + "\t9\n"); return true; }
            if (raiz == "time:41/Players") { s.Write(raiz + "\t0\n"); return true; }
            if (raiz == "time:40/Players")
            {
                s.Write(raiz + "\t3\n");
                for (int i = 0; i < 3; i++) s.Write(raiz + "#" + i + "\tpessoa:" + (720 + i) + "\n" + raiz + "#" + i + "/UniqueId\t" + (1620 + i) + "\n");
                return true;
            }
            return false;
        }

        private static void Responder(string p, StreamWriter s)
        {
            const string T = "jogo/GameCurrentManagerClubTeam/";
            if (p == "ola") { s.Write("mod\t9.9\nbuild\tteste\n"); return; }
            if (Fornada(p, s) || Listas(p, s) || Treino(p, s)) return;
            if (p.StartsWith("time:") && p.EndsWith("/Name")) { s.Write(p + "\tRival\n"); return; }
            if (p == T + "Club/Division/UniqueId") { s.Write(p + "\t1\n"); return; }
            if (p.EndsWith("/Division/Gender")) { s.Write(p + "\t0\n"); return; }
            if (p.StartsWith("clube:") && p.Contains("/Division/")) { bool minha = p.StartsWith("clube:70/"); s.Write(p + "\t" + (p.EndsWith("UniqueId") ? minha ? "1" : "2" : p.EndsWith("Nation/Name") ? "Inglaterra" : minha ? "Liga" : "Premier League") + "\n"); return; }
            if (p.StartsWith("clube:")) { s.Write(p + "\t" + (p.EndsWith("/Name") ? p.StartsWith("clube:70/") ? p.Contains("Nation") ? "Brasil" : "São Bento" : "Outro" : "5000") + "\n"); return; }
            if (p == T + "Players|UniqueId")
            {
                if (semElenco) return;
                s.Write(T + "Players\t" + Quantos + "\n");
                for (int i = 0; i < Quantos; i++) s.Write(T + "Players#" + i + "\tpessoa:" + (100 + i) + "\n" + T + "Players#" + i + "/UniqueId\t" + (i == 1 ? "-2" : (1000 + i).ToString()) + "\n");
                return;
            }
            if (p == "jogo/GameName") { s.Write(p + "\t\"meu save\" (gravado 3 vezes)\n"); return; }
            if (p == "jogo/CurrentGameDate") { s.Write(p + "\tData1 = " + ((2027u << 17) | (164u << 8)) + ", Data2 = 0\n"); return; }
            if (p == T + "RecentFormValuesAllComps") { s.Write(p + "\t3\n" + p + "#0\t3\n" + p + "#1\t1\n" + p + "#2\t0\n"); return; }
            if (p == "jogo/GameProcessing") { s.Write(p + "\t" + (processa-- == 0 ? "True" : "False") + "\n"); return; }
            if (p == T + "Division/SeasonName") { s.Write(p + "\t2026/27\n"); return; }
            if (p == "jogo/GameCurrentManager") { s.Write(p + "\tpessoa:900\n"); return; }
            if (p == "jogo/GameSaving") { s.Write(p + "\tFalse\n"); return; }
            if (p == T + "GamesPlayedThisSeason" && semTime) return;
            if (p == T + "GamesPlayedThisSeason") { s.Write(p + "\t20\n"); return; }
            if (p == T + "Club/Name" || p == T + "Name") { s.Write(p + "\tClube A\n"); return; }
            if (!p.StartsWith("pessoa:")) return;
            int barra = p.IndexOf('/'), n = int.Parse(p.Substring(7, barra - 7)) - 100;
            string o = p.Substring(barra + 1), v = null;
            if (n == 5) { if (o == "Name") s.Write(p + "\tCalado\n"); return; } // o jogo nao deu os numeros dele
            if (o == "Name") v = n == 0 ? "<b>Aço & Cia</b>" : n == 6 || n == 7 ? "Xará" : "Jogador " + n;
            else if (o == "UniqueId") v = (n == 1 ? -2 : 1000 + n).ToString();
            else if (o == "ContractClub/Name") v = "Clube A";
            else if (o == "Age") v = (n + 14).ToString();
            else if (o == "PositionCombinedString") v = "M (C)";
            else if (o == "OnLoanFrom/Name" && n == 2) v = "Clube A";
            else if (o == "LoanClub/Name" && n == 2) v = "Clube B";
            else if (o == "IsInjured") v = n % 9 == 0 ? "True" : "False";
            else if (o == "Minutes/PropertyValue") v = n == 3 ? "0" : n == 4 || n == 501 ? "60" : "900";
            else if (o == "ClubAppearancesThisSeason" && !olhar && (n == 0 || n == 2)) v = "12";
            else if (o == "ClubGoalsThisSeason") v = n == 0 ? "10" : n == 502 ? "20" : "2";
            else if (o == "ExpectedGoals/PropertyValue") v = "4.5";
            else if (o == "ClubAverageRatingThisSeason") v = "7.129";
            if (o.StartsWith("Attribute")) v = Mostrado(n, o);
            if (v == null && olhar && (o.EndsWith("/PropertyValue") || o.StartsWith("Club") || o == "Condition")) v = o == "Condition" ? (70 + n * 7 % 30).ToString() : o.Contains("Percentage") ? "71" : (1 + (n * 31 + o.Length * 17) % 40).ToString();
            if (v != null) s.Write(p + "\t" + v + "\n");
        }

        // O que o jogo mostra: do elenco e de metade dos outros, o numero certo; de um quarto, uma faixa; do resto, nada. Metade dos campos so responde com o fim.
        private static string Mostrado(int n, string o)
        {
            bool fim = o.EndsWith("/PropertyValue");
            string c = (fim ? o.Substring(0, o.Length - 14) : o).Substring(9);
            if (fim != (c.Length % 2 == 0)) return null;
            int x = Memoria.Exibido(c == "Finishing" ? n % 101 : 50);
            return n < Quantos || n % 4 == 0 || n % 4 == 3 ? x.ToString() : n % 4 == 1 ? Math.Max(1, x - 2) + "-" + Math.Min(20, x + 3) : "-";
        }

        private static string Pedir(Servidor s, string caminho, string chave, out int codigo)
        {
            var q = (HttpWebRequest)WebRequest.Create(s.Endereco + caminho);
            q.Proxy = null;
            if (chave != null) q.Headers["X-Chave"] = chave;
            HttpWebResponse r;
            try { r = (HttpWebResponse)q.GetResponse(); }
            catch (WebException e) { if (e.Response == null) throw; r = (HttpWebResponse)e.Response; }
            codigo = (int)r.StatusCode;
            using (var l = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return l.ReadToEnd();
        }

        private static Dictionary<string, object> Json(Servidor s, string caminho)
        {
            int c;
            return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Pedir(s, caminho, s.Chave, out c));
        }

        /// Um modelo cabe no CA pedido, e so o app faz a conta.
        private static void AjusteNoCA(Servidor s, Dictionary<string, object> v)
        {
            var alvos = new Dictionary<string, object> { { "Pace", 95 }, { "Acceleration", 95 } };
            Func<string, Dictionary<string, object>> ajuste = delegate(string modo) { return Enviar(s, "api/ajustar", new Dictionary<string, object> { { "valores", v }, { "alvos", alvos }, { "desvio", "0.5" }, { "modo", modo } }, s.Chave); };
            var sem = D(ajuste("ca")["novos"]);
            var tudo = ajuste("tudo");
            Ok(!sem.ContainsKey("CA") && !sem.ContainsKey("PA"), "modelo sem mudar o CA");
            Ok((bool)tudo["coube"] && (int)D(tudo["novos"])["Pace"] == 95 && (int)D(tudo["novos"])["CA"] > (int)v["CA"] && (!D(tudo["novos"]).ContainsKey("PA") || (int)D(tudo["novos"])["PA"] >= (int)D(tudo["novos"])["CA"]), "modelo inteiro, com o CA subindo junto");
            var ate = D(ajuste("pa")["novos"]);
            Ok(!ate.ContainsKey("PA") && (!ate.ContainsKey("CA") || (int)ate["CA"] <= (int)v["PA"]), "modelo ate o PA dele");
            var preso = new Dictionary<string, object>(v);
            preso["CA"] = 1; preso["PA"] = 1;
            var nada = Enviar(s, "api/ajustar", new Dictionary<string, object> { { "valores", preso }, { "alvos", alvos }, { "desvio", "0.5" }, { "modo", "pa" } }, s.Chave);
            Ok(!(bool)nada["coube"] && D(nada["novos"]).Count == 0, "sem espaco no CA, nao baixa ninguem a toa");
            alvos["Altura"] = 101;
            Ok(((string)ajuste("tudo")["erro"]).Contains("Altura"), "ajuste so de 1 a 100");
        }

        private static Dictionary<string, object> Enviar(Servidor s, string caminho, object corpo, string chave)
        {
            var q = (HttpWebRequest)WebRequest.Create(s.Endereco + caminho);
            q.Proxy = null;
            q.Method = "POST";
            if (chave != null) q.Headers["X-Chave"] = chave;
            byte[] b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(corpo));
            using (Stream e = q.GetRequestStream()) e.Write(b, 0, b.Length);
            try { using (var l = new StreamReader(q.GetResponse().GetResponseStream(), Encoding.UTF8)) return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(l.ReadToEnd()); }
            catch (WebException) { return null; }
        }

        private static void Procurar(Servidor s)
        {
            var r = Json(s, "api/buscar?nome=" + Uri.EscapeDataString("acai"));
            var l = D(A(r["linhas"])[0]);
            Ok(A(r["linhas"]).Count == 1 && (string)l["nome"] == "Zé Açaí" && (string)l["contrato"] == "sem clube" && (string)l["clube"] == "-", "busca sem ligar para acento");
            r = Json(s, "api/buscar?nome=jogador");
            Ok(A(r["linhas"]).Count == Procura.NaBusca && (bool)r["mais"] && (string)D(A(r["linhas"])[0])["clube"] == "Clube A", "busca com muitos nomes corta e avisa");
            Ok(Json(s, "api/buscar?nome=jo").ContainsKey("curto"), "busca com poucas letras");
            r = Json(s, "api/reforcos?posicoes=2&de=18&ate=30&ordem=1");
            var linhas = A(r["linhas"]);
            bool ordem = true;
            for (int i = 1; i < linhas.Count; i++) ordem &= (int)D(linhas[i - 1])["ca"] >= (int)D(linhas[i])["ca"];
            Ok(linhas.Count == Procura.PorPagina && ordem && (string)D(linhas[0])["posicoes"] == "ZAG" && (int)r["total"] > 25, "reforcos filtrados e em ordem");
            bool alheio = true;
            foreach (object x in linhas) alheio &= (int)D(x)["pessoa"] >= 100 + Quantos;
            Ok(alheio, "o elenco fica fora dos reforcos");
            Ok((string)D(A(Json(s, "api/reforcos?posicoes=2&de=18&ate=30&ordem=1&pagina=1")["linhas"])[0])["nome"] != (string)D(linhas[0])["nome"], "segunda pagina");
            r = Json(s, "api/clubes?nome=" + Uri.EscapeDataString("sao bento"));
            Ok(A(r["linhas"]).Count == 1 && (string)D(A(r["linhas"])[0])["nome"] == "São Bento, Brasil" && (int)D(A(r["linhas"])[0])["id"] == 70, "clube pelo nome");
            r = Json(s, "api/comissao?id=-1");
            Ok(A(r["linhas"]).Count == 2 && (string)D(A(r["linhas"])[1])["cargo"] == "Médico" && Convert.ToInt64(D(A(r["linhas"])[1])["uid"]) == 501, "comissao");
            var c = A(Json(s, "api/competicoes?id=100")["linhas"]);
            var liga = A(D(c[0])["v"]);
            Ok(c.Count == 1 && (string)D(c[0])["nome"] == "Liga" && Convert.ToInt32(liga[0]) == 10 && Convert.ToDouble(liga[4]) == 7.12 && liga[5] == null, "competicoes: so as que ele jogou");
            var doElenco = Json(s, "api/competicoes");
            Ok(A(doElenco["competicoes"]).Count == 1 && A(D(A(doElenco["competicoes"])[0])["linhas"]).Count == Quantos - 2 && A(doElenco["colunas"]).Count == liga.Count, "competicoes do elenco, sem quem esta emprestado");
            Func<string, System.Collections.ArrayList> acha = delegate(string q) { return A(Json(s, "api/reforcos?meus=1&" + q)["linhas"]); };
            bool cabe = true, barato = true;
            var bons = acha("atributos=Finishing:15,Pace:10,Inventado:3&ordem=1");
            foreach (object x in bons) cabe &= A(D(x)["atributos"]).Count == 2 && (int)A(D(x)["atributos"])[0] >= 15 && (int)A(D(x)["atributos"])[1] == 10;
            Ok(bons.Count > 5 && cabe && acha("atributos=Pace:11").Count == 0 && acha("atributos=Reflexes:1").Count == 0, "filtra pelos atributos e mostra os pedidos");
            var baratos = acha("salario=3000&ordem=4");
            foreach (object x in baratos) barato &= D(x)["salario"] == null ? (string)D(x)["clube"] == "-" : (int)D(x)["salario"] <= 3000;
            var valem = acha("valor=3000000&ordem=99&sexo=1");
            bool certo = true;
            int teto = 3000000;
            foreach (object x in valem) { certo &= (int)D(x)["valor"] <= teto; teto = (int)D(x)["valor"]; }
            Ok(valem.Count == 25 && certo && (int)D(valem[0])["valor"] == 3000000, "valor ate um limite, do maior para o menor");
            Ok((int)D(acha("ordem=99")[0])["valor"] == MapaMercado.ForaDoMercado, "quem o clube nao vende vem antes");
            var geral = Json(s, "api/reforcos?meus=1");
            Ok((int)geral["sexo"] == 2 && (int)geral["total"] == 190 && (int)Json(s, "api/reforcos?meus=1&sexo=1")["total"] == 200 && (int)Json(s, "api/reforcos?meus=1&sexo=3")["total"] == 10 && (string)D(acha("sexo=3")[0])["sexo"] == "feminino" && D(acha("sexo=2")[0])["sexo"] == null, "sem escolher, so o sexo do meu time");
            Ok((int)Json(s, "api/reforcos?meus=1&sexo=1&mercado=1")["total"] == 40 && (int)Json(s, "api/reforcos?meus=1&sexo=1&mercado=2")["total"] == 20, "a venda e para emprestimo");
            Ok(baratos.Count == 25 && barato && D(baratos[0])["salario"] == null, "salario ate um limite; sem clube passa");
            Ok((string)D(A(Json(s, "api/jogador?id=100&uid=1000&liga=-1")["medidas"])[0])["lugar"] == "", "sem ler a liga, compara com o elenco");
            r = Json(s, "api/liga");
            Ok(r.ContainsKey("quantos") && (int)r["quantos"] == 19 + Quantos - 2, "liga: 20 do rival, menos quem quase nao jogou, e o meu time");
            var outras = A(Json(s, "api/ligas")["linhas"]);
            Ok(outras.Count == 1 && (string)D(outras[0])["nome"] == "Premier League" && (string)D(outras[0])["pais"] == "Inglaterra" && (int)D(outras[0])["id"] == 80, "as outras ligas, sem a minha");
            r = Json(s, "api/liga?id=80");
            var nela = Json(s, "api/jogador?id=100&uid=1000&liga=80");
            Ok((int)r["quantos"] == 40 && string.Join(" ", A(nela["frases"]).ToArray()).Contains("desta liga: Premier League") && ((string)D(A(nela["medidas"])[0])["lugar"]).StartsWith("1º de "), "comparado com outra liga: " + string.Join(" ", A(nela["frases"]).ToArray()));
            Ok(((string)D(A(Json(s, "api/jogador?id=100&uid=1000&liga=-1")["medidas"])[0])["lugar"]).StartsWith("2º de "), "posicao na liga");
            r = Json(s, "api/comparar?a=100&b=102");
            var resumo = A(D(r["resumo"])["linhas"]);
            Ok(A(r["atributos"]).Count == 4 && ((string)A(r["curtos"])[0]).Length > 0 && (int)A(r["salarios"])[0] == 12000 && (string)D(resumo[resumo.Count - 1])["nome"] == "Contrato até" && ((string)r["frase"]).Contains("melhor em"), "comparacao de dois");
        }

        private static void Edicoes(Servidor s)
        {
            var f = Json(s, "api/editar?tipo=jogador&id=100&uid=1000");
            Ok((int)D(f["valores"])["Altura"] == 181 && D(f["bloqueios"]).ContainsKey("goleiro") && (string)D(f["infos"])["idade"] == "23" && (int)D(f["curada"])["Lesao0"] == 65539, "ficha para editar");
            int cod;
            Pedir(s, "api/editar?tipo=outro&id=1&uid=1", s.Chave, out cod);
            Ok(cod == 404, "tipo que nao existe");
            Func<string, int, int, object> muda = delegate(string campo, int de, int para) { return new Dictionary<string, object> { { "tipo", "jogador" }, { "id", 100 }, { "uid", 1000 }, { "mudancas", new[] { new Dictionary<string, object> { { "campo", campo }, { "de", de }, { "para", para } } } } }; };
            Ok(Enviar(s, "api/gravar", muda("Altura", 181, 190), null) == null && Enviar(s, "api/gravar", muda("Altura", 181, 190), "errada") == null && !gravados.ContainsKey("jogadorAltura"), "sem a chave nao grava");
            Pedir(s, "api/gravar", s.Chave, out cod);
            Ok(cod == 404, "gravar so por POST");
            semCopia = true;
            var r = Enviar(s, "api/gravar", muda("Altura", 181, 190), s.Chave);
            Ok(r.ContainsKey("semCopia") && !gravados.ContainsKey("jogadorAltura"), "sem copia do save, pergunta antes");
            var corpo = (Dictionary<string, object>)muda("Altura", 181, 190);
            corpo["semCopia"] = true;
            r = Enviar(s, "api/gravar", corpo, s.Chave);
            Ok(((string)r["gravado"]).StartsWith("Gravado") && (int)D(D(r["ficha"])["valores"])["Altura"] == 190 && (int)D(D(r["ficha"])["originais"])["Altura"] == 181, "gravou, e a ficha volta com o original");
            Ok(pedidos[pedidos.Count - 1] == "gravar\tjogador\t100\t1000\t1|Altura\t181\t190", "o pedido chega ao mod no formato certo");
            semCopia = false;
            int antes = pedidos.Count;
            Ok(((string)Enviar(s, "api/gravar", muda("Altura\t1\t2\nPA", 1, 2), s.Chave)["erro"]).Contains("não pode") && pedidos.Count == antes, "campo inventado nem chega ao mod");
            r = Enviar(s, "api/transferir", new Dictionary<string, object> { { "id", 100 }, { "uid", 1000 }, { "clube", 4000000000 } }, s.Chave);
            Ok((string)r["gravado"] == "Transferido." && pedidos[pedidos.Count - 1] == "transferir\t100\t1000\t4000000000\t0", "transferencia");
            recusa = "Não gravei: há uma partida em andamento";
            Ok((string)Enviar(s, "api/gravar", muda("Altura", 190, 180), s.Chave)["erro"] == "Não gravei: há uma partida em andamento.", "repassa por que nao gravou");
            recusa = null;

            Dictionary<string, object> v = D(Json(s, "api/editar?tipo=jogador&id=100&uid=1000")["valores"]), forte = new Dictionary<string, object>(v);
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) forte[Rotulos.Campos[i, 0]] = 100;
            Func<object, int> pede = delegate(object x) { return (int)Enviar(s, "api/conta", new Dictionary<string, object> { { "tipo", "jogador" }, { "desvio", "0.5" }, { "valores", x } }, s.Chave)["pede"]; };
            Ok(pede(forte) > pede(v) + 20 && pede(v) > 0, "CA recomendado sobe com os atributos: " + pede(v) + " e " + pede(forte));
            var e = D(Json(s, "api/editar?tipo=clube&id=-1&uid=0")["valores"]);
            AjusteNoCA(s, v);
            r = Enviar(s, "api/conta", new Dictionary<string, object> { { "tipo", "clube" }, { "valores", e }, { "novos", new Dictionary<string, object> { { "Gramado", 200 } } }, { "capacidade", 60000 } }, s.Chave);
            Ok((int)D(r["novos"])["Capacidade"] == 60000 && (int)D(r["novos"])["Sentados"] == 58750 && (int)D(r["novos"])["Gramado"] == 200, "capacidade leva os sentados e os limites junto");
            var t = D(Json(s, "api/atualizar")["tabelas"]);
            Ok(A(t["temas"]).Count == 5 && A(D(A(t["temas"])[0])["itens"]).Count == 15 && A(t["campos"]).Count == 3 && (int)A(D(t["limites"])["Altura"])[1] == 210, "tabelas da tela");
            var clausula = D(A(t["itensDoContrato"])[0]);
            Ok(A(t["itensDoContrato"]).Count >= 27 && (string)clausula["forma"] == "dinheiro" && (bool)clausula["vence"] && !(bool)clausula["bonus"] && A(t["tempos"]).Count == 16 && (int)A(A(t["tempos"])[0])[0] == 1 && !(bool)A(A(t["tempos"])[0])[3], "tipos de clausula e tempos de jogo");
            r = Enviar(s, "api/gravar", muda("Item0Valor", 5898, 6000), s.Chave);
            Ok(pedidos[pedidos.Count - 1].EndsWith("|Item0Valor\t5898\t6000") && ((string)Enviar(s, "api/gravar", muda("Lugares", 8, 9), s.Chave)["erro"]).Contains("não pode"), "grava uma clausula, e nao o tamanho da lista");
        }

        private static Ficha Meia(int pessoa, bool ofensivo, int gols)
        {
            var f = new Ficha { Nome = "M" + pessoa, Pessoa = pessoa, Grupo = 2, Ofensivo = ofensivo };
            f.N["Min"] = 900;
            f.N["Gols"] = gols;
            return f;
        }

        private static void Meias()
        {
            var r = new Retrato();
            foreach (Ficha f in new[] { Meia(1, true, 9), Meia(2, true, 3), Meia(3, false, 1), Meia(4, false, 1) }) { r.Fichas.Add(f); r.DoTime.Add(f); }
            var daLiga = new LigaLida { Fichas = new List<Ficha> { Meia(5, true, 5), Meia(6, true, 7), Meia(7, false, 0) } };
            daLiga.Fichas.AddRange(r.DoTime);
            Func<Ficha, int, bool, Dictionary<string, object>> um = delegate(Ficha f, int grupo, bool liga) { return (Dictionary<string, object>)Paineis.Jogador(r, f, grupo, liga ? daLiga : null); };
            Func<Dictionary<string, object>, string> gols = delegate(Dictionary<string, object> x) { var m = D(((List<object>)x["medidas"])[0]); return m["media"] + " " + m["lugar"]; };
            var d = um(r.Fichas[0], -1, false);
            Ok((int)d["grupo"] == 4 && (string)d["funcao"] == "Meia ofensivo" && gols(d) == "0,30 ", "meia ofensivo so com os ofensivos");
            Ok((int)um(r.Fichas[2], -1, false)["grupo"] == 2 && gols(um(r.Fichas[2], -1, false)) == "0,10 " && gols(um(r.Fichas[0], 2, false)) == "0,10 ", "volante so com volantes e meias; da para trocar");
            Ok(gols(um(r.Fichas[0], -1, true)) == "0,50 1º de 4", "os ofensivos da liga");
            Ok(gols(um(Meia(6, true, 7), -1, true)) == "0,57 2º de 4", "alguem da liga nao se compara com ele mesmo");
            foreach (Ficha f in r.Fichas) { f.Grupo = 1; f.Lateral = f.Ofensivo; f.Ofensivo = false; }
            var e = um(r.Fichas[0], -1, false);
            Ok((int)e["grupo"] == 5 && (string)e["funcao"] == "Lateral" && gols(e) == "0,30 ", "lateral so com laterais");
            e = um(r.Fichas[2], -1, false);
            Ok((int)e["grupo"] == 1 && (string)e["funcao"] == "Zagueiro" && gols(e) == "0,10 " && gols(um(r.Fichas[2], 5, false)) == "0,60 ", "zagueiro so com zagueiros; da para trocar");
        }

        private static readonly string PastaDasFotos = Path.Combine(Path.GetTempPath(), "TesteEditorFM27-fotos-" + System.Diagnostics.Process.GetCurrentProcess().Id);

        private static void FotosDeles(Servidor s)
        {
            string criados = Path.Combine(PastaDasFotos, "face", "newgan", "NG_Regens"), italia = Path.Combine(criados, "Italia"), reais = Path.Combine(PastaDasFotos, "face", "faces");
            Directory.CreateDirectory(italia);
            Directory.CreateDirectory(reais);
            try
            {
                const string Linha = "  <record from=\"{0}\" to=\"graphics/pictures/person/r-{1}/portrait\"/>\n";
                File.WriteAllText(Path.Combine(italia, "config.xml"), "<record>\n" + string.Format(Linha, "IT1", 11) + string.Format(Linha, "../segredo", 13) + string.Format(Linha, "IT9", 14) + "</record>");
                File.WriteAllBytes(Path.Combine(italia, "IT1.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(criados, "segredo.png"), new byte[] { 9 });
                File.WriteAllBytes(Path.Combine(reais, "face_11.png"), new byte[] { 2 });
                File.WriteAllBytes(Path.Combine(reais, "face_12.png"), new byte[] { 3 });
                Func<int, string> foto = delegate(int uid) { return (string)Json(s, "api/foto?uid=" + uid)["foto"]; };
                Ok(foto(12) == "data:image/png;base64,Aw==" && foto(11) == "data:image/png;base64,AQ==", "foto do real e do criado pelo jogo");
                Ok(Json(s, "api/foto?uid=12&pequena=1")["foto"] == null, "arquivo que nao e imagem nao vira foto pequena");
                using (var b = new System.Drawing.Bitmap(180, 200)) b.Save(Path.Combine(reais, "face_15.png"));
                string mini = (string)Json(s, "api/foto?uid=15&pequena=1")["foto"];
                using (var b = new System.Drawing.Bitmap(new MemoryStream(Convert.FromBase64String(mini.Substring(22))))) Ok(b.Width == 64 && b.Height == 64, "foto pequena");
                Ok(foto(10) == null && foto(13) == null && foto(14) == null, "sem foto, nome que sai da pasta e arquivo que falta");
                int cod;
                Pedir(s, "api/foto?uid=12", null, out cod);
                Ok(cod == 403, "foto so com a chave");
            }
            finally { Directory.Delete(PastaDasFotos, true); }
        }

        private static void Visual(Servidor s, string estrelas)
        {
            var tudo = Json(s, "api/atualizar");
            var e = A(tudo["elenco"]);
            var um = D(e[0]);
            Ok(e.Count == Quantos - 1 && (int)um["ca"] == 118 && (int)um["salario"] == 12000 && (int)um["fimAno"] == 2030 && (int)um["idade"] == 14 && (string)um["posicao"] == "M (C)", "elenco com CA, salario, contrato e idade");
            Ok(((int)um["natural"] >> 13 & 1) == 1 && ((int)D(e[3])["natural"] >> 13 & 1) == 0 && ((int)um["jogaEm"] >> 1 & 1) == 1, "posicoes do elenco na ordem das siglas");
            Ok((string)D(e[2])["emprestado"] == "Clube B" && um["emprestado"] == null && (bool)um["lesionado"] && !(bool)D(e[1])["lesionado"], "emprestado e lesionado no elenco");
            Ok((string)D(tudo["time"])["clube"] == "Clube A" && D(tudo["time"]).ContainsKey("formacao"), "dados do time para o inicio");
            var m = A(Json(s, "api/setores")["medias"]);
            Ok(m.Count == 4 && m[0] == null, "media da liga por setor: " + new JavaScriptSerializer().Serialize(m));

            Ok(A(tudo["favoritos"]).Count == 0 && A(Json(s, "api/favoritos")["linhas"]).Count == 0, "sem favoritos no comeco");
            var r = Enviar(s, "api/favorito", new Dictionary<string, object> { { "uid", 1002 }, { "sim", true } }, s.Chave);
            Ok(A(r["uids"]).Count == 1 && (string)D(A(Json(s, "api/favoritos")["linhas"])[0])["nome"] == "Jogador 2" && File.Exists(estrelas), "favorito guardado e lido de novo");
            Ok(A(Enviar(s, "api/favorito", new Dictionary<string, object> { { "uid", 1002 }, { "sim", false } }, s.Chave)["uids"]).Count == 0, "tira o favorito");
            File.WriteAllText(estrelas, "{estragado");
            Ok(A(Json(s, "api/favoritos")["linhas"]).Count == 0, "arquivo de favoritos estragado nao derruba");
            File.Delete(estrelas);
            Ok((int)D(A(Json(s, "api/pessoa?uid=1003")["linhas"])[0])["pessoa"] == 103 && A(Json(s, "api/pessoa?uid=77")["linhas"]).Count == 0, "acha pelo UID; quem nao existe fica de fora");

            var h = A(Json(s, "api/historico")["linhas"]);
            var ultimo = D(h[0]);
            Ok(h.Count == 5 && (string)ultimo["nome"] == "Jogador 2" && A(ultimo["mudancas"]).Count == 2 && (string)D(A(ultimo["mudancas"])[1])["campo"] == "Finishing" && Convert.ToInt32(D(A(ultimo["mudancas"])[1])["de"]) == 60, "historico do mais novo ao mais antigo, sem a linha estragada");
            Ok((string)D(h[1])["tipo"] == "comissao" && (string)D(h[2])["tipo"] == "clube" && Convert.ToInt32(D(A(D(h[2])["mudancas"])[0])["de"]) == -5 && (string)D(h[3])["nome"] == "Zé Açaí" && (string)D(A(D(h[4])["mudancas"])[0])["campo"] == "Clube", "historico separa jogador, clube, comissao e transferencia");

            Func<string, int> total = delegate(string q) { return (int)Json(s, "api/reforcos?" + q)["total"]; };
            Ok(total("caMax=60") < total("") && total("paMax=70") < total("") && total("meus=1") > total("") && total("posicoes=2&natural=1") == 0 && total("nome=" + Uri.EscapeDataString("acai") + "&meus=1") == 1, "filtros de maximo, natural, nome e o meu elenco");
            var medida = D(A(Json(s, "api/jogador?id=100&uid=1000")["medidas"])[0]);
            Ok((int)medida["ordem"] == 1 && (int)medida["supera"] == 100, "lugar e quanto supera dos colegas");
            var lugares = A(Json(s, "api/jogador?id=100&uid=1000")["lugares"]);
            Ok(lugares.Count == 3 && (int)D(lugares[1])["lugar"] == 1 && (string)D(lugares[1])["nome"] == "Gols" && A(Json(s, "api/jogador?id=102&uid=1002")["lugares"]).Count == 0, "lugar no elenco; emprestado fica de fora");
            int cod;
            string html = Pedir(s, "", null, out cod);
            foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(html, "(?:src|href)=\"/([^\"]+)\"")) { Pedir(s, x.Groups[1].Value, null, out cod); if (cod != 200) Ok(false, "falta o arquivo " + x.Groups[1].Value); }
        }

        private static bool fmAberto;
        private static readonly string Acima = new string((char)46, 2) + Path.DirectorySeparatorChar;

        private static void Escolhas(Servidor s, string pasta)
        {
            var p = Json(s, "api/preferencias");
            Ok(!(bool)p["legit"] && A(p["buscas"]).Count == 0, "modo legit desligado e sem buscas no comeco");
            string doWindows = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en";
            Ok((string)p["idioma"] == doWindows, "sem escolha, o idioma e o do Windows");
            Ok((string)Enviar(s, "api/preferencias", new Dictionary<string, object> { { "idioma", "en" } }, s.Chave)["idioma"] == "en" && (string)Enviar(s, "api/preferencias", new Dictionary<string, object> { { "idioma", "pt" } }, s.Chave)["idioma"] == "pt", "troca o idioma");
            Ok((string)Enviar(s, "api/preferencias", new Dictionary<string, object> { { "idioma", "<x>" } }, s.Chave)["idioma"] == doWindows, "idioma que nao existe volta para o do Windows");
            Enviar(s, "api/preferencias", new Dictionary<string, object> { { "idioma", "en" } }, s.Chave);
            Func<string, string> primeiro = delegate(string q) { var l = A(Json(s, q)["linhas"]); return (string)D(l[0])["nome"]; };
            string porCA = primeiro("api/buscar?nome=jogador");
            Enviar(s, "api/preferencias", new Dictionary<string, object> { { "legit", true } }, s.Chave);
            var salva = new Dictionary<string, object> { { "nome", "Pontas <b>" }, { "filtro", new Dictionary<string, object> { { "de", 18 }, { "atributos", new[] { new Dictionary<string, object> { { "campo", "Pace" }, { "min", 14 } } } } } } };
            p = Enviar(s, "api/preferencias", new Dictionary<string, object> { { "buscas", new[] { salva } } }, s.Chave);
            Ok((bool)p["legit"] && (string)D(A(p["buscas"])[0])["nome"] == "Pontas <b>" && (int)D(D(A(p["buscas"])[0])["filtro"])["de"] == 18 && (string)p["idioma"] == "en", "guarda o modo e as buscas sem perder um do outro");
            Ok(new Preferencias(Path.Combine(pasta, "preferencias.json")).Legit && !File.Exists(Path.Combine(pasta, "preferencias.json.novo")), "as escolhas valem na proxima abertura");
            var l1 = A(Json(s, "api/buscar?nome=jogador")["linhas"]);
            bool caro = true;
            int teto = int.MaxValue;
            foreach (object x in l1) if (D(x)["salario"] != null) { int v = (int)D(x)["salario"]; caro &= v <= teto; teto = v; } // sem clube nao mostra salario
            Ok(l1.Count == Procura.NaBusca && caro && teto > 15000, "no legit, o nome nao sai na ordem do CA");
            var r = Json(s, "api/reforcos?ca=140&pa=180&ordem=0&meus=1");
            Ok((int)r["total"] == (int)Json(s, "api/reforcos?meus=1&ordem=2")["total"], "no legit, CA e PA nao filtram");
            string idades = "", cas = "";
            foreach (object x in A(r["linhas"])) { idades += D(x)["idade"] + " "; cas += D(x)["pa"] + " "; }
            string[] em = idades.Trim().Split((char)32);
            bool cresce = true;
            for (int i = 1; i < em.Length; i++) cresce &= int.Parse(em[i - 1]) <= int.Parse(em[i]);
            Ok(cresce, "no legit, pedir a ordem do PA vira idade: " + idades);
            Ok((int)A(D(A(Json(s, "api/reforcos?meus=1&atributos=Pace:1,Finishing:1&ordem=7")["linhas"])[0])["atributos"])[1] == 20, "ordem por um atributo no legit");
            ComoOJogoMostra(s);
            Enviar(s, "api/preferencias", new Dictionary<string, object> { { "legit", false } }, s.Chave);
            Parecidos(s);
            int antes = 99;
            bool cai = true;
            foreach (object x in A(Json(s, "api/reforcos?meus=1&atributos=Pace:1,Finishing:1&ordem=5")["linhas"])) { int soma = (int)A(D(x)["atributos"])[0] + (int)A(D(x)["atributos"])[1]; cai &= soma <= antes; antes = soma; }
            Ok(cai && antes < 99, "ordem pela media dos atributos");
            Ok((int)Json(s, "api/reforcos?ca=140&meus=1")["total"] < 200 && primeiro("api/buscar?nome=jogador") == porCA, "desligado, volta como era");
            var muitas = new List<object>();
            for (int i = 0; i <= Preferencias.MaximoDeBuscas; i++) muitas.Add(salva);
            Ok(((string)Enviar(s, "api/preferencias", new Dictionary<string, object> { { "buscas", muitas } }, s.Chave)["erro"]).Contains("Apague") && A(Json(s, "api/preferencias")["buscas"]).Count == 1, "buscas demais: avisa e fica com as que tinha");
            var meu = new Dictionary<string, object> { { "nome", "Meu <i>" }, { "gol", false }, { "alvos", new Dictionary<string, object> { { "Pace", 17 } } } };
            var guardado = D(A(Enviar(s, "api/preferencias", new Dictionary<string, object> { { "modelos", new[] { meu } } }, s.Chave)["modelos"])[0]);
            Ok((string)guardado["nome"] == "Meu <i>" && (int)D(guardado["alvos"])["Pace"] == 17 && A(Json(s, "api/preferencias")["buscas"]).Count == 1, "guarda os modelos da pessoa sem perder as buscas");
            var demais = new List<object>();
            for (int i = 0; i <= Preferencias.MaximoDeModelos; i++) demais.Add(meu);
            Ok(((string)Enviar(s, "api/preferencias", new Dictionary<string, object> { { "modelos", demais } }, s.Chave)["erro"]).Contains("Apague") && A(Json(s, "api/preferencias")["modelos"]).Count == 1, "modelos demais: avisa e fica com os que tinha");
            File.WriteAllText(Path.Combine(pasta, "preferencias.json"), "{estragado");
            Ok(A(Json(s, "api/preferencias")["buscas"]).Count == 0, "arquivo de escolhas estragado nao derruba");
            int cod;
            Pedir(s, "api/preferencias", null, out cod);
            Ok(cod == 403, "escolhas so com a chave");
        }

        private static void Parecidos(Servidor s)
        {
            const string Q = "api/reforcos?meus=1&sexo=1&parecido=1060&pesos=Finishing:4,Pace:1&ordem=98";
            var r = Json(s, Q);
            int antes = 100;
            bool cai = true;
            foreach (object x in A(r["linhas"])) { int v = (int)D(x)["semelhanca"]; cai &= v <= antes && v >= Procura.Mais.MinimoParecido && D(x)["nome"].ToString() != "Jogador 60"; antes = v; }
            Ok(cai && A(r["linhas"]).Count == Procura.PorPagina && (int)D(A(r["linhas"])[0])["semelhanca"] >= 98 && (int)r["total"] < 60, "parecidos do mais para o menos, sem ele mesmo");
            Ok((int)Json(s, Q + "&valor=5000000&de=30")["total"] < (int)r["total"], "parecidos com filtro de idade e valor");
            Ok(((string)Json(s, Q.Replace("1060", "77"))["erro"]).Contains("Parecidos"), "quem nao esta no save nao serve de comparacao");
        }

        /// O modo legit com quem ainda nao foi observado.
        private static void ComoOJogoMostra(Servidor s)
        {
            Func<object, int> numero = delegate(object x) { return int.Parse(((string)D(x)["nome"]).Substring(8)); };
            var r = Json(s, "api/reforcos?sexo=1&atributos=Finishing:15&ordem=6");
            bool sabe = true, faixa = false, abaixo = false;
            foreach (object x in A(r["linhas"]))
            {
                int n = numero(x);
                object v = A(D(x)["atributos"])[0];
                sabe &= n % 4 != 2;
                var f = v as System.Collections.ArrayList;
                if (f != null) { faixa = true; sabe &= n % 4 == 1 && (int)f[1] >= 15; abaixo |= Memoria.Exibido(n % 101) < 15; } else sabe &= (int)v >= 15;
            }
            Ok(sabe && faixa && r["conferidos"] == null, "no legit, o filtro usa o que o jogo mostra e deixa de fora quem ele nao mostra");
            Ok(abaixo || (int)Json(s, "api/reforcos?sexo=1&atributos=Finishing:4&ordem=6")["total"] > 0, "a faixa que alcanca o pedido entra");
            const string Q = "api/reforcos?sexo=1&pesos=Finishing:4,Pace:1&ordem=98&parecido=";
            Ok(((string)Json(s, Q + "1102")["erro"]).Contains("olheiro"), "no legit, nao compara com quem o jogo nao mostra");
            var p = A(Json(s, Q + "1140")["linhas"]);
            bool conhecidos = p.Count > 0;
            foreach (object x in p) conhecidos &= numero(x) % 4 != 2;
            Ok(conhecidos, "parecidos no legit so com quem o jogo mostra");
            var ficha = Json(s, "api/editar?tipo=jogador&id=201&uid=1101");
            Ok(!D(ficha["valores"]).ContainsKey("Pace") && (string)D(ficha["vistos"])["Pace"] == "8 a 13" && D(ficha["valores"]).ContainsKey("CA"), "no legit, a ficha de fora mostra a faixa e nao manda o numero");
            Ok(D(Json(s, "api/editar?tipo=jogador&id=200&uid=1100")["vistos"]).Count == 0 && !Json(s, "api/editar?tipo=jogador&id=102&uid=1002").ContainsKey("vistos"), "quem foi observado e o elenco ficam inteiros");
            var duelo = Json(s, "api/comparar?a=200&b=201");
            string textos = "";
            foreach (object b in A(duelo["atributos"])) foreach (object l in A(D(b)["linhas"])) textos += " " + string.Join("|", (string[])A(D(l)["textos"]).ToArray(typeof(string)));
            Ok(textos.Contains("10|8 a 13") && ((string)duelo["frase"]).Contains("o bastante"), "no legit, a comparacao tambem usa as faixas");
        }

        private static Evolucao.Foto Foto(string dia, int valor)
        {
            var f = new Evolucao.Foto { dia = dia };
            f.j["1000"] = Array.ConvertAll(Evolucao.Campos, delegate(string c) { return valor; });
            return f;
        }

        private static string Dias(List<Evolucao.Foto> f) { return string.Join(" ", f.ConvertAll(delegate(Evolucao.Foto x) { return x.dia.Substring(2); }).ToArray()); }

        private static void Crescimento(Servidor s, string pasta)
        {
            var l = new List<Evolucao.Foto>();
            foreach (string d in new[] { "2027-01-01", "2027-01-03", "2027-01-05", "2027-01-09", "2027-01-10" }) Evolucao.Juntar(l, Foto(d, 50));
            Ok(Dias(l) == "27-01-01 27-01-09 27-01-10", "um retrato por semana, mais o ultimo: " + Dias(l));
            Evolucao.Juntar(l, Foto("2027-01-09", 60));
            Ok(Dias(l) == "27-01-01 27-01-09" && l[1].j["1000"][0] == 60, "voltou o save: o futuro sai, e o dia repetido e trocado");
            foreach (string d in new[] { "2027-01-20", "2027-02-10", "2028-06-01" }) Evolucao.Juntar(l, Foto(d, 50));
            Ok(Dias(l) == "27-01-01 27-02-10 28-06-01", "os antigos ficam mais espacados: " + Dias(l));

            string arquivo = Path.Combine(pasta, "evolucao", "meu save.json");
            var r = Json(s, "api/evolucao");
            Ok(File.Exists(arquivo) && A(r["dias"]).Count == 1 && (string)A(r["dias"])[0] == "2027-06-13" && D(r["j"]).Count == Quantos - 1, "cada leitura guarda o retrato do dia");
            // Feito por outra versao do app, com os campos em outra ordem.
            File.WriteAllText(arquivo, "{\"campos\":[\"CA\",\"Finishing\"],\"fotos\":[{\"dia\":\"2027-05-01\",\"j\":{\"1000\":[111,44]}},{\"dia\":\"2028-01-01\",\"j\":{}},{\"dia\":\"xx\",\"j\":{}}]}");
            Json(s, "api/atualizar");
            r = Json(s, "api/evolucao");
            var dele = A(D(r["j"])["1000"]);
            var campos = A(r["campos"]);
            Ok(A(r["dias"]).Count == 2 && (int)A(dele[0])[campos.IndexOf("CA")] == 111 && (int)A(dele[0])[campos.IndexOf("Finishing")] == 44 && (int)A(dele[0])[campos.IndexOf("Pace")] == 0 && (int)A(dele[1])[campos.IndexOf("CA")] == 118 && A(D(r["j"])["1004"])[0] == null, "junta com os retratos antigos, pelo nome do atributo");
            File.WriteAllText(arquivo, "{estragado");
            Json(s, "api/atualizar");
            Ok(A(Json(s, "api/evolucao")["dias"]).Count == 1, "arquivo da evolucao estragado: comeca de novo");
            var um = D(A(Json(s, "api/atualizar")["elenco"])[0]);
            Ok(A(um["atributos"]).Count == Rotulos.Buscaveis.Length && (int)A(um["familiar"])[13] == 20, "atributos e posicoes do elenco para a escalacao");
        }

        private static Album.Pagina Pag(string ano) { return new Album.Pagina { ano = ano, time = 9 }; }

        private static Retrato Hoje(string temporada, string dia, int jogos, int doJogador)
        {
            var r = new Retrato { Temporada = temporada, Uid = 9, Hoje = DateTime.Parse(dia), Save = "x" };
            r.Time["GamesPlayedThisSeason"] = jogos.ToString();
            var f = new Ficha { Nome = "Um", Grupo = 3 };
            f.N["J"] = doJogador;
            r.Fichas.Add(f); r.Uids.Add(1); r.Pessoas.Add(1); r.Idades.Add("20"); r.Valores.Add(null);
            return r;
        }

        private static string Paginas(Album.Arquivo a) { return string.Join(" ", a.paginas.ConvertAll(delegate(Album.Pagina p) { return p.ano + ":" + p.jogos + ":" + (p.j.Count == 0 ? 0 : p.j[0].jogos); }).ToArray()); }

        private static void OAlbum(Servidor s, string pasta)
        {
            // Os titulos de verdade da Cultural Leonesa no save de teste, com a conta que o jogo da para cada temporada.
            var ganhos = new List<Album.Trofeu>();
            Action<string, uint, int[]> g = delegate(string n, uint u, int[] anos) { ganhos.Add(new Album.Trofeu { Nome = n, Uid = u, Anos = new List<int>(anos) }); };
            g("Champions", 1301394, new[] { 2033, 2034, 2035 }); g("Liga", 67, new[] { 2034, 2035 }); g("Supercopa da Europa", 1301397, new[] { 2033, 2034, 2035 }); g("Copa", 1301422, new[] { 2033, 2034, 2035 });
            g("Liga 2", 68, new[] { 1955 }); g("Intercontinental", 2000321669, new[] { 2033, 2034, 2035 }); g("Supercopa", 1301423, new[] { 2035, 2036 }); g("Grupo I", 2000048844, new[] { 2025, 2027 });
            var ps = new List<Album.Pagina> { Pag("2026/27"), Pag("2032/33"), Pag("2033/34"), Pag("2034/35"), Pag("2035/36") };
            int[] certos = { 1, 2, 5, 6, 3 };
            Album.Repartir(ganhos, ps, delegate(Album.Pagina p) { return certos[ps.IndexOf(p)]; });
            Ok(string.Join(" ", ps.ConvertAll(delegate(Album.Pagina p) { return p.titulos.Count.ToString(); }).ToArray()) == "1 2 5 6 3" && string.Join(",", ps[4].titulos.ToArray()) == "Supercopa da Europa,Intercontinental,Supercopa" && ps[0].titulos[0] == "Grupo I", "titulos na temporada certa");
            // Uma taca de agosto que o app nao conhece: a conta do jogo diz que ela e do comeco.
            ganhos.Clear(); g("Liga", 1, new[] { 2035 }); g("De agosto", 2, new[] { 2035 });
            ps = new List<Album.Pagina> { Pag("2034/35"), Pag("2035/36") };
            Album.Repartir(ganhos, ps, delegate(Album.Pagina p) { return 1; });
            Ok(ps[0].titulos.Count == 1 && ps[1].titulos.Count == 1, "taca desconhecida vai para onde a conta fecha");
            ganhos.Clear(); g("Serie A", 1, new[] { 2035 });
            ps = new List<Album.Pagina> { Pag("2034"), Pag("2035") };
            Album.Repartir(ganhos, ps, delegate(Album.Pagina p) { return p.ano == "2035" ? 1 : 0; });
            Ok(ps[0].titulos.Count == 0 && ps[1].titulos.Count == 1 && Album.Comeco("2035") == 2035 && Album.Comeco("35-36") == 0, "temporada de um ano so");

            var a = new Album.Arquivo();
            Album.Juntar(a, Hoje("2035/36", "2036-05-20", 50, 40));
            Album.Juntar(a, Hoje("2036/37", "2036-07-05", 50, 40));
            Ok(Paginas(a) == "2035/36:50:40", "virou a temporada e os numeros ainda sao da antiga: " + Paginas(a));
            Album.Juntar(a, Hoje("2036/37", "2036-07-20", 0, 0));
            Album.Juntar(a, Hoje("2036/37", "2036-07-21", 1, 0));
            Ok(Paginas(a) == "2035/36:50:40", "so amistoso ainda nao abre a pagina: " + Paginas(a));
            Album.Juntar(a, Hoje("2036/37", "2036-08-20", 2, 2));
            Ok(Paginas(a) == "2035/36:50:40 2036/37:2:2", "a temporada nova comeca outra pagina: " + Paginas(a));
            Album.Juntar(a, Hoje("2035/36", "2036-06-29", 0, 0));
            Ok(Paginas(a) == "2035/36:50:40", "voltou o save: a temporada que nao comecou sai");
            Album.Juntar(a, Hoje("2035/36", "2036-07-10", 1, 1));
            Ok(Paginas(a) == "2035/36:50:40", "numeros zerados antes da virada nao apagam a temporada");
            Album.Juntar(a, Hoje("2035/36", "2035-12-01", 20, 15));
            Ok(Paginas(a) == "2035/36:20:15", "voltou para o meio da temporada: vale o de agora");

            string arquivo = Path.Combine(pasta, "album", "meu save.json");
            Json(s, "api/atualizar");
            Ok(File.Exists(arquivo), "cada leitura guarda a temporada de agora");
            Func<string, int, Dictionary<string, object>> pag = delegate(string chave, int i) { return D(A(Json(s, "api/album")["paginas"])[i]); };
            var r = Json(s, "api/album");
            var l = A(r["paginas"]);
            Ok(l.Count == 3 && (string)D(l[0])["ano"] == "2026/27" && (bool)D(l[0])["aberta"] && !(bool)D(l[1])["aberta"] && (int)D(l[0])["jogos"] == 20 && (int)D(l[1])["posicao"] == 2 && (int)D(l[2])["posicao"] == 1 && (string)D(l[2])["liga"] == "Liga 2", "uma pagina por temporada do tecnico, sem a selecao");
            Ok(string.Join(",", A(D(l[2])["titulos"]).ToArray()) == "Liga 2" && A(D(l[1])["titulos"]).Count == 2 && A(D(l[0])["titulos"]).Count == 0, "titulos pelo que o jogo conta");
            Func<Dictionary<string, object>, int, Dictionary<string, object>> dele = delegate(Dictionary<string, object> p, int uid) { foreach (object o in A(p["j"])) if (Convert.ToInt64(D(o)["uid"]) == uid) return D(o); return null; };
            var z = dele(D(l[2]), 1000);
            Ok((int)z["jogos"] == 20 && Convert.ToInt64(z["taxa"]) == 5000000 && (bool)z["liga"] && (int)z["idade"] == 12 && Convert.ToDouble(z["nota"]) == 7.15 && Convert.ToInt64(dele(D(l[1]), 1000)["taxa"]) == -1 && Convert.ToInt64(dele(D(l[2]), 1004)["taxa"]) == 0, "historico do jogador, com a idade da epoca e quanto custou ao chegar");
            Ok(dele(D(l[2]), 1008) == null && dele(D(l[1]), 1080) != null && dele(D(l[1]), 1095) != null && dele(D(l[1]), 1001) == null, "quem nao jogou fica de fora; base e idolos entram");
            Ok(dele(D(l[0]), 1002) == null && !(bool)dele(D(l[0]), 1000)["liga"], "emprestado nao entra na de agora; ela conta todos os jogos");
            Ok(dele(D(l[1]), 1192) == null, "ex-jogador so depois de chamado");
            z = dele(D(l[1]), 1000);
            Ok((int)z["jogos"] == 44 && (int)z["gols"] == 31 && Convert.ToDouble(z["nota"]) == 7.51 && (int)z["assist"] == 2 && (bool)z["tudo"] && !(bool)dele(D(l[2]), 1000)["tudo"], "os principais contam todas as competicoes, com as assistencias da liga");
            z = dele(D(l[1]), 1851);
            Ok((int)z["jogos"] == 38 && (int)z["grupo"] == 0 && (int)z["joga"] == 1 && (string)z["nome"] == "Parou Já" && (int)dele(D(l[1]), 1850)["jogos"] == 40 && dele(D(l[2]), 1850) != null, "quem parou ou foi vendido entra sozinho, e o vendido tambem nas outras temporadas");
            string onze = "";
            foreach (object o in A(D(l[1])["onze"])) onze += D(o)["uid"] + ":" + D(o)["pos"] + ":" + D(o)["lado"] + " ";
            Ok(onze.Trim() == "1851:0:0 1000:1:1 1850:1:-1" && A(D(l[2])["onze"]).Count == 0 && A(D(l[0])["onze"]).Count == 0, "o time que o jogo guardou, so da temporada que ele tem");
            foreach (int[] x in new[] { new[] { 1, 0 }, new[] { 4, 2 }, new[] { 8, 3 }, new[] { 16, 1 }, new[] { 32, 4 }, new[] { 64, 5 }, new[] { 128, 6 }, new[] { 1049600, 7 }, new[] { 256, 8 }, new[] { 512, 9 }, new[] { 8192, 10 }, new[] { 2048, 11 }, new[] { 4096, 12 }, new[] { 16384, 13 }, new[] { 0, -1 } })
                if (Album.Posicao(x[0]) != x[1]) Ok(false, "posicao " + x[0] + " deu " + Album.Posicao(x[0]));
            var volta = new Album.Arquivo();
            volta.paginas.Add(new Album.Pagina { ano = "2035/36", time = 9, onze = new List<Album.Vaga> { new Album.Vaga() }, j = new List<Album.Jogador> { new Album.Jogador { uid = 5, jogos = 60, liga = true, tudo = true } } });
            Album.Juntar(volta, Hoje("2035/36", "2036-01-10", 20, 15));
            Ok(volta.paginas[0].onze.Count == 0 && Paginas(volta) == "2035/36:20:15", "voltou para antes do fim da temporada: o time guardado sai");
            pedidos.Clear();
            Ok(A(D(A(Json(s, "api/album")["paginas"])[1])["j"]).Count == A(D(l[1])["j"]).Count && !pedidos.Exists(delegate(string x) { return x.Contains("CareerStatsPerSeason") || x.Contains("@2025@"); }), "quem ja foi lido nesta temporada nao e perguntado de novo");
            Enviar(s, "api/album", new Dictionary<string, object> { { "uid", 1192 }, { "sim", true } }, s.Chave);
            r = Json(s, "api/album");
            Ok((string)D(A(r["chamados"])[0])["nome"] == "Jogador 192" && (int)D(A(r["chamados"])[0])["temporadas"] > 0 && dele(D(A(r["paginas"])[1]), 1192) != null, "chama pelo nome quem ja saiu");
            Enviar(s, "api/album", new Dictionary<string, object> { { "uid", 1192 }, { "sim", false } }, s.Chave);
            Ok(A(Json(s, "api/album")["chamados"]).Count == 0 && dele(pag("", 1), 1192) == null, "e tira");
            Func<string, uint, string, Dictionary<string, object>> escrever = delegate(string ano, uint time, string texto) { return Enviar(s, "api/album", new Dictionary<string, object> { { "ano", ano }, { "time", time }, { "texto", texto } }, s.Chave); };
            escrever("2025/26", 9, " Gol aos 93 <b>\n\"que noite\" ");
            Json(s, "api/atualizar");
            Ok((string)pag("", 1)["lembranca"] == "Gol aos 93 <b>\n\"que noite\"" && (string)pag("", 2)["lembranca"] == "", "a lembranca fica na temporada dela");
            Ok(escrever("1990/91", 9, "x").ContainsKey("erro") && escrever("2025/26", 9, new string('x', Album.MaximoDaLembranca + 1)).ContainsKey("erro"), "recusa temporada que nao existe e texto grande demais");
            escrever("2025/26", 9, "");
            Ok((string)pag("", 1)["lembranca"] == "", "apagar o texto apaga a lembranca");
            File.WriteAllText(arquivo, "{estragado");
            Ok(A(Json(s, "api/album")["paginas"]).Count == 3, "arquivo do album estragado: refaz com o que o jogo sabe");
            processa = 0;
            Ok(((string)Json(s, "api/album")["erro"]).Contains("passando os dias"), "com os dias passando nao le o album");
            processa = -1;
        }

        private static void Salvar(string arquivo, string texto, int dia)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            File.WriteAllText(arquivo, texto);
            File.SetLastWriteTime(arquivo, new DateTime(2026, 12, dia, 10, 20, 30));
        }

        private static void VoltarOSave(Servidor s, string doFM)
        {
            string jogos = Path.Combine(doFM, "games"), copias = Path.Combine(doFM, "backups do editor"), save = Path.Combine(jogos, "meu (save).fm"), copia = "meu (save) (antes do editor 2026-12-10 10h20m30).fm";
            Ok(A(Json(s, "api/copias")["linhas"]).Count == 0, "sem copias ainda");
            Salvar(save, "de agora", 20);
            Salvar(Path.Combine(jogos, "outro.fm"), "outro", 20);
            Salvar(Path.Combine(copias, copia), "antigo", 10);
            Salvar(Path.Combine(copias, "meu (save) (teste meu).fm"), "nao e do mod", 11);
            Salvar(Path.Combine(copias, "outro (antes do editor 2026-12-20 10h20m30).fm"), "outro", 20);
            var l = A(Json(s, "api/copias")["linhas"]);
            Ok(l.Count == 2 && (string)D(l[1])["save"] == "meu (save)" && (string)D(l[1])["quando"] == "2026-12-10 10:20" && (string)D(l[1])["agora"] == "2026-12-20 10:20" && !(bool)D(l[1])["igual"] && (bool)D(l[0])["igual"], "lista so as copias do mod, com a hora de cada uma");
            Func<string, Dictionary<string, object>> voltar = delegate(string a) { return Enviar(s, "api/voltar", new Dictionary<string, object> { { "arquivo", a } }, s.Chave); };
            fmAberto = true;
            Ok(((string)voltar(copia)["erro"]).Contains("Feche o FM") && File.ReadAllText(save) == "de agora", "com o FM aberto nao volta");
            fmAberto = false;
            Ok(voltar(Acima + "games" + Path.DirectorySeparatorChar + "outro.fm").ContainsKey("erro") && voltar("meu (save) (teste meu).fm").ContainsKey("erro") && voltar(Acima + "x (antes do editor 2026-12-10 10h20m30).fm").ContainsKey("erro") && voltar(null).ContainsKey("erro"), "so volta o que esta na lista");
            Ok(((string)voltar("outro (antes do editor 2026-12-20 10h20m30).fm")["erro"]).Contains("já está"), "igual ao de agora: nao faz nada");
            var r = voltar(copia);
            string guardado = Path.Combine(copias, (string)r["guardado"]);
            Ok(File.ReadAllText(save) == "antigo" && File.GetLastWriteTime(save).Day == 10 && File.ReadAllText(guardado) == "de agora" && File.GetLastWriteTime(guardado).Day == 20 && File.Exists(Path.Combine(copias, copia)) && Directory.GetFiles(jogos).Length == 2, "voltou o save, e o de antes ficou guardado");
            l = A(Json(s, "api/copias")["linhas"]);
            Ok(l.Count == 3 && (bool)D(l[2])["igual"], "o trocado entra na lista");
            Thread.Sleep(1100); // o nome leva os segundos
            r = voltar(Path.GetFileName(guardado));
            Ok(File.ReadAllText(save) == "de agora" && File.ReadAllText(Path.Combine(copias, (string)r["guardado"])) == "antigo", "da para se arrepender");
            Thread.Sleep(1100);
            Salvar(save, "terceiro", 22);
            voltar(copia);
            int trocados = Directory.GetFiles(copias, "*antes de voltar*").Length;
            Ok(trocados == Copias.Trocados && File.Exists(Path.Combine(copias, copia)) && File.ReadAllText(Path.Combine(jogos, "outro.fm")) == "outro", "guarda so os ultimos trocados: " + trocados);
            using (new FileStream(save, FileMode.Open, FileAccess.Read, FileShare.None))
                Ok(voltar(Path.GetFileName(Directory.GetFiles(copias, "*antes de voltar*")[0])).ContainsKey("erro"), "save preso por outro programa: avisa");
            Ok(File.ReadAllText(save) == "antigo" && Directory.GetFiles(jogos).Length == 2, "e o save fica como estava");
        }

        /// Para olhar as telas: retratos dos ultimos meses e copias de um save.
        private static void Exemplos(string pasta, string doFM)
        {
            var a = new Evolucao.Arquivo { campos = new List<string>(Evolucao.Campos) };
            for (int d = 400; d > 0; d -= 21)
            {
                var f = new Evolucao.Foto { dia = new DateTime(2027, 6, 13).AddDays(-d).ToString("yyyy-MM-dd") };
                for (uint u = 1000; u < 1080; u++)
                {
                    if (u % 9 == 0 && d > 90) continue;
                    var v = Memorizado(u);
                    int passo = (int)(u % 5) - 1;
                    f.j[u.ToString()] = Array.ConvertAll(Evolucao.Campos, delegate(string c) { int n; return v.TryGetValue(c, out n) ? Math.Max(1, c == "PA" ? n : n - passo * d / (c == "CA" ? 60 : 40 + c.Length * 9)) : 0; });
                }
                a.fotos.Add(f);
            }
            Arquivos.Escrever(Path.Combine(pasta, "evolucao", "meu save.json"), a);
            Salvar(Path.Combine(doFM, "games", "meu save.fm"), "x", 24);
            foreach (int d in new[] { 12, 20, 24 }) Salvar(Path.Combine(doFM, "backups do editor", "meu save (antes do editor 2026-12-" + d + " 10h20m30).fm"), "x", d);
            Salvar(Path.Combine(doFM, "backups do editor", "outro (antes de voltar 2026-12-20 10h20m30).fm"), "x", 20);
        }

        private static Dictionary<string, object> D(object o) { return (Dictionary<string, object>)o; }
        private static System.Collections.ArrayList A(object o) { return (System.Collections.ArrayList)o; }

        private static int Main(string[] args)
        {
            if (args[0] == "medir") return Medir(args.Length > 1);
            string nome = "TesteEditorFM27-" + System.Diagnostics.Process.GetCurrentProcess().Id, build = Mapa.Carregar(Path.Combine(args[0], "mapa.json")).Build;
            var memoria = new MemoriaDeMentira { Reais = Mapas.Carregar(args[0], build) };
            string pasta = Path.Combine(Path.GetTempPath(), nome), estrelas = Path.Combine(pasta, "favoritos.json"), doFM = Path.Combine(pasta, "fm");
            Directory.CreateDirectory(pasta);
            string doMod = Path.Combine(pasta, "mod"), eu = System.Reflection.Assembly.GetExecutingAssembly().Location;
            Directory.CreateDirectory(doMod);
            foreach (string a in Directory.GetFiles(args[0], "mapa*.json"))
                File.WriteAllText(Path.Combine(doMod, Path.GetFileName(a)), "{\"build\": \"" + (a.EndsWith("mapa-clube.json") || a.EndsWith("mapa-ca.json") ? "velho" : "teste") + "\"}");
            var canal = new Canal(nome);
            var s = new Servidor(canal, memoria, pasta, new Fotos(PastaDasFotos), new Copias(doFM, delegate { return fmAberto; }), new Refazer(canal, delegate { return doMod; }, delegate { return new System.Diagnostics.ProcessStartInfo(eu, "medir" + (args.Length > 1 ? " devagar" : "")); }));
            if (args.Length > 1)
            {
                olhar = true;
                Exemplos(pasta, doFM);
                Console.WriteLine(s.Endereco + "#" + s.Chave);
                ModDeMentira(nome);
            }
            int cod;
            Ok(((string)Json(s, "api/estado")["erro"]).Length > 0, "sem o mod, diz o que fazer");

            var t = new Thread(delegate() { ModDeMentira(nome); });
            t.IsBackground = true;
            t.Start();
            Thread.Sleep(100);
            Ok((string)Json(s, "api/estado")["mod"] == "9.9", "liga quando o mod aparece");
            Pedir(s, "api/estado", null, out cod);
            Ok(cod == 403, "sem a chave nao responde");
            Pedir(s, "api/atualizar", "errada", out cod);
            Ok(cod == 403, "com a chave errada nao responde");
            Ok(Pedir(s, "", null, out cod).Contains("app.js") && cod == 200 && !Pedir(s, "", null, out cod).Contains(s.Chave), "entrega a tela, sem a chave dentro");
            Pedir(s, "api/jogador?id=100&uid=1000", s.Chave, out cod);
            Ok(cod == 404, "jogador antes de ler: 404");

            Dictionary<string, object> r = Json(s, "api/atualizar");
            Ok((string)r["save"] == "meu save" && (string)r["dia"] == "13/06/2027", "nome do save e data");
            Ok(maiorPedido > 2000 && maiorPedido <= 3000, "divide os pedidos grandes: " + maiorPedido);
            Ok(memoria.Uids[1] == uint.MaxValue - 1, "UID negativo vira o numero certo");
            var time = D(r["time"]);
            Ok(string.Join("", A(time["forma"]).ToArray()) == "VED", "ultimos jogos");
            string leitura = string.Join(" ", A(time["leitura"]).ToArray());
            Ok(leitura.Contains("de 1 jogador;") && !leitura.Contains("função de cada"), "avisa de quem nao respondeu");
            Ok((string)A(A(time["destaques"])[1])[1] == "<b>Aço & Cia</b>", "artilheiro, com acento e sinais");
            Ok(A(time["destaques"]).Count == 5 && (string)A(A(time["por90"])[0])[0] == "Participa em gols", "destaques separados dos por 90 minutos");
            var linhas = A(D(r["jogadores"])["linhas"]);
            Ok(linhas.Count == Quantos - 1, "um jogador por linha");
            Ok((string)D(linhas[5])["nome"] == "Xará, 20 anos, M (C)" && (string)D(linhas[6])["nome"] == "Xará, 21 anos, M (C)" && (string)D(linhas[7])["nome"] == "Jogador 8", "nome repetido ganha idade e posicao");
            Ok((string)D(linhas[2])["funcao"] == "Emprestado" && (string)D(linhas[0])["funcao"] == "Atacante" && (string)D(linhas[3])["funcao"] == "Zagueiro", "funcao e emprestado");
            Ok(A(D(linhas[4])["v"])[7] == null && A(D(linhas[0])["v"])[7] != null && Convert.ToDouble(A(D(linhas[0])["v"])[4]) == 7.12, "taxa so com 90 minutos; nota cortada");

            var f = Json(s, "api/jogador?id=100&uid=1000");
            var gols = D(A(f["medidas"])[0]);
            Ok((string)gols["dele"] == "1,00" && (string)gols["media"] == "0,20" && (string)gols["dif"] == "+400%" && (int)gols["juizo"] == 1 && Convert.ToDouble(gols["parte"]) == 1, "comparacao com os colegas");
            Ok((int)Json(s, "api/jogador?id=100&uid=1000&grupo=1")["grupo"] == 1 && (int)Json(s, "api/jogador?id=100&uid=1000&grupo=9")["grupo"] == 3, "troca o grupo da comparacao");
            Ok(((string)A(Json(s, "api/jogador?id=103&uid=1003")["frases"])[0]).Contains("não jogou"), "quem nao jogou");
            Ok(((string)Json(s, "api/jogador?id=9999&uid=5")["erro"]).Contains("Atualizar"), "jogador que nao existe, ou que virou outro");
            f = Json(s, "api/jogador?id=700&uid=1600");
            Ok((string)f["funcao"] == "Atacante" && A(f["medidas"]).Count > 10 && A(f["lugares"]).Count == 0 && Convert.ToDouble(f["nota"]) == 7.12 && ((string)A(f["frases"])[2]).StartsWith("A média é destes do seu elenco"), "jogador de outro clube contra o meu elenco");
            Meias();
            FotosDeles(s);

            Procurar(s);
            Edicoes(s);
            Visual(s, estrelas);
            Escolhas(s, pasta);
            OTreino(s);
            AFornada(s, memoria);
            OsTimes(s, Json(s, "api/atualizar"));
            Crescimento(s, pasta);
            OAlbum(s, pasta);
            string onde;
            int ocupada = new Uri(s.Endereco).Port, tentativa = 0;
            var outro = Servidor.Ouvir(delegate { return tentativa++ < 3 ? ocupada : ocupada > 60000 ? ocupada - tentativa : ocupada + tentativa; }, out onde);
            Ok(tentativa >= 4 && outro.IsListening && onde != s.Endereco, "porta em uso: tenta outra");
            outro.Close();
            VoltarOSave(s, doFM);
            OsMapas(s, doMod);
            string solto = Path.Combine(pasta, "solto"), doPacote = Path.Combine(solto, "medidor");
            Directory.CreateDirectory(Path.Combine(doPacote, "_tools"));
            File.WriteAllText(Path.Combine(doPacote, @"_tools\refazer_mapas.py"), "");
            Ok(Refazer.DoProjeto(solto) == null, "medidor sem o Python dele: nao serve");
            Directory.CreateDirectory(Path.Combine(doPacote, "python"));
            File.WriteAllText(Path.Combine(doPacote, @"python\python.exe"), "");
            Ok(Refazer.DoProjeto(solto).FileName == Path.Combine(doPacote, @"python\python.exe") && Refazer.DoProjeto(solto).WorkingDirectory == doPacote, "no pacote, usa o Python que vem junto");

            recusa = "o jogo ainda não terminou de carregar";
            Ok((string)Json(s, "api/atualizar")["erro"] == "O jogo ainda não terminou de carregar.", "repassa a recusa do mod");
            recusa = null;
            semElenco = true;
            Ok(((string)Json(s, "api/atualizar")["erro"]).Contains("elenco"), "sem clube, explica");
            semElenco = false;
            processa = 0;
            Ok(((string)Json(s, "api/atualizar")["erro"]).Contains("passando os dias"), "jogo passando os dias: nao le");
            processa = 1;
            Ok(((string)Json(s, "api/atualizar")["erro"]).Contains("passando os dias"), "comecou a andar no meio da leitura: descarta");
            semTime = true;
            Ok(((string)Json(s, "api/atualizar")["erro"]).Contains("números do time"), "resposta pela metade nao vira tela");
            semTime = false;
            caiu = true;
            Ok(Json(s, "api/atualizar").ContainsKey("erro"), "o mod caiu no meio");
            Thread.Sleep(100);
            memoria.Motivo = "motivo tal";
            r = Json(s, "api/atualizar");
            Ok(string.Join(" ", A(D(r["time"])["leitura"]).ToArray()).Contains("motivo tal") && (string)D(A(D(r["jogadores"])["linhas"])[0])["funcao"] == "-", "volta sozinho; sem a memoria, diz o motivo");
            Ok(Json(s, "api/buscar?nome=jogador").ContainsKey("erro") && Json(s, "api/reforcos").ContainsKey("total"), "busca sem a memoria explica");
            Directory.Delete(pasta, true);
            Console.WriteLine(falhas == 0 ? "App certo" : falhas + " falhas");
            return falhas == 0 ? 0 : 1;
        }
    }
}