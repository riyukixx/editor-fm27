// O treino pelo app: le o que as telas de treino do FM mostram e muda pelo mesmo pedido que elas fazem ao jogo (SendEvent).
// Nada aqui escreve na memoria: quem muda e o proprio jogo, como se a pessoa tivesse escolhido na tela.
//
// Perguntas, junto com as de Perguntas.cs. A resposta que for um registro, ou uma lista deles, vem em JSON:
//   treino:<pessoa>/AdditionalFocus      semana:2027-06-21/TrainingScheduleWeek      semana:2027-06-21:1/TrainingSchedules
//   tatica/TacticalEffectiveness
// Pedido "treinar", depois uma linha por mudanca, com os campos separados por tab:
//   foco|intensidade|posicao|semBola <pessoa> <uid> <antes> <depois>
//   semana <segunda-feira> <categoria> <plano>          sessao <dia> <qual, de 0 a 2> <antes> <depois>
// Resposta: "treino:<linha>" com "ok" ou com o motivo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using SI.Interop;
using DateTime = System.DateTime;
using Lista = Il2CppSystem.Collections.Generic.List<SI.Core.TypedValue>;

namespace EditorInGame
{
    internal static class Treino
    {
        // O que identifica cada objeto para o jogo. Os numeros de cada tipo estao em mapa-treino.json.
        private const uint Tipo = 825307168, Sessao = 1198877028, Humano = 1348620377, OTime = 1416914273, DoJogador = 1348825715, Jeito = 1416196963, Numero = 1685218662, Slot = 1651271022,
            QualCalendario = 825241632, HumanoDoCalendario = 1214805357, TimeDoCalendario = 1415930221;

        // Os campos dos registros que voltam para o jogo.
        private const uint Valor = 1886680684, Posicao = 1349481321, Dia = 1131498817, Dados = 1702257780, Plano = 1953723504, IdDoPlano = 1970170212, Controle = 1832409396, Reserva = 1698255955,
            Qual = 1382758229, TipoDaSessao = 1330735726, LinhaDoFoco = 1916366157, LinhaDaPosicao = 1484020313, LinhaSemBola = 1177831020;

        /// Diz de que time e de que tecnico e o treino. A ponte pergunta isto antes das outras.
        public const string Base = "GameCurrentManagerClubTeam/TeamTraining";

        private const string Raiz = "editoringame_treino";

        internal class DeQuem { public int Sessao, Humano, Time; }

        // ---------- o mapa ----------

        private static Dictionary<string, long> mapa;
        private static string falta;

        /// Null se da para usar; senao, por que nao.
        public static string SemMapa()
        {
            if (mapa != null) return falta;
            var m = new Dictionary<string, long>();
            string arquivo = Path.Combine(Path.GetDirectoryName(typeof(Treino).Assembly.Location), "mapa-treino.json"), t = File.Exists(arquivo) ? File.ReadAllText(arquivo) : "";
            foreach (Match x in Regex.Matches(t, "\"(\\w+)\": *(-?\\d+)")) m[x.Groups[1].Value] = long.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture);
            falta = t.Contains("\"" + Plugin.VersaoDoJogo() + "\"") && m.Count == 16 ? null : "o treino precisa de um mapa novo para esta versão do FM";
            mapa = m;
            return falta;
        }

        // ---------- os objetos ----------

        public static bool Eh(string pergunta) { return Regex.IsMatch(pergunta, "^(treino:|semana:|tatica/)"); }

        /// O TeamTraining que o jogo respondeu, ou null.
        public static DeQuem Ler(TypedValue v)
        {
            InteropReference r = v == null || v.IsNull ? null : v.Get().TryCast<InteropReference>();
            if (r == null) return null;
            var q = new DeQuem { Sessao = Id(r, Sessao), Humano = Id(r, Humano), Time = Id(r, OTime) };
            return q.Humano < 0 || q.Time < 0 ? null : q;
        }

