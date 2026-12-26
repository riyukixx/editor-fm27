// A edicao pedida pelo app. Roda na thread da ponte; tudo que toca o jogo vai para a thread dele por Ponte.NoJogo.
// O app nunca escreve na memoria: ele pede, e aqui se procura, confere, copia o save e grava. As travas estao em Conferencia.cs.
//
// Pedidos (a primeira linha, com os campos separados por tab):
//   abrir <tipo> <id> <uid>                 tipo: jogador, comissao (id e o indice da pessoa) ou clube (indice, ou -1 para o seu)
//   gravar <tipo> <id> <uid> <semcopia>     depois, uma linha por mudanca: campo, valor de antes, valor novo
//   transferir <id> <uid> <clube> <semcopia>
//   moeda <valores em libras...>
// Resposta: "valor:X", "original:X" (para desfazer), "bloqueio:parte", "curada:X" e "info:X", uma por linha; "gravado" com a frase
// para a tela; "semcopia" com o motivo, se nao deu para copiar o save; ou "erro".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;

namespace EditorInGame
{
    internal static class Gravador
    {
        private const string OTime = "GameCurrentManagerClubTeam", Jogo = "jogo/", Elenco = Jogo + OTime + "/Players", Hoje = Jogo + "CurrentGameDate", NomeDoSave = Jogo + "GameName";
        /// Antes de gravar a procura tem de ser nova. Em menos que isto nao da tempo de carregar outro save.
        private const int ValidadeParaGravar = 15;

        private static Mapas mapas;
        private static Memoria memoria;
        private static DateTime procurada;

        public static bool Atende(string linha)
        {
            string c = linha.Split('\t')[0];
            return c == "abrir" || c == "gravar" || c == "transferir" || c == "moeda";
        }

        public static string Responder(List<string> linhas)
        {
            string[] p = linhas[0].Split('\t');
            try
            {
                if (p[0] == "moeda") return Moeda(p);
                if (p[0] == "abrir") return Abrir(Novo(p[1], p[2], p[3]));
                if (p[0] == "transferir") return Transferir((AlvoJogador)Novo("jogador", p[1], p[2]), uint.Parse(p[3], CultureInfo.InvariantCulture), p[4] == "1");
                var mudancas = new List<Mudanca>();
                for (int i = 1; i < linhas.Count; i++)
                {
                    string[] m = linhas[i].Split('\t');
                    mudancas.Add(new Mudanca { Atributo = m[0], Antes = int.Parse(m[1], CultureInfo.InvariantCulture), Depois = int.Parse(m[2], CultureInfo.InvariantCulture) });
                }
                return Gravar(Novo(p[1], p[2], p[3]), mudancas, p[4] == "1");
            }
            catch (FormatException) { return Erro("pedido que não entendi"); }
            catch (OverflowException) { return Erro("pedido que não entendi"); }
            catch (IndexOutOfRangeException) { return Erro("pedido que não entendi"); }
        }

        private static Alvo Novo(string tipo, string id, string uid)
        {
            int n = int.Parse(id, CultureInfo.InvariantCulture);
            uint u = uint.Parse(uid, CultureInfo.InvariantCulture);
            if (tipo == "jogador") return new AlvoJogador { Id = n, Uid = u };
            if (tipo == "comissao") return new AlvoComissao { Id = n, Uid = u };
            if (tipo == "clube") return new AlvoClube { Id = n, Uid = u };
            throw new FormatException();
        }

        private static string Erro(string motivo) { return "erro\t" + motivo.Replace("; feche e abra o editor", ". Abra de novo e repita") + "\n"; }

        // ---------- a memoria ----------

        // Null se deu certo. Sem "nova", vale a procura anterior: quem nao estiver mais la e achado numa procura nova.
        private static string Procurar(bool nova)
        {
            if (memoria != null && (!nova || (DateTime.UtcNow - procurada).TotalSeconds < ValidadeParaGravar)) return null;
            try
            {
                string pasta = Path.GetDirectoryName(typeof(Gravador).Assembly.Location), build = Plugin.VersaoDoJogo();
                if (mapas == null) mapas = Mapas.Carregar(pasta, build);
                if (!mapas.Serve) return "o FM foi atualizado, e a edição fica bloqueada até um mapa novo";
                if (memoria != null) memoria.Fechar();
                memoria = null;
                Memoria m = mapas.Abrir(Memoria.BaseDoJogo(), System.Diagnostics.Process.GetCurrentProcess().Id, false);
                DateTime inicio = DateTime.UtcNow;
                m.Procurar();
                if (m.Erro != null) { string e = m.Erro; m.Fechar(); return "não consegui procurar na memória: " + e; }
                memoria = m;
                procurada = inicio;
                Plugin.Registro.LogInfo("Ponte: " + m.Quantos + " jogadores, " + m.QuantosClubes + " clubes, " + m.QuantosNaComissao + " da comissao em " + (int)(DateTime.UtcNow - inicio).TotalMilliseconds + " ms");
                return null;
            }
            catch (IOException e) { return "não consegui ler os mapas: " + e.Message; }
            catch (InvalidOperationException e) { return e.Message; }
        }

        // ---------- pedidos ----------

