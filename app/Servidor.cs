// Entrega a tela para a janela do app e responde os pedidos dela. So atende neste PC (localhost).
// Qualquer pagina aberta no navegador pode tentar falar com localhost: por isso todo dado exige a chave sorteada na abertura.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace EditorInGame
{
    internal class Servidor
    {
        public readonly string Chave, Endereco;
        /// Quando a janela pediu alguma coisa pela ultima vez.
        public DateTime UltimoPedido = DateTime.UtcNow;

        private readonly HttpListener ouvinte;
        private readonly Canal canal;
        private readonly IMemoria memoria;
        private readonly Procura procura;
        private readonly Vistos vistos;
        private readonly Edicao edicao;
        private readonly Treinos treinos;
        private readonly Fornadas fornadas;
        private readonly Favoritos favoritos;
        private readonly Fotos fotos;
        private readonly Preferencias preferencias;
        private readonly Evolucao evolucao;
        private readonly Album album;
        private readonly Copias copias;
        private readonly Refazer refazer;
        private readonly object lendo = new object();
        private Retrato retrato;

        /// pasta: onde ficam os arquivos do app (favoritos, preferencias, a evolucao do elenco e o album da carreira).
        public Servidor(Canal canal, IMemoria memoria, string pasta, Fotos fotos, Copias copias, Refazer refazer)
        {
            this.fotos = fotos;
            this.copias = copias;
            this.refazer = refazer;
            favoritos = new Favoritos(Path.Combine(pasta, "favoritos.json"));
            preferencias = new Preferencias(Path.Combine(pasta, "preferencias.json"));
            evolucao = new Evolucao(Path.Combine(pasta, "evolucao"));
            album = new Album(Path.Combine(pasta, "album"));
            this.canal = canal;
            this.memoria = memoria;
            vistos = new Vistos(canal);
            procura = new Procura(canal, memoria, preferencias, vistos);
            edicao = new Edicao(canal, memoria);
            treinos = new Treinos(canal);
            fornadas = new Fornadas(canal, memoria, preferencias);
            edicao.Esconde = delegate(int id) { Retrato r = retrato; return preferencias.Legit && (r == null || !r.Pessoas.Contains(id)) ? vistos : null; };
            var b = new byte[16];
            using (var sorteio = new System.Security.Cryptography.RNGCryptoServiceProvider()) sorteio.GetBytes(b);
            Chave = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            var porta = new Random();
            ouvinte = Ouvir(delegate { return porta.Next(49200, 65000); }, out Endereco);
            var t = new Thread(Atender);
            t.IsBackground = true;
            t.Start();
        }

        /// Um ouvinte na primeira porta livre. Cada tentativa usa um novo: o que nao conseguiu comecar fica fechado e nao serve mais.
        public static HttpListener Ouvir(Func<int> porta, out string endereco)
        {
            for (int vez = 0; ; vez++)
            {
                endereco = "http://localhost:" + porta().ToString(CultureInfo.InvariantCulture) + "/";
                var o = new HttpListener();
                o.Prefixes.Add(endereco);
                try { o.Start(); return o; }
                catch (HttpListenerException) { if (vez == 20) throw; } // porta em uso
            }
        }

        public void Parar() { refazer.Parar(); ouvinte.Close(); }

        private void Atender()
        {
            while (ouvinte.IsListening)
            {
                HttpListenerContext c;
                try { c = ouvinte.GetContext(); }
                catch (HttpListenerException) { return; }
                catch (ObjectDisposedException) { return; }
                UltimoPedido = DateTime.UtcNow;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try { Responder(c); }
                    catch (Exception) { try { c.Response.Abort(); } catch (Exception) { } } // a janela fechou no meio
                });
            }
        }

        private void Responder(HttpListenerContext c)
        {
            string caminho = c.Request.Url.AbsolutePath;
            if (caminho == "/" || Array.IndexOf(DaTela, caminho) >= 0)
            {
                string arquivo = caminho == "/" ? "index.html" : caminho.Substring(1);
                Mandar(c, 200, arquivo.EndsWith(".html") ? "text/html" : arquivo.EndsWith(".js") ? "text/javascript" : "text/css", Recurso(arquivo));
                return;
            }
            string metodo = c.Request.HttpMethod;
            if ((metodo != "GET" && metodo != "POST") || c.Request.Headers["X-Chave"] != Chave) { Mandar(c, 403, "text/plain", new byte[0]); return; }
            object r;
            try { r = metodo == "POST" ? Pedido(caminho, Corpo(c.Request)) : Dados(caminho, c.Request.QueryString); }
            catch (SemPonte) { r = Erro(System.Diagnostics.Process.GetProcessesByName("fm").Length == 0 ? "Abra o Football Manager e carregue um save." : "O FM está aberto, mas o mod não respondeu. Se ele acabou de abrir, espere o menu aparecer."); }
            catch (Recusa e) { r = Erro(Frase(e.Message)); }
            Mandar(c, r == null ? 404 : 200, "application/json", Encoding.UTF8.GetBytes(Arquivos.Json().Serialize(r)));
        }

        // Tudo que foi embutido da pasta app\tela.
        private static readonly string[] DaTela = Array.ConvertAll(Assembly.GetExecutingAssembly().GetManifestResourceNames(), delegate(string n) { return "/" + n; });

        // Os motivos do mod vem como pedaco de frase.
        private static string Frase(string t) { return t.Length == 0 ? "O mod recusou." : char.ToUpper(t[0]) + t.Substring(1).TrimEnd('.') + "."; }

        private static Dictionary<string, object> Corpo(HttpListenerRequest q)
        {
            using (var l = new StreamReader(q.InputStream, Encoding.UTF8)) return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(l.ReadToEnd());
        }

        /// So gravar, transferir e treinar mudam alguma coisa no jogo, e quem muda e o mod.
        private object Pedido(string caminho, Dictionary<string, object> q)
        {
            if (caminho == "/api/gravar") return edicao.Gravar(q);
            if (caminho == "/api/transferir") return edicao.Transferir(q);
            if (caminho == "/api/treinar") return treinos.Mudar(q);
            if (caminho == "/api/refazer") return refazer.Comecar();
            if (caminho == "/api/parar") return refazer.Parar();
            if (caminho == "/api/voltar") return copias.Voltar(q["arquivo"] as string);
            if (caminho == "/api/preferencias") { preferencias.Mudar(q); return preferencias.Todas(); }
            if (caminho == "/api/album") { Retrato de = retrato; return de == null ? null : album.Mudar(de.Save, q); }
            if (caminho == "/api/favorito")
            {
                Retrato r = retrato;
                if (r == null) return null;
                favoritos.Mudar(r.Save, Convert.ToUInt32(q["uid"], CultureInfo.InvariantCulture), true.Equals(q["sim"]));
                return new Dictionary<string, object> { { "uids", favoritos.Do(r.Save) } };
            }
            return caminho == "/api/conta" ? edicao.Conta(q) : caminho == "/api/ajustar" ? edicao.Ajustar(q) : null;
        }

        private static object Erro(string motivo) { return new Dictionary<string, object> { { "erro", motivo } }; }

        private object Dados(string caminho, System.Collections.Specialized.NameValueCollection q)
        {
            if (caminho == "/api/preferencias") return preferencias.Todas();
            if (caminho == "/api/copias") return copias.Listar();
            if (caminho == "/api/mapas") return refazer.Estado();
            if (caminho == "/api/estado")
            {
                Dictionary<string, string> ola = canal.Perguntar(new[] { "ola" });
                return new Dictionary<string, object> { { "mod", ola["mod"] }, { "app", Assembly.GetExecutingAssembly().GetName().Version.ToString(3) } };
            }
            if (caminho == "/api/atualizar")
                lock (lendo)
                {
                    string build = canal.Perguntar(new[] { "ola" })["build"];
                    procura.Zerar();
                    vistos.Zerar();
                    retrato = Leitor.Ler(canal, delegate { return memoria.Preparar(build); }, memoria.Valores);
                    evolucao.Anotar(retrato);
                    album.Anotar(retrato);
                    return Tudo(retrato);
                }
            if (caminho == "/api/foto") return new Dictionary<string, object> { { "foto", fotos.De(uint.Parse(q["uid"], CultureInfo.InvariantCulture), q["pequena"] == "1") } };
            if (caminho == "/api/andamento") return new Dictionary<string, object> { { "texto", procura.Andamento } };
            Retrato r = retrato;
            if (r == null) return null;
            int id = Numero(q, "id", -1);
            switch (caminho)
            {
                case "/api/jogador": 
                    int i = r.Pessoas.IndexOf(id);
                    return Paineis.Jogador(r, i >= 0 ? r.Fichas[i] : procura.DeFora(id, uint.Parse(q["uid"], CultureInfo.InvariantCulture)), Numero(q, "grupo", -1), DaLiga(r, q));
                case "/api/competicoes": return id < 0 ? procura.CompeticoesDoElenco(r) : procura.Competicoes(id);
                case "/api/liga": lock (lendo) return new Dictionary<string, object> { { "quantos", procura.Liga(r, id).Fichas.Count } };
                case "/api/time": lock (lendo) { Retrato t = Leitor.OutroTime(canal, r, "time:" + id.ToString(CultureInfo.InvariantCulture), memoria.Valores); return t == null ? null : Paineis.D("linhas", Elenco.Linhas(t, memoria)); }
                case "/api/ligas": lock (lendo) return procura.Ligas(r);
                case "/api/buscar": return procura.Jogadores(q["nome"] ?? "", r);
                case "/api/clubes": return procura.Clubes(q["nome"] ?? "");
                case "/api/comissao": return procura.Comissao(id);
                case "/api/comparar": return procura.Comparar(new[] { Numero(q, "a", -1), Numero(q, "b", -1) }, r);
                case "/api/reforcos": return procura.Reforcar(Filtro(q), Mais(q), Numero(q, "pagina", 0), r);
                case "/api/setores": lock (lendo) return procura.Setores(r);
                case "/api/favoritos": return procura.Pessoas(favoritos.Do(r.Save), r);
                case "/api/pessoa": return procura.Pessoas(new[] { uint.Parse(q["uid"], CultureInfo.InvariantCulture) }, r);
                case "/api/treino": return q["parte"] == "semanas" ? treinos.DasSemanas() : q["parte"] == "tatica" ? treinos.DaTatica() : treinos.Individual(r);
                case "/api/fornada": return fornadas.Proxima(r);
                case "/api/evolucao": return evolucao.De(r);
                case "/api/album": return album.Montar(canal, r, memoria);
                case "/api/historico": return Historico.Montar(memoria.Registro(Historico.Maximo));
                case "/api/editar": return edicao.Abrir(q["tipo"], id, uint.Parse(q["uid"], CultureInfo.InvariantCulture));
            }
            return null;
        }

        private static LigaLida DaLiga(Retrato r, System.Collections.Specialized.NameValueCollection q)
        {
            LigaLida l;
            return q["liga"] != null && r.Ligas.TryGetValue(Numero(q, "liga", int.MinValue), out l) ? l : null;
        }

        private static int Numero(System.Collections.Specialized.NameValueCollection q, string nome, int senao)
        {
            int n;
            return int.TryParse(q[nome], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? n : senao;
        }

        private static FiltroDeReforcos Filtro(System.Collections.Specialized.NameValueCollection q)
        {
            var f = new FiltroDeReforcos { Posicoes = Numero(q, "posicoes", 0), CA = Numero(q, "ca", 0), PA = Numero(q, "pa", 0) };
            f.MudarIdade(false, Numero(q, "de", FiltroDeReforcos.IdadeMinima));
            f.MudarIdade(true, Numero(q, "ate", FiltroDeReforcos.IdadeMaxima));
            f.Prazo = (PrazoDoContrato)Math.Max(0, Math.Min(3, Numero(q, "prazo", 0)));
            f.Ordem = (OrdemDosReforcos)Math.Max(0, Math.Min(4, Numero(q, "ordem", 0))); // as de cima sao de Mais.Ordem
            return f;
        }

        private static Procura.Mais Mais(System.Collections.Specialized.NameValueCollection q)
        {
            var m = new Procura.Mais { Nome = q["nome"] ?? "", CAMaximo = Numero(q, "caMax", 200), PAMaximo = Numero(q, "paMax", 200), Natural = q["natural"] == "1", ComOsMeus = q["meus"] == "1", SalarioMaximo = Numero(q, "salario", int.MaxValue), Ordem = Numero(q, "ordem", 0),
                ValorMaximo = Numero(q, "valor", int.MaxValue), Mercado = Numero(q, "mercado", 0), Sexo = Numero(q, "sexo", 0) };
            Pares(q["atributos"], m.Atributos);
            uint.TryParse(q["parecido"], NumberStyles.None, CultureInfo.InvariantCulture, out m.Parecido);
            Pares(q["pesos"], m.Pesos);
            return m;
        }

        // Assim: Finishing:15,Pace:14
        private static void Pares(string texto, List<KeyValuePair<int, int>> onde)
        {
            foreach (string a in (texto ?? "").Split(','))
            {
                string[] p = a.Split(':');
                int qual = Array.IndexOf(Rotulos.Buscaveis, p[0]), numero;
                if (qual >= 0 && p.Length == 2 && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out numero)) onde.Add(new KeyValuePair<int, int>(qual, Math.Min(numero, 100)));
            }
        }

        private object Tudo(Retrato r)
        {
            return Paineis.D("save", r.Save, "dia", r.Dia, "hoje", r.Hoje.HasValue ? r.Hoje.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "", "hora", r.Hora, "cambio", r.Cambio, "moeda", r.Moeda,
                "time", Paineis.Time(r), "jogadores", Paineis.Jogadores(r), "elenco", Elenco.Linhas(r, memoria), "times", r.Outros.ConvertAll(delegate(KeyValuePair<string, string> o) { return Paineis.D("id", int.Parse(o.Key.Substring(5), CultureInfo.InvariantCulture), "nome", o.Value); }), "favoritos", favoritos.Do(r.Save), "semMemoria", r.SemFuncao ?? "", "buscaveis", Rotulos.Buscaveis, "tabelas", edicao.Tabelas());
        }

        private static byte[] Recurso(string nome)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        private static void Mandar(HttpListenerContext c, int codigo, string tipo, byte[] corpo)
        {
            HttpListenerResponse r = c.Response;
            r.StatusCode = codigo;
            r.ContentType = tipo + "; charset=utf-8";
            r.Headers["Cache-Control"] = "no-store";
            r.Headers["X-Content-Type-Options"] = "nosniff";
            r.Headers["Content-Security-Policy"] = "default-src 'self'; img-src data:; frame-ancestors 'none'";
            r.ContentLength64 = corpo.Length;
            r.OutputStream.Write(corpo, 0, corpo.Length);
            r.Close();
        }
    }
}