        private static int Id(InteropReference r, uint qual)
        {
            var l = r.m_id;
            for (int i = 0; l != null && i < l.Count; i++) if (l[i].m_id == qual) return l[i].m_value;
            return -1;
        }

        private static Il2CppSystem.Collections.Generic.List<InteropReference.Pair> Ids(params long[] pares)
        {
            var l = new Il2CppSystem.Collections.Generic.List<InteropReference.Pair>();
            for (int i = 0; i < pares.Length; i += 2) l.Add(new InteropReference.Pair((uint)pares[i], (int)pares[i + 1]));
            return l;
        }

        /// O objeto de uma pergunta. nome: o que vem antes da barra.
        public static Il2CppSystem.Object Objeto(string nome, DeQuem q)
        {
            if (nome == "tatica") return new TeamTacticReference(Ids(Tipo, mapa["tatica"], Sessao, q.Sessao, Slot, mapa["slot"], Numero, q.Time));
            if (nome.StartsWith("semana:", StringComparison.Ordinal))
                return new CalendarReference(Ids(QualCalendario, mapa["calendarioDeTreino"], Tipo, mapa["calendario"], Sessao, q.Sessao, HumanoDoCalendario, q.Humano, TimeDoCalendario, q.Time));
            int pessoa = Id(new PersonReference(int.Parse(nome.Substring(7), CultureInfo.InvariantCulture)), Numero);
            return new PlayerTrainingReference(Ids(Tipo, mapa["treino"], Sessao, q.Sessao, Humano, q.Humano, DoJogador, pessoa, Jeito, mapa["jeito"]));
        }

        /// Onde pendurar o objeto. Muitas respostas dependem de quem pergunta e do dia: o jogo procura isso nos vizinhos, pelo nome.
        /// O que for pendurado aqui sai de tras para a frente: os de dentro antes dos de fora.
        public static string Lugar(Bindings dados, string nome, DeQuem q, int qual, List<Bindings.Key> pendurados)
        {
            if (pendurados.Count == 0)
            {
                pendurados.Add(Ligacao.Pendurar(dados, Raiz, Caixa(0)));
                foreach (string s in new[] { "Judge", "human" }) pendurados.Add(Ligacao.Pendurar(dados, Raiz + Bindings.Separator + s, new PersonReference(Ids(Tipo, mapa["comum"], Sessao, q.Sessao, Numero, q.Humano))));
                pendurados.Add(Ligacao.Pendurar(dados, Raiz + Bindings.Separator + "team", new TeamReference(Ids(Tipo, mapa["comum"], Sessao, q.Sessao, Numero, q.Time))));
            }
            string onde = Raiz + Bindings.Separator + "p" + qual.ToString(CultureInfo.InvariantCulture);
            string[] p = nome.Split(':');
            if (p[0] == "semana")
            {
                pendurados.Add(Ligacao.Pendurar(dados, onde, Caixa(0)));
                onde += Bindings.Separator;
                pendurados.Add(Ligacao.Pendurar(dados, onde + "Date", Data(p[1]).BoxIl2CppObject()));
                // A lista das sessoes so vem com estes tres, com qualquer valor.
                foreach (string s in new[] { "MonthIndex", "TrainingSessionCategory", "TrainingSessionDayIndex" }) pendurados.Add(Ligacao.Pendurar(dados, onde + s, Caixa(0)));
                if (p.Length > 2)
                {
                    var escolhida = new DynamicReference(1);
                    escolhida.InsertOrAssign(Valor, Inteiro(int.Parse(p[2], CultureInfo.InvariantCulture)));
                    pendurados.Add(Ligacao.Pendurar(dados, onde + "TrainingScheduleCategory", escolhida));
                }
            }
            return p[0] == "semana" ? onde + "x" : onde;
        }

        private static GameDate Data(string t)
        {
            DateTime d = DateTime.ParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            return new GameDate(new Il2CppSystem.DateTime(d.Year, d.Month, d.Day));
        }