        private static string Abrir(Alvo a)
        {
            for (int vez = 0; ; vez++)
            {
                string motivo = Procurar(vez > 0);
                if (motivo != null) return Erro(motivo);
                string r = Ponte.NoJogo(a.Tudo(), delegate(Dictionary<string, string> resp)
                {
                    a.Respostas = resp;
                    string e = a.Ler(memoria);
                    return e != null ? "\r" + e : a.Descrever();
                });
                if (!r.StartsWith("\r", StringComparison.Ordinal)) return r;
                // Trocou de save, ou mudou de lugar desde a ultima procura.
                if (vez > 0 || (DateTime.UtcNow - procurada).TotalSeconds < 5) return Erro(r.Substring(1));
                procurada = DateTime.MinValue;
            }
        }

        private static string Gravar(Alvo a, List<Mudanca> mudancas, bool semCopia)
        {
            if (mudancas.Count == 0) return Erro("Nada para gravar.");
            return ComTravas(a, semCopia, delegate { return a.Recusar(mudancas); }, delegate { return a.Gravar(mudancas); });
        }

        private static string Transferir(AlvoJogador a, uint destino, bool semCopia)
        {
            return ComTravas(a, semCopia, a.PodeTransferir, delegate { return a.Transferir(destino); });
        }

        // Confere tudo; copia o save se esta versao dele ainda nao tem copia; e na hora de gravar confere tudo de novo.
        private static string ComTravas(Alvo a, bool semCopia, Func<string> recusar, Func<string> gravar)
        {
            string motivo = Procurar(true);
            if (motivo != null) return Erro(motivo);
            const string FaltaCopia = "\rcopiar";
            string save = "";
            for (int vez = 0; vez < 2; vez++)
            {
                bool copiado = vez > 0;
                string r = Ponte.NoJogo(a.Tudo(), delegate(Dictionary<string, string> resp)
                {
                    a.Respostas = resp;
                    string aqui = Copia.NomeDoSave(a.R(NomeDoSave)), e = Conferencia.Ocupado(delegate(string s) { return a.R(Jogo + s); });
                    if (e != null) return Erro("Não gravei: " + e + ".");
                    if (copiado && aqui != save) return Erro("Não gravei: o save mudou no meio.");
                    save = aqui;
                    e = a.Ler(memoria) ?? recusar();
                    if (e != null) return Erro("Não gravei: " + e.TrimEnd('.') + ".");
                    if (!semCopia && !copiado && !TemCopia(save)) return FaltaCopia;
                    string frase = gravar();
                    if (frase.StartsWith("\r", StringComparison.Ordinal))
                    {
                        Plugin.Registro.LogWarning("Ponte, UID " + a.Uid + ": " + frase.Substring(1));
                        return Erro("Não gravei: " + frase.Substring(1) + ".");
                    }
                    e = a.Ler(memoria);
                    return "gravado\t" + frase + "\n" + (e == null ? a.Descrever() : "");
                });
                if (r != FaltaCopia) return r;
                motivo = Copiar(save);
                if (motivo != null) return "semcopia\t" + motivo + "\n";
            }
            return Erro("Não gravei: não consegui terminar a cópia do save.");
        }

        // ---------- a copia do save ----------

        private static string PastaDasCopias() { return Path.Combine(Copia.PastaDoFM(), "backups do editor"); }

        private static bool TemCopia(string save)
        {
            string arquivo = Copia.ArquivoDoSave(Copia.PastaDoFM(), save);
            try { return arquivo != null && Copia.JaExiste(arquivo, PastaDasCopias()); }
            catch (IOException) { return false; }
        }

        private static string Copiar(string save)
        {
            string arquivo = Copia.ArquivoDoSave(Copia.PastaDoFM(), save);
            string motivo = arquivo == null ? save == "" ? "o jogo não disse o nome do save" : "não achei o arquivo deste save" : Copia.Fazer(arquivo, PastaDasCopias());
            if (motivo == null) Plugin.Registro.LogInfo("Save copiado: " + Copia.Destino(arquivo, PastaDasCopias()));
            else Plugin.Registro.LogWarning("Sem copia do save \"" + save + "\": " + motivo);
            return motivo;
        }

        // ---------- registro ----------

        /// Anota a edicao no log e em edicoes.log.
        public static void Anotar(string nome, uint uid, List<Mudanca> mudancas)
        {
            string registro = "";
            foreach (Mudanca m in mudancas) registro += " " + m.Atributo + " " + m.Antes + ">" + m.Depois;
            Plugin.Registro.LogInfo("Gravado " + nome + " UID " + uid + ":" + registro);
            Anotar(nome + " uid=" + uid + registro);
        }

