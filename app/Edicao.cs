// A edicao vista do app: leva o pedido da tela ate o mod e traz a resposta. O app nao escreve na memoria do jogo; quem confere,
// copia o save e grava e o mod (mod\Gravador.cs). Aqui ficam so a traducao dos pedidos, as tabelas de nomes e as contas de ajuda.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EditorInGame
{
    internal class Edicao
    {
        private const string SemEdicao = "O mod instalado é antigo e não aceita edição pelo app. Instale a versão nova dele.";
        private readonly Canal canal;
        private readonly IMemoria memoria;

        public Edicao(Canal canal, IMemoria memoria) { this.canal = canal; this.memoria = memoria; }

        private static Dictionary<string, object> D(params object[] pares) { return Paineis.D(pares); }

        // ---------- pedidos ao mod ----------

        /// O modo legit: o que mostrar no lugar dos atributos que o jogo nao informa. Null para mostrar tudo.
        public Func<int, Vistos> Esconde = delegate { return null; };

        public object Abrir(string tipo, int id, uint uid)
        {
            if (tipo != "jogador" && tipo != "clube" && tipo != "comissao") return null;
            Dictionary<string, string> r = canal.Mandar(new[] { string.Join("\t", new[] { "abrir", tipo, Texto(id), Texto(uid) }) });
            return Ficha(tipo, id, r);
        }

        public object Gravar(Dictionary<string, object> q)
        {
            string tipo = (string)q["tipo"];
            var linhas = new List<string> { string.Join("\t", new[] { "gravar", tipo, Texto(q["id"]), Texto(q["uid"]), Sim(q) }) };
            foreach (object o in (System.Collections.ArrayList)q["mudancas"])
            {
                var m = (Dictionary<string, object>)o;
                string campo = (string)m["campo"];
                // Uma quebra de linha aqui viraria outra mudanca.
                if (Regras.Grupo(tipo, campo) == null) throw new Recusa("O campo " + campo + " não pode ser editado.");
                linhas.Add(string.Join("\t", new[] { campo, Texto(m["de"]), Texto(m["para"]) }));
            }
            return Gravado(tipo, Convert.ToInt32(q["id"]), canal.Mandar(linhas));
        }

        public object Transferir(Dictionary<string, object> q)
        {
            return Gravado("jogador", Convert.ToInt32(q["id"]), canal.Mandar(new[] { string.Join("\t", new[] { "transferir", Texto(q["id"]), Texto(q["uid"]), Texto(q["clube"]), Sim(q) }) }));
        }

        private static string Sim(Dictionary<string, object> q) { object v; return q.TryGetValue("semCopia", out v) && true.Equals(v) ? "1" : "0"; }

        // So numeros inteiros passam para o mod.
        private static string Texto(object numero) { return Convert.ToInt64(numero, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture); }

        private object Gravado(string tipo, int id, Dictionary<string, string> r)
        {
            string t;
            if (r.TryGetValue("semcopia", out t)) return D("semCopia", t);
            if (!r.TryGetValue("gravado", out t)) throw new Recusa(SemEdicao);
            Vistos v = tipo == "jogador" ? Esconde(id) : null;
            if (v != null) v.Esquecer(id);
            return D("gravado", t, "ficha", r.ContainsKey("info:uid") ? Ficha(tipo, id, r) : null);
        }

        private object Ficha(string tipo, int id, Dictionary<string, string> r)
        {
            if (!r.ContainsKey("info:uid")) throw new Recusa(SemEdicao);
            Dictionary<string, object> valores = D(), originais = D(), curada = D(), bloqueios = D(), infos = D();
            foreach (KeyValuePair<string, string> x in r)
            {
                int i = x.Key.IndexOf(':');
                if (i < 0) continue;
                string qual = x.Key.Substring(0, i), campo = x.Key.Substring(i + 1);
                if (qual == "bloqueio") bloqueios[campo] = x.Value;
                else if (qual == "info") infos[campo] = x.Value;
                else (qual == "valor" ? valores : qual == "original" ? originais : curada)[campo] = int.Parse(x.Value, CultureInfo.InvariantCulture);
            }
            Dictionary<string, object> f = D("tipo", tipo, "id", id, "uid", uint.Parse(r["info:uid"], CultureInfo.InvariantCulture), "valores", valores, "originais", originais, "curada", curada, "bloqueios", bloqueios, "infos", infos);
            Vistos v = tipo == "jogador" ? Esconde(id) : null;
            return v == null ? f : v.NaFicha(id, f);
        }

        // ---------- contas de ajuda ----------

        /// O CA que os valores pedem; ou, no estadio, o que muda junto com a capacidade.
        public object Conta(Dictionary<string, object> q)
        {
            Mapas m = memoria.Mapas;
            string tipo = (string)q["tipo"];
            Dictionary<string, int> v = Inteiros(q["valores"]);
            if (tipo == "clube") return D("novos", Memoria.ComCapacidade(v, Inteiros(q["novos"]), Convert.ToInt32(q["capacidade"])));
            if (tipo == "comissao") return D("pede", m == null || m.Comissao == null ? 0 : m.Comissao.PedidoDeCA(Inteiros(q["antes"]), v));
            return D("pede", m == null || m.CA == null || !m.CA.Serve(v) ? 0 : m.CA.Pedido(delegate(string c) { return v[c]; }, double.Parse((string)q["desvio"], CultureInfo.InvariantCulture)));
        }

        /// Os valores para um modelo ou um ajuste caber no CA. modo: "ca" nao mexe no CA, "pa" sobe ate o PA e "tudo" sobe o que precisar.
        public object Ajustar(Dictionary<string, object> q)
        {
            Mapas m = memoria.Mapas;
            Dictionary<string, int> v = Inteiros(q["valores"]), alvos = Inteiros(q["alvos"]);
            foreach (KeyValuePair<string, int> a in alvos) if (!v.ContainsKey(a.Key) || a.Value < 1 || a.Value > 100) throw new Recusa("Não dá para ajustar " + a.Key + " neste jogador.");
            if (m == null || m.CA == null || !m.CA.Serve(v)) throw new Recusa("Falta a conta do CA para esta versão do FM. Sem ela, o jogo baixaria os atributos depois.");
            double desvio = double.Parse((string)q["desvio"], CultureInfo.InvariantCulture);
            string modo = (string)q["modo"];
            int ca = v["CA"], pa = v["PA"];
            var podem = new List<string>();
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) podem.Add(Rotulos.Campos[i, 0]);
            for (int i = 0; i < Rotulos.PrimeiroDoEstilo; i++) podem.Add(Rotulos.DoGoleiro[i, 0]);
            Dictionary<string, int> novos = m.CA.Encaixar(v, alvos, desvio, modo == "ca" ? ca : modo == "pa" ? Math.Max(ca, pa) : 200, podem);
            bool coube = true, valeu = false;
            foreach (KeyValuePair<string, int> a in alvos) { int x; coube &= (novos.TryGetValue(a.Key, out x) ? x : v[a.Key]) == a.Value; valeu |= novos.ContainsKey(a.Key); }
            // Nada do pedido coube: so sobrariam os que descem.
            if (!valeu) return D("novos", D(), "coube", coube);
            int pede = Math.Min(200, m.CA.Pedido(delegate(string c) { int x; return novos.TryGetValue(c, out x) ? x : v[c]; }, desvio));
            if (modo != "ca" && pede > ca) novos["CA"] = pede;
            if (modo == "tudo" && pede > pa) novos["PA"] = pede;
            return D("novos", novos, "coube", coube);
        }

        private static Dictionary<string, int> Inteiros(object o)
        {
            var r = new Dictionary<string, int>();
            foreach (KeyValuePair<string, object> x in (Dictionary<string, object>)o) r[x.Key] = Convert.ToInt32(x.Value);
            return r;
        }

        // ---------- as tabelas da tela ----------

        public object Tabelas()
        {
            Mapas m = memoria.Mapas;
            var campos = new List<object>();
            for (int g = 0; g < 3; g++)
            {
                var itens = new List<object>();
                for (int i = Rotulos.Grupos[g]; i < Rotulos.Grupos[g + 1]; i++) itens.Add(new[] { Rotulos.Campos[i, 0], Rotulos.Campos[i, 1] });
                campos.Add(D("titulo", Paineis.Titulo(Rotulos.Titulos[g]), "itens", itens));
            }
            var posicoes = new List<object>();
            for (int i = 0; i < Rotulos.Posicoes.GetLength(0); i++) posicoes.Add(new[] { Rotulos.Posicoes[i, 0], Rotulos.Posicoes[i, 1], Rotulos.Posicoes[i, 3], Rotulos.Posicoes[i, 4] });
            var temas = new List<object>();
            if (m != null)
                for (int t = 0; t < Rotulos.Temas.Length; t++)
                {
                    var itens = new List<object>();
                    foreach (int bit in Rotulos.DoTema[t]) if (m.Jogador.Caracteristicas.ContainsKey(bit)) itens.Add(new object[] { bit, m.Jogador.Caracteristicas[bit] });
                    temas.Add(D("titulo", Rotulos.Temas[t], "itens", itens));
                }
            var opostas = new List<object>();
            for (int i = 0; i < Rotulos.Opostas.GetLength(0); i++) opostas.Add(new[] { Rotulos.Opostas[i, 0], Rotulos.Opostas[i, 1] });
            var comissao = new List<object>();
            for (int g = 0; g < Rotulos.DaComissao.Length; g++)
            {
                var itens = new List<object>();
                // O terceiro diz se na memoria ele vai ate 100, com a tela mostrando de 1 a 20.
                for (int i = 0; i < Rotulos.DaComissao[g].GetLength(0); i++) itens.Add(new object[] { Rotulos.DaComissao[g][i, 0], Rotulos.DaComissao[g][i, 1], m != null && m.Comissao != null && m.Comissao.Teto(Rotulos.DaComissao[g][i, 0]) == 100 });
                comissao.Add(D("titulo", Paineis.Titulo(Rotulos.TitulosDaComissao[g]), "itens", itens));
            }
            Dictionary<string, object> limites = D(), dinheiro = D(), estadio = D();
            if (m != null) foreach (string c in new[] { "Altura", "Condicao", "Ritmo", "Cansaco" }) if (m.Jogador.Medidas.ContainsKey(c)) limites[c] = new[] { m.Jogador.Piso(c), m.Jogador.Teto(c) };
            foreach (string c in new[] { "Saldo", "Verba", "Folha" }) dinheiro[c] = new[] { Memoria.Piso(c), Memoria.Teto(c) };
            foreach (string c in MapaEstadio.Nomes) estadio[c] = new[] { Memoria.PisoDoEstadio(c), Memoria.TetoDoEstadio(c) };
            // Tempo de jogo: codigo, nome, se serve para jogador de linha e se serve para goleiro, do maior para o menor.
            List<object> tempos = new List<object>(), itensDoContrato = new List<object>();
            if (m != null && m.Contrato != null)
            {
                var ordem = new List<int>(m.Contrato.Ordem.Keys);
                ordem.Sort(delegate(int a, int b) { return m.Contrato.Ordem[b].CompareTo(m.Contrato.Ordem[a]); });
                foreach (int t in ordem) tempos.Add(new object[] { t, m.Contrato.Tempos[t], MapaContrato.TempoServe(t, false), MapaContrato.TempoServe(t, true) });
                foreach (TipoDeItem t in m.Contrato.Itens.Values) itensDoContrato.Add(D("tipo", t.Tipo, "nome", t.Nome, "forma", t.Forma, "vence", t.Vence, "bonus", t.EhBonus));
            }
            var siglas = new List<object>();
            for (int i = 0; i < Busca.Posicoes.GetLength(0); i++) siglas.Add(new[] { Busca.Posicoes[i, 1], Busca.Posicoes[i, 2], Busca.Posicoes[i, 0] });
            return D("campos", campos, "ocultos", Lista(Rotulos.Ocultos), "primeiroDaPersonalidade", Rotulos.PrimeiroDaPersonalidade, "goleiro", Lista(Rotulos.DoGoleiro), "primeiroDoEstilo", Rotulos.PrimeiroDoEstilo,
                "posicoes", posicoes, "menorMelhor", Rotulos.MenorMelhor, "pes", Lista(Rotulos.Pes), "niveisPe", Rotulos.NiveisPe, "valorDoNivel", Rotulos.ValorDoNivel, "temas", temas, "opostas", opostas, "comissao", comissao, "limites", limites,
                "dinheiro", dinheiro, "estadio", estadio, "instalacoes", Lista(Rotulos.Instalacoes), "nomesDoDinheiro", Lista(Rotulos.Dinheiro), "siglas", siglas, "tempos", tempos, "itensDoContrato", itensDoContrato, "idade", new[] { Regras.IdadeMinima, Regras.IdadeMaxima },
                "idadeNaBusca", new[] { FiltroDeReforcos.IdadeMinima, FiltroDeReforcos.IdadeMaxima });
        }

        private static List<object> Lista(string[,] t)
        {
            var r = new List<object>();
            for (int i = 0; i < t.GetLength(0); i++) r.Add(new[] { t[i, 0], t[i, 1] });
            return r;
        }
    }
}
