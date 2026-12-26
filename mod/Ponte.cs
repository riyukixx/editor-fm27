// A ponte com o app (app\): recebe perguntas por um canal local do Windows e devolve o que o jogo responde. Os pedidos de edicao
// (abrir, gravar, transferir) vao para Gravador.cs, que confere tudo de novo antes de escrever, e os de treino para Treino.cs.
// O canal so aceita o mesmo usuario do Windows e nao passa pela rede.
// Pedido: uma pergunta por linha, no formato de Perguntas.cs, e uma linha vazia no fim. "ola" pede as versoes.
// Resposta: "pergunta<tab>texto" para cada uma que o jogo respondeu, e "fim". Se nao deu, "erro<tab>motivo" e "fim".
// Numa lista, cada item vem como "pergunta#0"; pessoa, time, clube e estadio vem como "pessoa:123", prontos para a pergunta seguinte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace EditorInGame
{
    public class Ponte : MonoBehaviour
    {
        public Ponte(IntPtr p) : base(p) { }

        private const string Canal = "EditorInGameFM27";
        private const int Maximo = 4000, PorQuadro = 60;
        // Segundos: com tudo respondido, sem nenhuma resposta nova, e no total.
        private const float Folga = 0.4f, Parado = 1.5f, Limite = 10f;

        private class Pedido
        {
            public List<string> Linhas;
            public readonly StringBuilder Saida = new StringBuilder();
            public readonly ManualResetEvent Pronto = new ManualResetEvent(false);
            /// Roda na thread do jogo, no mesmo quadro em que as respostas foram lidas. O texto dela vira a resposta.
            public Func<Dictionary<string, string>, string> Depois;
            public Dictionary<string, string> Respostas;
            /// 0 esperando, 1 a parte final comecou, 2 quem pediu desistiu. Quem desistiu nunca e gravado depois.
            public int Estado;
        }

        private class Item
        {
            public string Nome, Caminho, Sub, Itens;
            public Il2CppSystem.Object Objeto;
            public Bindings.Key Raiz;
            public bool Ligado, Respondeu, DoTreino;
            /// So em "clube:12@2034@5/...": o ano em que a temporada comeca e o numero do time, que o jogo procura nos vizinhos. -1 se nao vieram.
            public int Ano = -1, Time = -1;
        }

        // A unica coisa que as duas threads dividem.
        private static readonly Queue<Pedido> fila = new Queue<Pedido>();

        private Pedido atual;
        private List<Item> itens;
        private int ligados, rodada, respondidos;
        private float mudouEm, desde;
        private Bindings dados;
        // O treino pede uma rodada antes, para saber de que time e; e alguns vizinhos pendurados junto.
        private bool perguntandoOTime;
        private Treino.DeQuem deQuem;
        private readonly List<Bindings.Key> vizinhos = new List<Bindings.Key>();
        private static Ponte esta;

        private void Start()
        {
            esta = this;
            var t = new Thread(Atender);
            t.IsBackground = true;
            t.Name = "EditorInGame ponte";
            t.Start();
        }

        // ---------- thread do canal: so texto, nada do jogo ----------

        private static void Atender()
        {
            while (true)
            {
                try
                {
                    using (var canal = new NamedPipeServerStream(Canal, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly))
                    {
                        canal.WaitForConnection();
                        var entrada = new StreamReader(canal, new UTF8Encoding(false));
                        var saida = new StreamWriter(canal, new UTF8Encoding(false));
                        List<string> linhas;
                        while ((linhas = LerPedido(entrada)) != null)
                        {
                            saida.Write(Resolver(linhas));
                            saida.Write("fim\n");
                            saida.Flush();
                        }
                    }
                }
                catch (IOException) { } // o app fechou no meio
                catch (Exception e)
                {
                    Plugin.Registro.LogWarning("Ponte: " + e.Message);
                    Thread.Sleep(5000);
                }
            }
        }

        private static List<string> LerPedido(StreamReader entrada)
        {
            var r = new List<string>();
            string linha;
            while ((linha = entrada.ReadLine()) != null)
            {
                if (linha.Length == 0) return r;
                if (r.Count <= Maximo) r.Add(linha);
            }
            return null;
        }

        private static string Resolver(List<string> linhas)
        {
            if (linhas.Count == 0) return "";
            if (linhas.Count == 1 && linhas[0] == "ola") return "mod\t" + Plugin.Versao + "\nbuild\t" + Plugin.VersaoDoJogo() + "\nedita\t1\n";
            if (linhas.Count > Maximo) return "erro\tperguntas demais\n";
            if (Treino.Atende(linhas[0])) return Treino.Responder(linhas);
            return Gravador.Atende(linhas[0]) ? Gravador.Responder(linhas) : NoJogo(linhas, null);
        }

        /// Pergunta ao jogo e espera. Com "depois", ela recebe as respostas na thread do jogo e o texto dela e o que volta.
        internal static string NoJogo(List<string> linhas, Func<Dictionary<string, string>, string> depois)
        {
            var p = new Pedido { Linhas = linhas, Depois = depois };
            if (depois != null) p.Respostas = new Dictionary<string, string>();
            lock (fila) fila.Enqueue(p);
            // Se o jogo estiver ocupado demais, o pedido fica para tras; a resposta atrasada e jogada fora.
            if (!p.Pronto.WaitOne(60000) && Interlocked.CompareExchange(ref p.Estado, 2, 0) == 0) return "erro\to jogo demorou demais para responder\n";
            p.Pronto.WaitOne();
            return p.Saida.ToString();
        }

        // ---------- thread do jogo ----------

        private static Item Achar(string pergunta) { return esta.itens.Find(delegate(Item i) { return i.Nome == pergunta; }); }

        /// Para o "depois" de NoJogo: o valor inteiro de uma pergunta dele, e o objeto a quem ela foi feita.
        internal static TypedValue Valor(string pergunta) { Item i = Achar(pergunta); return i == null ? null : Ligacao.Valor(esta.dados, i.Caminho, i.Sub); }

        internal static Il2CppSystem.Object Objeto(string pergunta) { return Achar(pergunta).Objeto; }

        private void Update()
        {
            try
            {
                if (atual == null)
                {
                    lock (fila) if (fila.Count > 0) atual = fila.Dequeue();
                    if (atual != null) Comecar();
                }
                else if (ligados < itens.Count) LigarAlguns();
                else if (Time.frameCount % 10 == 0) Conferir();
            }
            catch (Exception e)
            {
                Plugin.Registro.LogError(e);
                if (atual != null) Falhar(e.Message); else Terminar();
            }
        }

        private void Comecar()
        {
            itens = new List<Item>();
            dados = GameSubsystems.GetOptional<BindingSubsystem>();
            if (dados == null) { Falhar("o jogo ainda não terminou de carregar"); return; }
            deQuem = null;
            perguntandoOTime = atual.Linhas.Exists(Treino.Eh);
            if (!perguntandoOTime) { Montar(); return; }
            string falta = Treino.SemMapa();
            if (falta != null) { Falhar(falta); return; }
            Rodada(new List<Item> { new Item { Nome = Treino.Base, Sub = Treino.Base, Objeto = Perguntas.Objeto("jogo") } });
        }

        private void Montar()
        {
            itens = new List<Item>();
            foreach (string linha in atual.Linhas)
            {
                int barra = linha.IndexOf('/'), risco = linha.IndexOf('|');
                if (barra <= 0) continue;
                string nome = risco > 0 ? linha.Substring(0, risco) : linha;
                Il2CppSystem.Object objeto;
                bool doTreino = Treino.Eh(linha);
                string[] quem = nome.Substring(0, barra).Split('@');
                int ano = -1, time = -1;
                try
                {
                    if (!doTreino && quem.Length == 3) { ano = int.Parse(quem[1], CultureInfo.InvariantCulture); time = int.Parse(quem[2], CultureInfo.InvariantCulture); }
                    objeto = doTreino ? Treino.Objeto(nome.Substring(0, barra), deQuem) : Perguntas.Objeto(ano < 0 ? nome.Substring(0, barra) : quem[0]);
                }
                catch (Exception) { continue; }
                itens.Add(new Item { Nome = nome, Sub = nome.Substring(barra + 1), Itens = risco > 0 ? linha.Substring(risco + 1) : null, Objeto = objeto, DoTreino = doTreino, Ano = ano, Time = time });
            }
            Rodada(itens);
        }

        [HideFromIl2Cpp]
        private void Rodada(List<Item> novos)
        {
            itens = novos;
            ligados = respondidos = 0;
            rodada++;
            desde = mudouEm = Time.realtimeSinceStartup;
        }

        // Aos poucos, para o jogo nao travar.
        private void LigarAlguns()
        {
            for (int n = 0; n < PorQuadro && ligados < itens.Count; n++, ligados++)
            {
                Item i = itens[ligados];
                i.Sub = i.Sub.Replace('/', Bindings.Separator);
                i.Caminho = i.DoTreino ? Treino.Lugar(dados, i.Nome.Substring(0, i.Nome.IndexOf('/')), deQuem, ligados, vizinhos) : "editoringame_app" + rodada.ToString(CultureInfo.InvariantCulture) + "_" + ligados.ToString(CultureInfo.InvariantCulture);
                if (i.Ano >= 0)
                {
                    vizinhos.Add(Ligacao.Pendurar(dados, i.Caminho, Treino.Caixa(0)));
                    i.Caminho += Bindings.Separator;
                    vizinhos.Add(Ligacao.Pendurar(dados, i.Caminho + "year", Treino.Caixa(i.Ano)));
                    vizinhos.Add(Ligacao.Pendurar(dados, i.Caminho + "team", new FM.UI.TeamReference(i.Time)));
                    i.Caminho += "eu";
                }
                i.Raiz = Ligacao.Pendurar(dados, i.Caminho, i.Objeto);
                i.Ligado = true;
                Ligacao.Ligar(dados, this, i.Caminho, i.Sub);
            }
            desde = mudouEm = Time.realtimeSinceStartup;
        }

        private void Conferir()
        {
            float agora = Time.realtimeSinceStartup;
            foreach (Item i in itens)
                if (!i.Respondeu && (i.DoTreino ? Tem(i) : Ligacao.Texto(dados, i.Caminho, i.Sub) != null)) { i.Respondeu = true; respondidos++; mudouEm = agora; }
            float quieto = agora - mudouEm;
            if (quieto > (respondidos == itens.Count ? Folga : Parado) || agora - desde > Limite) Colher();
        }

        [HideFromIl2Cpp]
        private bool Tem(Item i)
        {
            TypedValue v = Ligacao.Valor(dados, i.Caminho, i.Sub);
            return v != null && !v.IsNull;
        }

        private void Colher()
        {
            if (perguntandoOTime)
            {
                perguntandoOTime = false;
                deQuem = Treino.Ler(Ligacao.Valor(dados, itens[0].Caminho, itens[0].Sub));
                Soltar();
                if (deQuem == null) Falhar("o jogo não informou o treino. É preciso estar treinando um clube"); else Montar();
                return;
            }
            var novos = new List<Item>();
            foreach (Item i in itens)
            {
                if (i.DoTreino)
                {
                    if (Tem(i)) Escrever(i.Nome, Treino.Json(Ligacao.Valor(dados, i.Caminho, i.Sub)));
                    continue;
                }
                var lista = Ligacao.Itens(dados, i.Caminho, i.Sub);
                if (lista == null)
                {
                    string t = Ligacao.Referencia(dados, i.Caminho, i.Sub) ?? Ligacao.Texto(dados, i.Caminho, i.Sub);
                    if (t != null) Escrever(i.Nome, Ligacao.Limpar(t));
                    continue;
                }
                Escrever(i.Nome, lista.Count.ToString(CultureInfo.InvariantCulture));
                for (int k = 0; k < lista.Count; k++)
                {
                    if (lista[k] == null || lista[k].IsNull) continue;
                    string nome = i.Nome + "#" + k.ToString(CultureInfo.InvariantCulture);
                    Escrever(nome, Ligacao.Referencia(lista[k]) ?? Ligacao.Limpar(lista[k].AsString() ?? ""));
                    if (i.Itens == null) continue;
                    foreach (string s in i.Itens.Split(','))
                        if (novos.Count < Maximo) novos.Add(new Item { Nome = nome + "/" + s, Sub = s, Objeto = lista[k].Get(), Ano = i.Ano, Time = i.Time });
                }
            }
            if (novos.Count > 0) { Soltar(); Rodada(novos); return; }
            Finalizar();
            Terminar();
        }

        private void Finalizar()
        {
            if (atual.Depois == null || Interlocked.CompareExchange(ref atual.Estado, 1, 0) != 0) return;
            atual.Saida.Append(atual.Depois(atual.Respostas));
        }

        private void Falhar(string motivo)
        {
            atual.Saida.Length = 0;
            atual.Saida.Append("erro\t").Append(UmaLinha(motivo)).Append('\n');
            Terminar();
        }

        private void Escrever(string nome, string valor)
        {
            if (atual.Respostas != null) atual.Respostas[nome] = UmaLinha(valor);
            else atual.Saida.Append(nome).Append('\t').Append(UmaLinha(valor)).Append('\n');
        }

        private static string UmaLinha(string t) { return t.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        private void Soltar()
        {
            if (itens == null || dados == null) return;
            foreach (Item i in itens)
            {
                if (!i.Ligado) continue;
                i.Ligado = false;
                try
                {
                    Ligacao.Desligar(dados, i.Caminho, i.Sub);
                    dados.Remove(ref i.Raiz);
                }
                catch (Exception e) { Plugin.Registro.LogWarning("Ponte, limpeza: " + e.Message); }
            }
            for (int n = vizinhos.Count - 1; n >= 0; n--)
            {
                Bindings.Key k = vizinhos[n];
                try { dados.Remove(ref k); }
                catch (Exception e) { Plugin.Registro.LogWarning("Ponte, limpeza: " + e.Message); }
            }
            vizinhos.Clear();
        }

        private void Terminar()
        {
            Soltar();
            itens = null;
            if (atual != null) atual.Pronto.Set();
            atual = null;
        }
    }
}