        public static void Anotar(string linha)
        {
            string pasta = Path.Combine(Paths.BepInExRootPath, "editoringame");
            Directory.CreateDirectory(pasta);
            File.AppendAllText(Path.Combine(pasta, "edicoes.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + linha + Environment.NewLine);
        }

        // Quanto vale uma libra na moeda escolhida no FM, e como o jogo escreve cada valor pedido.
        private static string Moeda(string[] p)
        {
            return Ponte.NoJogo(new List<string>(), delegate
            {
                var s = new StringBuilder("info:cambio\t" + NaMoeda.Cambio().ToString("R", CultureInfo.InvariantCulture) + "\n");
                for (int i = 1; i < p.Length; i++) s.Append("moeda:" + p[i] + "\t" + NaMoeda.EmDinheiro(double.Parse(p[i], CultureInfo.InvariantCulture)) + "\n");
                return s.ToString();
            });
        }

        // ---------- os tres tipos de ficha ----------

        /// Quem vai ser visto ou editado. Fora de Tudo, so e usado na thread do jogo, com as respostas do mesmo quadro.
        private abstract class Alvo
        {
            public int Id;
            public uint Uid;
            public Dictionary<string, string> Respostas;
            protected readonly Dictionary<string, int> valores = new Dictionary<string, int>(), originais = new Dictionary<string, int>();
            protected Dictionary<string, string> bloqueios = new Dictionary<string, string>();
            protected readonly Dictionary<string, string> infos = new Dictionary<string, string>();
            protected readonly Dictionary<string, int> curada = new Dictionary<string, int>();
            protected Memoria m;

            protected abstract string Tipo { get; }
            protected abstract IEnumerable<string> Perguntas();
            /// Le a memoria e confere cada parte. Null, ou por que nao da nem para mostrar.
            public abstract string Ler(Memoria memoria);
            /// Os limites que valem para o conjunto das mudancas.
            protected abstract string Limites(Dictionary<string, int> novos);
            /// Grava uma parte. Null se deu certo.
            protected abstract string GravarParte(string parte, List<Mudanca> mudancas);
            protected abstract void Guardar(string parte, List<Mudanca> mudancas);
            protected abstract string Frase(List<string> partes, List<Mudanca> mudancas);

            public List<string> Tudo()
            {
                var r = new List<string>(Perguntas());
                foreach (string s in Rotulos.Ocupado) r.Add(Jogo + s);
                r.Add(NomeDoSave);
                r.Add(Hoje);
                return r;
            }

            public string R(string pergunta)
            {
                string t;
                return Respostas.TryGetValue(pergunta, out t) ? t : null;
            }

            protected DateTime? DataDeHoje { get { return Conferencia.Dia(R(Hoje)); } }

            protected string Info(string pergunta) { return R(pergunta) ?? ""; }

            protected string ConferirUid(string pergunta)
            {
                long n;
                if (!Conferencia.Numero(R(pergunta), out n) || n == 0) return "o jogo não respondeu quem é. Tente de novo";
                uint u = unchecked((uint)n);
                if (Uid != 0 && Uid != u) return "o save mudou desde que a lista foi lida. Atualize os números";
                Uid = u;
                return null;
            }

            protected void Recomecar(Memoria memoria)
            {
                m = memoria;
                valores.Clear();
                originais.Clear();
                bloqueios = new Dictionary<string, string>();
                infos.Clear();
                curada.Clear();
                DateTime? hoje = DataDeHoje;
                if (hoje.HasValue) infos["hoje"] = hoje.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            protected static void Juntar(Dictionary<string, int> em, Dictionary<string, int> de)
            {
                if (de != null) foreach (KeyValuePair<string, int> v in de) em[v.Key] = v.Value;
            }

            protected void Bloquear(string parte, string motivo) { if (motivo != null) bloqueios[parte] = motivo; }

            public string Descrever()
            {
                var s = new StringBuilder();
                foreach (KeyValuePair<string, int> v in valores) s.Append("valor:" + v.Key + "\t" + v.Value + "\n");
                foreach (KeyValuePair<string, int> v in originais) s.Append("original:" + v.Key + "\t" + v.Value + "\n");
                foreach (KeyValuePair<string, int> v in curada) s.Append("curada:" + v.Key + "\t" + v.Value + "\n");
                foreach (KeyValuePair<string, string> v in bloqueios) s.Append("bloqueio:" + v.Key + "\t" + v.Value + "\n");
                foreach (KeyValuePair<string, string> v in infos) s.Append("info:" + v.Key + "\t" + v.Value.Replace('\t', ' ').Replace('\n', ' ') + "\n");
                return s.Append("info:uid\t" + Uid + "\n").ToString();
            }

            public string Recusar(List<Mudanca> mudancas)
            {
                var novos = new Dictionary<string, int>();
                foreach (Mudanca x in mudancas)
                {
                    string parte = Regras.Grupo(Tipo, x.Atributo), motivo;
                    if (parte == null || novos.ContainsKey(x.Atributo)) return "o campo " + x.Atributo + " não pode ser editado";
                    if (bloqueios.TryGetValue("geral", out motivo) || bloqueios.TryGetValue(parte, out motivo)) return motivo;
                    if (!valores.ContainsKey(x.Atributo) || valores[x.Atributo] != x.Antes) return "algum valor mudou desde que a ficha foi aberta. Abra de novo e repita";
                    novos[x.Atributo] = x.Depois;
                }
                return Limites(novos);
            }

            /// Grava parte por parte. Se uma falha, desfaz as anteriores. Devolve a frase para a tela, ou "\r" e o motivo.
            public string Gravar(List<Mudanca> mudancas)
            {
                var partes = new List<string>();
                var de = new Dictionary<string, List<Mudanca>>();
                foreach (Mudanca x in mudancas)
                {
                    if (x.Antes == x.Depois) continue;
                    string parte = NaMemoria(Regras.Grupo(Tipo, x.Atributo));
                    if (!de.ContainsKey(parte)) { de[parte] = new List<Mudanca>(); partes.Add(parte); }
                    de[parte].Add(x);
                }
                if (partes.Count == 0) return "\rnada mudou";
                for (int i = 0; i < partes.Count; i++)
                {
                    string erro = GravarParte(partes[i], de[partes[i]]);
                    if (erro == null) continue;
                    string sobrou = "";
                    for (int k = i - 1; k >= 0; k--)
                    {
                        var volta = new List<Mudanca>();
                        foreach (Mudanca x in de[partes[k]]) volta.Add(new Mudanca { Atributo = x.Atributo, Antes = x.Depois, Depois = x.Antes });
                        if (GravarParte(partes[k], volta) != null) sobrou = ", e parte das mudanças ficou. Não salve o jogo e carregue o save de novo";
                    }
                    return "\r" + erro + sobrou;
                }
                foreach (string p in partes) Guardar(p, de[p]);
                return Frase(partes, mudancas);
            }

            /// Partes diferentes da tela que ficam no mesmo objeto da memoria.
            protected virtual string NaMemoria(string parte) { return parte; }
        }

        private class AlvoJogador : Alvo
        {
            private ulong onde;
            private Dictionary<string, int> dele, contrato, detalhes, lesoes, mercado;
            private bool semCondicao, sabeClube;
            private uint clube;

            protected override string Tipo { get { return "jogador"; } }

            private string P(string s) { return "pessoa:" + Id.ToString(CultureInfo.InvariantCulture) + "/" + s; }

            private string Dele(string s) { return R(P(s)); }

            protected override IEnumerable<string> Perguntas()
            {
                foreach (string s in Conferencia.PerguntasDoJogador()) yield return P(s);
                foreach (string s in new[] { "UniqueId", "Name", "Age", "PositionCombinedString", "ContractClub/Name" }) yield return P(s);
                yield return Elenco + "|UniqueId,Name,SquadNumber";
                yield return Jogo + OTime + "/Club/UniqueId";
                if (mapas.Mercado != null) foreach (string s in Conferencia.PerguntasDoMercado()) yield return P(s);
                if (mapas.Contrato == null) yield break;
                foreach (string s in Conferencia.PerguntasDosDetalhes(mapas.Contrato)) yield return P(s);
                yield return P(TipoDoContrato);
                yield return P(TempoReal);
            }

            private bool DoElenco()
            {
                string eu = "pessoa:" + Id.ToString(CultureInfo.InvariantCulture);
                foreach (KeyValuePair<string, string> r in Respostas) if (r.Value == eu && r.Key.StartsWith(Elenco + "#", StringComparison.Ordinal)) return true;
                return false;
            }

            private const string TipoDoContrato = "FullContract/ContractStatus/DisplayValue", TempoReal = "FullContract/ActualPlayingTime/DisplayValue";

            // Quem do elenco usa este numero, pelo que o jogo diz e pelo que gravamos hoje.
            private string DonoDaCamisa(int numero)
            {
                string eu = "pessoa:" + Id.ToString(CultureInfo.InvariantCulture);
                foreach (KeyValuePair<string, string> r in Respostas)
                {
                    if (!r.Key.StartsWith(Elenco + "#", StringComparison.Ordinal) || r.Key.EndsWith("/UniqueId", StringComparison.Ordinal) || r.Key.EndsWith("/Name", StringComparison.Ordinal) || r.Key.EndsWith("/SquadNumber", StringComparison.Ordinal) || r.Value == eu) continue;
                    long uid, n;
                    Dictionary<string, Mudanca> editado;
                    Mudanca m;
                    if (!Conferencia.Numero(R(r.Key + "/SquadNumber"), out n)) continue;
                    bool nossa = Conferencia.Numero(R(r.Key + "/UniqueId"), out uid) && Guardado.Contrato.TryGetValue(unchecked((uint)uid), out editado) && editado.TryGetValue("Camisa", out m) && m.Depois == numero;
                    if (n == numero || nossa) return R(r.Key + "/Name") ?? "outro jogador";
                }
                return null;
            }

            private string Chave { get { return Uid + " " + Copia.NomeDoSave(R(NomeDoSave)); } }

            public override string Ler(Memoria memoria)
            {
                Recomecar(memoria);
                string e = ConferirUid(P("UniqueId"));
                if (e != null) return e;
                onde = m.Onde(Uid);
                dele = m.AindaEh(Uid, onde) ? m.LerAtributos(onde) : null;
                if (dele == null) return "não achei este jogador na memória do jogo";
                Juntar(valores, dele);
                bool doElenco = DoElenco();
                ICollection<int> bits = m.Mapa.Caracteristicas.Keys;
                Func<string, int, List<int>> podem = delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Jogador, Uid, c, agora); };
                bloqueios = Conferencia.Jogador(dele, doElenco, Dele, podem, bits, delegate(int n) { return Guardado.Tem(Guardado.Quantidades, Chave, n); }, out semCondicao);
                Juntar(originais, Guardado.Originais(Guardado.Jogador, Uid, dele));
                infos["nome"] = Info(P("Name"));
                infos["idade"] = Info(P("Age"));
                infos["posicao"] = Info(P("PositionCombinedString"));
                infos["clube"] = Info(P("ContractClub/Name"));
                infos["doElenco"] = doElenco ? "1" : "";
                infos["semCondicao"] = semCondicao ? "1" : "";
                if (mapas.CA != null && mapas.CA.Serve(dele))
                {
                    double d;
                    if (!Guardado.Desvios.TryGetValue(Chave, out d)) d = mapas.CA.Desvio(dele);
                    infos["desvio"] = d.ToString("R", CultureInfo.InvariantCulture);
                }
                LerContrato();
                LerDetalhes(doElenco);
                LerMercado(doElenco);
                LerLesao();
                LerClube();
                return null;
            }

            private void LerContrato()
            {
                contrato = m.Mapa.Contrato.Count == 0 ? null : m.LerContrato(Uid, onde);
                Juntar(valores, contrato);
                if (contrato != null) infos["inicioDoContrato"] = contrato["InicioAno"].ToString(CultureInfo.InvariantCulture);
                Juntar(originais, Guardado.Originais(Guardado.Contrato, Uid, contrato));
                Bloquear("contrato", m.Mapa.Contrato.Count == 0 ? "Falta o mapa do contrato para esta versão do FM." :
                    Conferencia.Contrato(contrato, Dele, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Contrato, Uid, c, agora); }));
            }

