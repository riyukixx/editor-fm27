// O lado do app da ponte com o mod. O formato esta em mod\Ponte.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace EditorInGame
{
    /// O mod nao atende: FM fechado, mod velho ou a conexao caiu.
    internal class SemPonte : Exception
    {
        public SemPonte() : base("sem ligação com o mod") { }
    }

    /// O mod atendeu e disse por que nao deu.
    internal class Recusa : Exception
    {
        public Recusa(string motivo) : base(motivo) { }
    }

    internal class Canal
    {
        private readonly string nome;
        private readonly object trava = new object();
        private NamedPipeClientStream canal;
        private StreamReader entrada;
        private StreamWriter saida;
        private string emprestado; // por que ninguem do app pode falar com o mod agora, ou null

        public Canal(string nome) { this.nome = nome; }

        /// Solta o mod, que atende um por vez, e recusa os pedidos do app ate Devolver.
        public void Emprestar(string motivo) { lock (trava) { Fechar(); emprestado = motivo; } }
        public void Devolver() { lock (trava) emprestado = null; }

        private const int PorVez = 3000; // a ponte recusa acima de 4000

        /// As respostas, por pergunta. O que o jogo nao respondeu fica de fora.
        public Dictionary<string, string> Perguntar(IList<string> perguntas)
        {
            var r = new Dictionary<string, string>();
            for (int i = 0; i < perguntas.Count; i += PorVez)
            {
                var parte = new List<string>();
                for (int k = i; k < Math.Min(perguntas.Count, i + PorVez); k++) parte.Add(perguntas[k]);
                foreach (KeyValuePair<string, string> x in PerguntarParte(parte)) r[x.Key] = x.Value;
            }
            return r;
        }

        /// Um pedido so, sem dividir: os de edicao. Ver mod\Gravador.cs. Nunca e repetido sozinho.
        public Dictionary<string, string> Mandar(IList<string> linhas) { return PerguntarParte(linhas); }

        private Dictionary<string, string> PerguntarParte(IList<string> perguntas)
        {
            lock (trava)
            {
                if (emprestado != null) throw new Recusa(emprestado);
                try
                {
                    if (canal == null) Ligar();
                    foreach (string p in perguntas) saida.Write(p + "\n");
                    saida.Write("\n");
                    saida.Flush();
                    var r = new Dictionary<string, string>();
                    while (true)
                    {
                        string linha = entrada.ReadLine();
                        if (linha == null) throw new IOException("o mod desligou");
                        if (linha == "fim") break;
                        int tab = linha.IndexOf('\t');
                        if (tab > 0) r[linha.Substring(0, tab)] = linha.Substring(tab + 1);
                    }
                    if (r.ContainsKey("erro")) throw new Recusa(r["erro"]);
                    return r;
                }
                catch (IOException) { Fechar(); throw new SemPonte(); }
                catch (TimeoutException) { Fechar(); throw new SemPonte(); }
                catch (UnauthorizedAccessException) { Fechar(); throw new SemPonte(); }
            }
        }

        private void Ligar()
        {
            canal = new NamedPipeClientStream(".", nome, PipeDirection.InOut);
            canal.Connect(500);
            entrada = new StreamReader(canal, new UTF8Encoding(false));
            saida = new StreamWriter(canal, new UTF8Encoding(false));
        }

        private void Fechar()
        {
            if (canal != null) canal.Dispose();
            canal = null;
        }
    }
}