        internal static Il2CppSystem.Object Caixa(int n) { return DynamicNumber.Create<int>(n).BoxIl2CppObject(); }

        private static TypedValue Inteiro(int n) { return TypedValue.CreateFromBoxed(Caixa(n)); }

        // ---------- as respostas em JSON ----------

        private static readonly Dictionary<uint, string> nomes = new Dictionary<uint, string>();

        private static string Nome(uint id)
        {
            string n;
            if (nomes.TryGetValue(id, out n)) return n;
            // Alguns campos nao tem nome, e o jogo reclama em vez de dizer.
            try { n = new PropertyID(id).ToString().Split(':')[0]; } catch (Exception) { n = ""; }
            return nomes[id] = n.Length == 0 ? id.ToString(CultureInfo.InvariantCulture) : n;
        }

        /// O valor em JSON. O que esta vazio fica de fora.
        public static string Json(TypedValue v)
        {
            var s = new StringBuilder();
            Json(v, s);
            return s.ToString();
        }

        private static bool Vazio(TypedValue v) { return v == null || v.IsNull; }

        private static void Json(TypedValue v, StringBuilder s)
        {
            Il2CppSystem.Object o = Vazio(v) ? null : v.Get();
            if (o == null) { s.Append("null"); return; }
            Lista l = o.TryCast<Lista>();
            if (l != null)
            {
                s.Append('[');
                for (int i = 0; i < l.Count; i++) { if (i > 0) s.Append(','); Json(l[i], s); }
                s.Append(']');
                return;
            }
            Record r = o.TryCast<Record>();
            if (r != null)
            {
                bool primeiro = true;
                s.Append('{');
                foreach (var x in r)
                {
                    if (Vazio(x.Value) || x.Key == Controle) continue;
                    if (!primeiro) s.Append(',');
                    primeiro = false;
                    Texto(Nome(x.Key), s);
                    s.Append(':');
                    Json(x.Value, s);
                }
                s.Append('}');
                return;
            }
            string tipo = v.DataType == null ? "" : v.DataType.Name, t = Ligacao.Referencia(v) ?? v.AsString() ?? "";
            if (tipo == "Boolean") s.Append(t.ToLowerInvariant());
            else if (tipo == "GameDate") { DateTime? d = Conferencia.Dia(t); Texto(d.HasValue ? d.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "", s); }
            // Numero grande demais para o JavaScript vai como texto.
            else if (Regex.IsMatch(t, "^-?\\d{1,15}(\\.\\d+)?$") && tipo != "String") s.Append(t);
            else Texto(Ligacao.Limpar(t), s);
        }

        private static void Texto(string t, StringBuilder s)
        {
            s.Append('"');
            foreach (char c in t)
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ') s.Append(' ');
                else s.Append(c);
            s.Append('"');
        }

        // ---------- mudar ----------

        public static bool Atende(string linha) { return linha == "treinar"; }