            private void LerDetalhes(bool doElenco)
            {
                detalhes = null;
                if (contrato == null) return;
                if (mapas.Contrato != null) detalhes = m.LerDetalhes(Uid, onde);
                if (detalhes == null) { Bloquear("acordo", mapas.Contrato == null ? "Falta o mapa dos bônus e cláusulas para esta versão do FM." : "Não consegui ler os detalhes do contrato na memória."); return; }
                Juntar(valores, detalhes);
                Juntar(originais, Guardado.Originais(Guardado.Contrato, Uid, detalhes));
                foreach (KeyValuePair<string, string> b in Conferencia.Detalhes(mapas.Contrato, detalhes, doElenco, Dele, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Contrato, Uid, c, agora); },
                    delegate(int tipo, int n) { return Guardado.Tem(Guardado.VelhosDoContrato, Chave + " " + tipo, n); })) Bloquear(b.Key, b.Value);
                infos["inicio"] = Data(contrato["InicioAno"], contrato["InicioDia"] & 0x1FF);
                infos["entrou"] = Data(detalhes["EntrouAno"], detalhes["EntrouDia"]);
                infos["tipoDeContrato"] = Info(P(TipoDoContrato));
                infos["tempoReal"] = Info(P(TempoReal));
            }

            private static string Data(int ano, int dia) { return ano <= 1901 || ano > 3000 || dia < 1 || dia > 366 ? "" : new DateTime(ano, 1, 1).AddDays(dia - 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

            // O valor de mercado e so para ver, e sai ate de quem nao tem contrato.
            private void LerMercado(bool doElenco)
            {
                mercado = null;
                if (mapas.Mercado == null) return;
                int? valor = m.LerValor(Uid, onde);
                if (valor.HasValue) infos["valor"] = valor.Value == MapaMercado.ForaDoMercado ? "fora" : valor.Value.ToString(CultureInfo.InvariantCulture);
                infos["faixaDeValor"] = Info(P(Conferencia.FaixaDeValor));
                if (contrato == null) return;
                mercado = m.LerMercado(Uid, onde);
                if (mercado == null) { Bloquear("situacao", "Não consegui ler a situação de transferência na memória."); return; }
                Juntar(valores, mercado);
                Juntar(originais, Guardado.Originais(Guardado.Contrato, Uid, mercado));
                long meu, dele1;
                bool daqui = doElenco && Conferencia.Numero(R(Jogo + OTime + "/Club/UniqueId"), out meu) && Conferencia.Numero(Dele(Conferencia.ClubeDoContrato), out dele1) && meu == dele1;
                int fixos = detalhes == null ? -1 : Conferencia.BonusFixos(mapas.Contrato, detalhes);
                foreach (KeyValuePair<string, string> b in Conferencia.Mercado(mercado, valor, daqui, fixos, Dele, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Contrato, Uid, c, agora); }, NaMoeda.EmDinheiro)) Bloquear(b.Key, b.Value);
                if (daqui) infos["daqui"] = "1";
                for (int i = 0; fixos >= 0 && i < Conferencia.QuantosPremios(mercado); i++) infos["premio" + i] = Info(P(Conferencia.Premios) + "#" + (fixos + i) + "/AddOnNameString");
            }

            // O jogo pode seguir mostrando os numeros de antes ate o dia passar; e de um tipo que ele nao tinha, mostra zero.
            private void GuardarItens()
            {
                foreach (TipoDeItem t in mapas.Contrato.Itens.Values)
                {
                    bool tinha = false;
                    for (int i = 0; i < detalhes["Itens"]; i++)
                    {
                        if (detalhes["Item" + i + "Tipo"] != t.Tipo) continue;
                        tinha = true;
                        Guardado.Somar(Guardado.VelhosDoContrato, Chave + " " + t.Tipo, t.Principal(detalhes["Item" + i + "Valor"], detalhes["Item" + i + "Extra"]));
                    }
                    if (!tinha) Guardado.Somar(Guardado.VelhosDoContrato, Chave + " " + t.Tipo, 0);
                }
            }

            private void LerLesao()
            {
                lesoes = m.LerLesoes(Uid, onde);
                string motivo = Conferencia.DaLesao(lesoes, Dele);
                Dictionary<string, DateTime> inicio = motivo == null && lesoes.Count > 0 ? m.InicioDasLesoes(Uid, onde) : null;
                DateTime? hoje = DataDeHoje;
                if (motivo == null && lesoes.Count > 0 && (inicio == null || !hoje.HasValue)) motivo = "O jogo não informou a data da lesão.";
                int minimo = 0, maximo = 0;
                if (motivo == null)
                    foreach (KeyValuePair<string, int> l in lesoes)
                    {
                        int dias = inicio.ContainsKey(l.Key) ? (int)(hoje.Value - inicio[l.Key]).TotalDays : -1;
                        if (dias < 0) { motivo = "A data da lesão não faz sentido."; break; }
                        minimo = Math.Max(minimo, (l.Value >> 16) - dias);
                        maximo = Math.Max(maximo, (l.Value & 0xFFFF) - dias);
                        if (Memoria.PrecisaCurar(l.Value, dias)) curada[l.Key] = Memoria.DuracaoCurada(l.Value, dias);
                    }
                Bloquear("lesao", motivo);
                if (motivo != null) { curada.Clear(); return; }
                Juntar(valores, lesoes);
                Juntar(originais, Guardado.Originais(Guardado.Lesoes, Uid, lesoes));
                if (lesoes.Count == 0) return;
                infos["lesao"] = Info(P(Conferencia.Lesao));
                infos["lesaoMin"] = minimo.ToString(CultureInfo.InvariantCulture);
                infos["lesaoMax"] = maximo.ToString(CultureInfo.InvariantCulture);
            }

            private void LerClube()
            {
                uint antes;
                bool transferido = Guardado.ClubeDeAntes.TryGetValue(Uid, out antes);
                string motivo = m.PodeTransferir(Uid, onde, out clube);
                sabeClube = motivo == null;
                if (motivo == null) motivo = Conferencia.Clube(clube, Dele, transferido ? antes : (uint?)null);
                Bloquear("transferencia", motivo);
                if (clube != 0) infos["clubeUid"] = clube.ToString(CultureInfo.InvariantCulture);
                if (transferido && antes != clube) infos["clubeDeAntes"] = antes.ToString(CultureInfo.InvariantCulture);
                long meu;
                if (Conferencia.Numero(R(Jogo + OTime + "/Club/UniqueId"), out meu) && meu > 0) infos["meuClube"] = meu.ToString(CultureInfo.InvariantCulture);
            }

            protected override string Limites(Dictionary<string, int> novos)
            {
                Dictionary<string, int> doContrato = new Dictionary<string, int>(), dosDetalhes = new Dictionary<string, int>(), doMercado = new Dictionary<string, int>(), daLesao = new Dictionary<string, int>(), outros = new Dictionary<string, int>();
                foreach (KeyValuePair<string, int> n in novos)
                {
                    string g = Regras.Grupo("jogador", n.Key);
                    (g == "contrato" ? doContrato : NaMemoria(g) == "detalhes" ? dosDetalhes : NaMemoria(g) == "mercado" ? doMercado : g == "lesao" ? daLesao : outros)[n.Key] = n.Value;
                }
                return (outros.Count == 0 ? null : Regras.Jogador(dele, outros, originais, semCondicao, DataDeHoje)) ??
                    (contrato == null ? null : Regras.Contrato(contrato, doContrato, originais, DataDeHoje)) ??
                    (dosDetalhes.Count == 0 ? null : Regras.Detalhes(mapas.Contrato, detalhes, dosDetalhes, originais, dele.ContainsKey("PosGK") && dele["PosGK"] >= Memoria.PosicaoBoa, DonoDaCamisa)) ??
                    (doMercado.Count == 0 ? null : Regras.Mercado(mercado, doMercado, originais, DataDeHoje, FimDoContrato(doContrato))) ?? Regras.Lesao(daLesao, curada, originais);
            }

            private DateTime FimDoContrato(Dictionary<string, int> novos)
            {
                int ano, dia;
                if (!novos.TryGetValue("FimAno", out ano)) ano = contrato["FimAno"];
                if (!novos.TryGetValue("FimDia", out dia)) dia = contrato["FimDia"];
                return new DateTime(ano, 1, 1).AddDays(dia - 1);
            }

            protected override string NaMemoria(string parte)
            {
                if (parte == "situacao" || parte == "preco" || parte == "inicio" || parte == "premios") return "mercado";
                return parte == "contrato" || parte == "lesao" ? parte : parte == "acordo" || parte == "tempo" || parte == "camisa" || parte == "felicidade" ? "detalhes" : "geral";
            }

            protected override string GravarParte(string parte, List<Mudanca> mudancas)
            {
                if (parte == "contrato") return m.GravarContrato(Uid, onde, mudancas);
                if (parte == "detalhes") return m.GravarDetalhes(Uid, onde, mudancas);
                if (parte == "mercado") return m.GravarMercado(Uid, onde, mudancas);
                if (parte == "lesao") return m.GravarLesoes(Uid, onde, mudancas);
                return m.Gravar(Uid, onde, mudancas);
            }

            // Chamada depois de gravar, mas "dele" ainda e o que foi lido antes.
            protected override void Guardar(string parte, List<Mudanca> mudancas)
            {
                string nome = Info(P("Name"));
                if (parte == "geral")
                {
                    if (mapas.CA != null && mapas.CA.Serve(dele) && !Guardado.Desvios.ContainsKey(Chave)) Guardado.Desvios[Chave] = mapas.CA.Desvio(dele);
                    if (dele.ContainsKey(Mapa.CampoDoBit(0))) Guardado.Somar(Guardado.Quantidades, Chave, Conferencia.Quantas(dele, m.Mapa.Caracteristicas.Keys));
                }
                bool doContrato = parte == "contrato" || parte == "detalhes" || parte == "mercado";
                if (parte == "detalhes") GuardarItens();
                Guardado.Registrar(doContrato ? Guardado.Contrato : parte == "lesao" ? Guardado.Lesoes : Guardado.Jogador, Uid, mudancas);
                Anotar((doContrato ? "contrato de " : parte == "lesao" ? "lesao de " : "") + nome, Uid, mudancas);
            }

            protected override string Frase(List<string> partes, List<Mudanca> mudancas)
            {
                bool lesao = partes.Contains("lesao"), semClube = !DoElenco() && Info(P("ContractClub/Name")) == "";
                string s = partes.Count == 1 && lesao ? "Gravado." : "Gravado. Aparece no jogo depois que você passar o dia.";
                if (lesao) s += semClube ? " Ele recupera a condição, mas sem clube pode seguir marcado como lesionado." : " O jogo dá a alta em até duas semanas.";
                if (!DoElenco() && mudancas.Exists(delegate(Mudanca x) { return x.Atributo == "Situacao"; })) s += " O clube dele ainda pode mudar de ideia.";
                return s + " Salve o jogo para manter.";
            }

            public string PodeTransferir()
            {
                string motivo;
                return bloqueios.TryGetValue("geral", out motivo) || bloqueios.TryGetValue("transferencia", out motivo) ? motivo : sabeClube ? null : "não achei o clube dele";
            }

            public string Transferir(uint destino)
            {
                string erro = m.Transferir(Uid, onde, destino, m.OndeClube(destino));
                if (erro != null) return "\r" + erro;
                // Se o jogo ainda responde o clube de antes da primeira troca do dia, e esse que vale.
                long n;
                Guardado.ClubeDeAntes[Uid] = Conferencia.Numero(Dele(Conferencia.ClubeDoContrato), out n) && unchecked((uint)n) != destino ? unchecked((uint)n) : clube;
                string registro = "Transferido " + Info(P("Name")) + " UID " + Uid + ": clube " + clube + ">" + destino;
                Plugin.Registro.LogInfo(registro);
                Anotar(registro);
                return "Transferido. Passe o dia para o jogo mostrar tudo e salve para manter.";
            }
        }

        private class AlvoComissao : Alvo
        {
            private ulong onde;
            private Dictionary<string, int> dela;

            protected override string Tipo { get { return "comissao"; } }

            private string P(string s) { return "pessoa:" + Id.ToString(CultureInfo.InvariantCulture) + "/" + s; }

            protected override IEnumerable<string> Perguntas()
            {
                foreach (string s in Conferencia.PerguntasDaComissao()) yield return P(s);
                foreach (string s in new[] { "UniqueId", "Name", "PrimaryClubJobRecord/JobString" }) yield return P(s);
            }

            public override string Ler(Memoria memoria)
            {
                Recomecar(memoria);
                string e = m.Comissao == null ? "falta o mapa da comissão para esta versão do FM" : ConferirUid(P("UniqueId"));
                if (e != null) return e;
                infos["nome"] = Info(P("Name"));
                infos["cargo"] = Info(P("PrimaryClubJobRecord/JobString"));
                onde = m.OndeComissao(Uid);
                dela = m.LerComissao(Uid, onde);
                Juntar(valores, dela);
                Juntar(originais, Guardado.Originais(Guardado.Comissao, Uid, dela));
                Bloquear("geral", Conferencia.Comissao(dela, m.Comissao, delegate(string s) { return R(P(s)); }, delegate(string c, int n) { return Guardado.Tem(Guardado.VelhosDaComissao, Uid + c, n); }));
                return null;
            }

            protected override string Limites(Dictionary<string, int> novos) { return null; }

            protected override string GravarParte(string parte, List<Mudanca> mudancas) { return m.GravarComissao(Uid, onde, mudancas); }

            protected override void Guardar(string parte, List<Mudanca> mudancas)
            {
                foreach (Mudanca x in mudancas) Guardado.Somar(Guardado.VelhosDaComissao, Uid + x.Atributo, m.Comissao.Exibido(x.Atributo, x.Antes));
                Guardado.Registrar(Guardado.Comissao, Uid, mudancas);
                Anotar("comissao " + Info(P("Name")), Uid, mudancas);
            }

            protected override string Frase(List<string> partes, List<Mudanca> mudancas) { return "Gravado. Aparece no jogo depois que você passar o dia. Salve o jogo para manter."; }
        }

        private class AlvoClube : Alvo
        {
            private ulong onde, ondeEstadio;
            private int estadio;

            protected override string Tipo { get { return "clube"; } }

            private string C(string s) { return (Id < 0 ? Jogo + OTime + "/Club" : "clube:" + Id.ToString(CultureInfo.InvariantCulture)) + "/" + s; }

            private string E(string s) { return (Id < 0 ? Jogo + OTime : "clube:" + Id.ToString(CultureInfo.InvariantCulture) + "/MainTeam") + "/Stadium" + s; }

            protected override IEnumerable<string> Perguntas()
            {
                foreach (string s in Conferencia.PerguntasDoClube()) yield return C(s);
                foreach (string s in Conferencia.DoEstadio) yield return E("/" + s);
                yield return E("");
                yield return C("UniqueId");
                yield return C("Name");
            }

            public override string Ler(Memoria memoria)
            {
                Recomecar(memoria);
                string e = m.Clube == null ? "falta o mapa do clube para esta versão do FM" : ConferirUid(C("UniqueId"));
                if (e != null) return Id < 0 && Uid == 0 ? "o jogo não informou qual é o seu clube" : e;
                infos["nome"] = Info(C("Name"));
                onde = m.OndeClube(Uid);
                Func<string, string> jogo = delegate(string s) { return R(C(s)); };
                Dictionary<string, int> v = m.LerFinancas(Uid, onde);
                if (v == null) return "não achei este clube na memória do jogo";
                Juntar(valores, v);
                Juntar(originais, Guardado.Originais(Guardado.Dinheiro, Uid, v));
                Bloquear("dinheiro", Conferencia.Dinheiro(v, jogo, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Dinheiro, Uid, c, agora); }));
                v = m.Instalacoes == null ? null : m.LerInstalacoes(Uid, onde);
                Juntar(valores, v);
                Juntar(originais, Guardado.Originais(Guardado.Instalacoes, Uid, v));
                Bloquear("instalacoes", m.Instalacoes == null ? "Falta o mapa das instalações para esta versão do FM." : Conferencia.Instalacoes(v, jogo, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Instalacoes, Uid, c, agora); }));
                LerEstadio();
                return null;
            }

            private void LerEstadio()
            {
                if (m.Estadio == null) { Bloquear("estadio", "Falta o mapa do estádio para esta versão do FM."); return; }
                string qual = R(E("")) ?? "";
                if (!qual.StartsWith("estadio:", StringComparison.Ordinal)) { Bloquear("estadio", "O jogo não informou o estádio deste clube."); return; }
                estadio = int.Parse(qual.Substring(8), CultureInfo.InvariantCulture);
                ondeEstadio = m.OndeEstadio(estadio);
                Dictionary<string, int> v = m.LerEstadio(estadio, ondeEstadio);
                Juntar(valores, v);
                Juntar(originais, Guardado.Originais(Guardado.Estadio, (uint)estadio, v));
                infos["estadio"] = Info(E("/Name"));
                Bloquear("estadio", Conferencia.Estadio(v, v == null ? "" : m.NomeDoEstadio(ondeEstadio), delegate(string s) { return R(E("/" + s)); }, delegate(string c, int agora) { return Guardado.Possiveis(Guardado.Estadio, (uint)estadio, c, agora); }));
            }

            protected override string Limites(Dictionary<string, int> novos) { return null; }

            protected override string GravarParte(string parte, List<Mudanca> mudancas)
            {
                if (parte == "dinheiro") return m.GravarFinancas(Uid, onde, mudancas);
                if (parte == "instalacoes") return m.GravarInstalacoes(Uid, onde, mudancas);
                return m.GravarEstadio(estadio, ondeEstadio, mudancas);
            }

            protected override void Guardar(string parte, List<Mudanca> mudancas)
            {
                Guardado.Registrar(parte == "dinheiro" ? Guardado.Dinheiro : parte == "instalacoes" ? Guardado.Instalacoes : Guardado.Estadio, parte == "estadio" ? (uint)estadio : Uid, mudancas);
                Anotar(parte == "estadio" ? "estadio " + Info(E("/Name")) : (parte == "dinheiro" ? "clube " : "instalacoes ") + Info(C("Name")), parte == "estadio" ? (uint)estadio : Uid, mudancas);
            }

            protected override string Frase(List<string> partes, List<Mudanca> mudancas)
            {
                bool reputacao = mudancas.Exists(delegate(Mudanca x) { return x.Atributo == "Reputacao"; });
                return "Gravado. Aparece no jogo depois que você passar o dia." + (reputacao ? " A reputação pode levar até um mês do jogo." : "") + " Salve o jogo para manter.";
            }
        }
    }
}