        private class Mudanca
        {
            public string[] P;
            public string Motivo, Antes, Depois;
            public string T { get { return P[0]; } }
            public string Quem { get { return "treino:" + P[1] + "/"; } }
            public DateTime Quando { get { return DateTime.ParseExact(P[1], "yyyy-MM-dd", CultureInfo.InvariantCulture); } }
            public string Segunda { get { return Quando.AddDays(-(((int)Quando.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }
            public string DaSemana { get { return "semana:" + Segunda + "/"; } }
        }

        private const string Foco = "AdditionalFocus", Focos = "IndividualTrainingAdditionalFocusList", Intensidade = "TrainingIntensityOrRest", Intensidades = "IndividualTrainingIntensityList",
            NaPosicao = "TrainingPosition", Posicoes = "IndividualTrainingPositionList", SemBola = "OOPTraining", Semana = "TrainingScheduleWeek", Planos = "TrainingSchedules", Sessoes = "TrainingCategoryAndSessionsDropdown", QuemManda = "GeneralTrainingHumanControlled";

        /// Roda na thread da ponte.
        public static string Responder(List<string> linhas)
        {
            string e = SemMapa();
            if (e != null) return "erro\t" + e + "\n";
            var todas = new List<Mudanca>();
            var perguntas = new List<string>();
            try
            {
                for (int i = 1; i < linhas.Count; i++)
                {
                    var m = new Mudanca { P = linhas[i].Split('\t') };
                    m.Depois = m.P[m.P.Length - 1];
                    if (m.T != "semana") m.Antes = m.P[m.P.Length - 2];
                    todas.Add(m);
                    foreach (string s in Perguntas(m)) if (!perguntas.Contains(s)) perguntas.Add(s);
                }
            }
            catch (Exception x) { if (x is FormatException || x is IndexOutOfRangeException) return "erro\tpedido que não entendi\n"; throw; }
            if (todas.Count == 0) return "erro\tnada para mudar\n";
            foreach (string s in Rotulos.Ocupado) perguntas.Add("jogo/" + s);
            string r = Ponte.NoJogo(perguntas, delegate(Dictionary<string, string> resp)
            {
                string ocupado = Conferencia.Ocupado(delegate(string s) { string t; return resp.TryGetValue("jogo/" + s, out t) ? t : null; });
                if (ocupado != null) return "erro\tNão mudei: " + ocupado + ".\n";
                foreach (Mudanca m in todas) if (m.T != "sessao") Tentar(m, delegate { return Mandar(m, resp); });
                MandarSessoes(todas);
                return "";
            });
            if (r.Length > 0) return r;
            // O jogo muda no quadro seguinte. Rele e so diz que mudou o que mudou mesmo.
            Thread.Sleep(500);
            r = Ponte.NoJogo(perguntas, delegate
            {
                var s = new StringBuilder();
                for (int i = 0; i < todas.Count; i++)
                {
                    Mudanca m = todas[i];
                    if (m.Motivo == null) Tentar(m, delegate { return Agora(m) == m.Depois ? null : "o jogo não aceitou a mudança"; });
                    s.Append("treino:" + i.ToString(CultureInfo.InvariantCulture) + "\t" + (m.Motivo ?? "ok") + "\n");
                    Plugin.Registro.LogInfo("Treino " + string.Join(" ", m.P) + ": " + (m.Motivo ?? "ok"));
                }
                return s.ToString();
            });
            return r;
        }

        private static void Tentar(Mudanca m, Func<string> fazer)
        {
            try { m.Motivo = fazer(); }
            catch (Exception e) { m.Motivo = "o jogo não respondeu direito"; Plugin.Registro.LogWarning("Treino " + string.Join(" ", m.P) + ": " + e); }
        }

        private static IEnumerable<string> Perguntas(Mudanca m)
        {
            if (m.T == "semana") return new[] { m.DaSemana + Semana, m.DaSemana + QuemManda, "semana:" + m.Segunda + ":" + int.Parse(m.P[2], CultureInfo.InvariantCulture) + "/" + Planos };
            if (m.T == "sessao") return new[] { m.DaSemana + Semana, m.DaSemana + QuemManda, m.DaSemana + Sessoes };
            string uid = "pessoa:" + int.Parse(m.P[1], CultureInfo.InvariantCulture) + "/UniqueId";
            if (m.T == "foco") return new[] { uid, m.Quem + Foco, m.Quem + Focos };
            if (m.T == "intensidade") return new[] { uid, m.Quem + Intensidade, m.Quem + Intensidades };
            if (m.T == "posicao") return new[] { uid, m.Quem + NaPosicao, m.Quem + Posicoes };
            if (m.T == "semBola") return new[] { uid, m.Quem + SemBola };
            throw new FormatException();
        }

        private static Record Registro(string pergunta) { return Registro(Ponte.Valor(pergunta)); }

        private static Record Registro(TypedValue v) { Il2CppSystem.Object o = Vazio(v) ? null : v.Get(); return o == null ? null : o.TryCast<Record>(); }

        private static TypedValue Campo(Record r, uint qual)
        {
            if (r != null) foreach (var x in r) if (x.Key == qual) return x.Value;
            return null;
        }

        private static TypedValue Campo(Record r, string nome)
        {
            if (r != null) foreach (var x in r) if (Nome(x.Key) == nome) return x.Value;
            return null;
        }

        private static string Escrito(TypedValue v) { return Vazio(v) ? "" : v.AsString() ?? ""; }

        private static bool Sim(Record r, string nome) { return Escrito(Campo(r, nome)) == "True"; }

        // "23" ou, na posicao, "128:32768": a posicao e a funcao.
        private static string Codigo(Record r)
        {
            TypedValue v = Campo(r, Valor);
            Record dentro = Registro(v);
            if (dentro != null) return Codigo(dentro);
            TypedValue p = Campo(r, Posicao);
            return (Vazio(p) ? "" : Escrito(p) + ":") + Escrito(v);
        }

        // A opcao com este codigo, em qualquer altura da lista.
        private static TypedValue Opcao(TypedValue v, string codigo)
        {
            Il2CppSystem.Object o = Vazio(v) ? null : v.Get();
            if (o == null) return null;
            Lista l = o.TryCast<Lista>();
            if (l != null)
            {
                for (int i = 0; i < l.Count; i++) { TypedValue x = Opcao(l[i], codigo); if (x != null) return x; }
                return null;
            }
            Record r = o.TryCast<Record>();
            if (r == null) return null;
            if (!Vazio(Campo(r, Valor)) && Codigo(r) == codigo) return v;
            foreach (var x in r) { TypedValue achada = Opcao(x.Value, codigo); if (achada != null) return achada; }
            return null;
        }

        private static string Agora(Mudanca m)
        {
            if (m.T == "foco") return Codigo(Registro(Campo(Registro(m.Quem + Foco), LinhaDoFoco)));
            if (m.T == "intensidade")
            {
                Record r = Registro(m.Quem + Intensidade);
                string linha = Codigo(Registro(Campo(r, "IndividualTrainingIntensityRow")));
                return linha.Length > 1 || !Sim(r, "IndividualTrainingIntensityAutoSelected") ? linha : "-1"; // de 10 para cima e descanso, que vale mais que o automatico
            }
            if (m.T == "posicao") return Codigo(Registro(Campo(Registro(m.Quem + NaPosicao), "NewPositionAndRole")));
            if (m.T == "semBola") return Codigo(Registro(Campo(Registro(m.Quem + SemBola), LinhaSemBola)));
            if (m.T == "semana") return Escrito(Campo(Registro(m.DaSemana + Semana), "TrainingScheduleID"));
            return Escrito(Campo(ASessao(m), TipoDaSessao));
        }

        // A sessao da mudanca m, na semana dela.
        private static Record ASessao(Mudanca m)
        {
            string dia = m.Quando.DayOfWeek.ToString();
            Lista l = Vazio(Campo(Registro(Campo(Registro(m.DaSemana + Semana), dia)), "Events")) ? null : Campo(Registro(Campo(Registro(m.DaSemana + Semana), dia)), "Events").Get().TryCast<Lista>();
            for (int i = 0; l != null && i < l.Count; i++) { Record r = Registro(l[i]); if (Escrito(Campo(r, Qual)) == m.P[2]) return r; }
            return null;
        }

        // Cada tipo de sessao tem um maximo por semana: passou dele, o jogo apaga a opcao. Trocar uma por outra do mesmo tipo pode.
        private static bool Oferece(Mudanca m, List<Mudanca> todas)
        {
            foreach (Mudanca x in todas) if (x.T == "sessao" && x.DaSemana == m.DaSemana && x.Antes == m.Depois) return true;
            TypedValue lista = Campo(Registro(m.DaSemana + Sessoes), "Dropdown");
            Lista grupos = Vazio(lista) ? null : lista.Get().TryCast<Lista>();
            for (int i = 0; grupos != null && i < grupos.Count; i++)
            {
                TypedValue de = Campo(Registro(grupos[i]), "ChildList");
                Lista tipos = Vazio(de) ? null : de.Get().TryCast<Lista>();
                for (int k = 0; tipos != null && k < tipos.Count; k++)
                {
                    Record r = Registro(tipos[k]);
                    if (Codigo(Registro(Campo(r, "RowData"))) == m.Depois) return !Sim(r, "Disabled");
                }
            }
            return false;
        }

        private static void Pedir(string evento, Il2CppSystem.Object alvo, TypedValue dado)
        {
            GameSubsystems.Get<GameInteropSubsystem>().SendEvent((uint)mapa[evento], alvo.TryCast<InteropReference>(), dado);
        }

        // Uma copia do registro de agora com a linha trocada pela opcao, que e como a tela pede.
        private static TypedValue Com(Record r, uint linha, TypedValue opcao)
        {
            var d = new DynamicReference(r.Count + 1);
            foreach (var x in r) d.InsertOrAssign(x.Key, x.Value);
            d.InsertOrAssign(linha, opcao);
            return TypedValue.CreateFromBoxed(d);
        }

        private const string ComOAuxiliar = "este treino está nas mãos da comissão. Assuma em Treino, Responsabilidades, dentro do FM";

        /// Na thread do jogo, com as respostas do mesmo quadro. Null se mandou.
        private static string Mandar(Mudanca m, Dictionary<string, string> resp)
        {
            if (m.T == "semana") return MandarSemana(m);
            string uid;
            if (!resp.TryGetValue("pessoa:" + m.P[1] + "/UniqueId", out uid) || uid != m.P[2]) return "o save mudou desde que a lista foi lida. Atualize os números";
            string pergunta = m.Quem + (m.T == "foco" ? Foco : m.T == "intensidade" ? Intensidade : m.T == "posicao" ? NaPosicao : SemBola);
            Record r = Registro(pergunta);
            if (r == null) return "o jogo não informou o treino dele";
            if (m.T == "intensidade" ? !Sim(r, "CanHumanControlIndividualTraining") : !Sim(r, "HumanControlled")) return ComOAuxiliar;
            if (!Sim(r, "CanEdit") || (m.T == "intensidade" ? !Sim(r, "AvailableForTraining") : m.T != "posicao" && !Sim(r, "Available"))) return "o jogo não deixa mudar o treino dele agora";
            if (Agora(m) != m.Antes) return "o treino dele mudou desde que a tela foi aberta. Atualize e repita";
            TypedValue opcao = Opcao(m.T == "foco" ? Ponte.Valor(m.Quem + Focos) : m.T == "intensidade" ? Ponte.Valor(m.Quem + Intensidades) : m.T == "posicao" ? Ponte.Valor(m.Quem + Posicoes) : Campo(r, "PossibleIndividualOOPTrainingRoles"), m.Depois);
            if (opcao == null) return "o jogo não oferece essa opção para ele";
            Il2CppSystem.Object alvo = Ponte.Objeto(pergunta);
            if (m.T == "foco") Pedir("eventoFoco", alvo, Com(r, LinhaDoFoco, opcao));
            else if (m.T == "intensidade") Pedir("eventoIntensidade", alvo, opcao);
            else if (m.T == "posicao") Pedir("eventoPosicao", alvo, Com(r, LinhaDaPosicao, opcao));
            else Pedir("eventoSemBola", alvo, Com(r, LinhaSemBola, opcao));
            return null;
        }

        private static string Livre(Mudanca m)
        {
            Record quem = Registro(m.DaSemana + QuemManda), semana = Registro(m.DaSemana + Semana);
            if (semana == null) return "o jogo não informou essa semana";
            bool minha = false;
            if (quem != null) foreach (var x in quem) if (Escrito(x.Value) == "True") minha = true;
            if (!minha) return ComOAuxiliar;
            // Na semana que ja comecou o plano nao muda mais, mas as sessoes que faltam sim: cada uma diz se pode.
            return m.T == "sessao" || Sim(semana, "CanEditTrainingSchedule") ? null : "o jogo não deixa mudar essa semana";
        }

        private static string MandarSemana(Mudanca m)
        {
            string e = Livre(m);
            if (e != null) return e;
            TypedValue planos = Ponte.Valor("semana:" + m.Segunda + ":" + m.P[2] + "/" + Planos);
            Lista l = Vazio(planos) ? null : planos.Get().TryCast<Lista>();
            for (int i = 0; l != null && i < l.Count; i++)
            {
                TypedValue dados = Campo(Registro(l[i]), Dados);
                if (Escrito(Campo(Registro(dados), Plano)) != m.Depois) continue;
                var d = new DynamicReference(4);
                d.InsertOrAssign(Dia, TypedValue.CreateFromBoxed(Data(m.Segunda).BoxIl2CppObject()));
                d.InsertOrAssign(Reserva, TypedValue.Null);
                d.InsertOrAssign(Dados, dados);
                d.InsertOrAssign(Controle, Ponte.Valor(m.DaSemana + QuemManda));
                Pedir("eventoSemana", Ponte.Objeto(m.DaSemana + Semana), TypedValue.CreateFromBoxed(d));
                return null;
            }
            return "o jogo não oferece esse plano para essa semana";
        }

        // Como a tela: abre a semana, escolhe cada sessao, troca o tipo e confirma tudo de uma vez.
        private static void MandarSessoes(List<Mudanca> todas)
        {
            var semanas = new List<string>();
            foreach (Mudanca m in todas) if (m.T == "sessao" && !semanas.Contains(m.DaSemana)) semanas.Add(m.DaSemana);
            foreach (string s in semanas)
            {
                bool aberta = false;
                Il2CppSystem.Object alvo = Ponte.Objeto(s + Semana);
                foreach (Mudanca m in todas)
                {
                    if (m.T != "sessao" || m.DaSemana != s) continue;
                    Tentar(m, delegate
                    {
                        string e = Livre(m);
                        if (e != null) return e;
                        Record r = ASessao(m);
                        if (r == null || !Sim(r, "CanEdit")) return "o jogo não deixa mudar essa sessão";
                        if (Agora(m) != m.Antes) return "essa sessão mudou desde que a tela foi aberta. Atualize e repita";
                        if (!Oferece(m, todas)) return "o jogo não oferece essa sessão: a semana já tem o máximo dela";
                        var qual = new DynamicReference(3);
                        qual.InsertOrAssign(Dia, TypedValue.CreateFromBoxed(Data(m.P[1]).BoxIl2CppObject()));
                        qual.InsertOrAssign(Qual, Inteiro(int.Parse(m.P[2], CultureInfo.InvariantCulture)));
                        qual.InsertOrAssign(TipoDaSessao, Inteiro(int.Parse(m.Antes, CultureInfo.InvariantCulture)));
                        TypedValue dado = TypedValue.CreateFromBoxed(qual);
                        if (!aberta) Pedir("eventoAbrirSemana", alvo, dado);
                        aberta = true;
                        Pedir("eventoSessao", alvo, dado);
                        var tipo = new DynamicReference(1);
                        tipo.InsertOrAssign(TipoDaSessao, Inteiro(int.Parse(m.Depois, CultureInfo.InvariantCulture)));
                        Pedir("eventoTipoDaSessao", alvo, TypedValue.CreateFromBoxed(tipo));
                        return null;
                    });
                }
                if (aberta) Pedir("eventoFecharSemana", alvo, TypedValue.Null);
            }
        }
    }
}
