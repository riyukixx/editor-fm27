// O treino para a tela Treino: o de cada jogador, as proximas semanas e a eficacia da tatica. Quem muda e o jogo, a pedido do mod
// (mod\Treino.cs, onde estao tambem as perguntas). Os nomes vem do FM, na lingua em que ele estiver.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Dic = System.Collections.Generic.Dictionary<string, object>;

namespace EditorInGame
{
    internal class Treinos
    {
        private const int Semanas = 6, Categorias = 5;
        private static readonly string[] DoJogador = { "AdditionalFocus", "TrainingIntensityOrRest", "OOPTraining", "TrainingPosition", "IndividualTrainingAdditionalFocusList", "IndividualTrainingIntensityList", "IndividualTrainingPositionList", "Workload", "TrainingRating" };
        private static readonly string[] Dias = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        /// As areas da tatica que tem uma sessao propria. O lugar na lista e o numero da sessao.
        public static readonly string[,] Areas =
        {
            { "PassingStyle", "Estilo de passe" }, { "BuildUpStrategy", "Construção" }, { "ChanceCreation", "Criação de chances" }, { "InPossessionShape", "Formação com a bola" },
            { "LineOfEngagement", "Linha de pressão" }, { "PressingIntensity", "Intensidade da pressão" }, { "PressingTrap", "Armadilha de pressão" }, { "OutOfPossessionShape", "Formação sem a bola" }
        };

        // Cada parte da eficacia e o que pesa nela.
        private static readonly string[][] Partes =
        {
            new[] { "TacticalUnderstanding", "Entendimento da tática", "TacticalComprehension", "Compreensão", "TacticalAbilityKeyFactor", "Capacidade tática dos jogadores" },
            new[] { "PlayerAbility", "Capacidade dos jogadores", "CapabilityScore", "Qualidade para as funções", "RoleSuitabilityScore", "Adequação às funções" },
            new[] { "PlayerBuyIn", "Adesão dos jogadores", "ManagerSupportScore", "Apoio ao treinador", "TeammateAndStaffRelationshipsScore", "Relações no elenco e com a comissão", "ManagerTendencies", "Estilo do treinador" },
            new[] { "NextMatchInformation", "Informação sobre o próximo jogo", "QualityOfReportKeyFactor", "Qualidade do relatório", "OppositionPlayerKnowledgeKeyFactor", "Conhecimento do adversário" }
        };

        private readonly Canal canal;

        public Treinos(Canal canal) { this.canal = canal; }

        // ---------- ler as respostas ----------

        private static object Ler(Dictionary<string, string> r, string pergunta)
        {
            string t;
            return r.TryGetValue(pergunta, out t) ? new JavaScriptSerializer().DeserializeObject(t) : null;
        }

        private static object De(object o, params string[] caminho)
        {
            foreach (string c in caminho)
            {
                var d = o as Dic;
                if (d == null || !d.TryGetValue(c, out o)) return null;
            }
            return o;
        }

        private static object[] Lista(object o) { return o as object[] ?? new object[0]; }

        private static bool Sim(object o, string campo) { return true.Equals(De(o, campo)); }

        private static string Texto(object o) { return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture); }

        // "23" ou, na posicao, "128:32768". O mesmo que Codigo em mod\Treino.cs.
        private static string Codigo(object linha)
        {
            object v = De(linha, "PropertyValue"), p = De(linha, "Position");
            return v is Dic ? Codigo(v) : (p == null ? "" : Texto(p) + ":") + Texto(v);
        }

        // As opcoes de uma lista do jogo, em fila: v, n (nome), g (grupo), d (o que treina), x (nao da para escolher).
        private static void Juntar(object item, string grupo, List<object> onde)
        {
            object linha = De(item, "RowData") ?? item, filhos = De(item, "ChildList");
            if (filhos == null)
            {
                Dic o = Paineis.D("v", Codigo(linha), "n", Texto(De(linha, "DisplayValue")));
                if (grupo != null) o["g"] = grupo;
                if (Texto(De(item, "Hint")).Length > 0) o["d"] = Texto(De(item, "Hint"));
                if (Sim(item, "Disabled")) o["x"] = true;
                onde.Add(o);
                return;
            }
            foreach (object f in Lista(filhos)) Juntar(f, Texto(De(linha, "DisplayValue")), onde);
        }

        private static List<object> Opcoes(object lista)
        {
            var r = new List<object>();
            foreach (object x in Lista(lista)) Juntar(x, null, r);
            return r;
        }

        private static object Meio(object medida)
        {
            object a = De(medida, "MinValue"), b = De(medida, "MaxValue");
            return a == null || b == null ? null : (object)((Convert.ToInt32(a, CultureInfo.InvariantCulture) + Convert.ToInt32(b, CultureInfo.InvariantCulture) + 1) / 2);
        }

        // ---------- um a um ----------

        public object Individual(Retrato r)
        {
            var perguntas = new List<string>();
            foreach (int p in r.Pessoas) foreach (string s in DoJogador) perguntas.Add("treino:" + p.ToString(CultureInfo.InvariantCulture) + "/" + s);
            Dictionary<string, string> resp = canal.Perguntar(perguntas);
            var listas = new List<object>();
            var quais = new Dictionary<string, int>(); // quase todos tem as mesmas opcoes: cada lista vai uma vez so
            Func<object, int> guardar = delegate(object lista)
            {
                List<object> o = Opcoes(lista);
                string chave = new JavaScriptSerializer().Serialize(o);
                int n;
                if (!quais.TryGetValue(chave, out n)) { quais[chave] = n = listas.Count; listas.Add(o); }
                return n;
            };
            var linhas = new List<object>();
            for (int i = 0; i < r.Pessoas.Count; i++)
            {
                string q = "treino:" + r.Pessoas[i].ToString(CultureInfo.InvariantCulture) + "/";
                object foco = Ler(resp, q + "AdditionalFocus"), forca = Ler(resp, q + "TrainingIntensityOrRest"), sem = Ler(resp, q + "OOPTraining"), pos = Ler(resp, q + "TrainingPosition");
                if (foco == null || forca == null) continue; // emprestado, ou fora do time
                string intensidade = Codigo(De(forca, "IndividualTrainingIntensityRow"));
                if (intensidade.Length < 2 && Sim(forca, "IndividualTrainingIntensityAutoSelected")) intensidade = "-1";
                object[] posicoes = Lista(Ler(resp, q + "IndividualTrainingPositionList"));
                // A primeira opcao, "a posicao dele", muda de um para outro: vai fora da lista.
                var propria = new List<object>();
                if (posicoes.Length > 0) Juntar(posicoes[0], null, propria);
                var outras = new object[Math.Max(0, posicoes.Length - 1)];
                Array.Copy(posicoes, Math.Min(1, posicoes.Length), outras, 0, outras.Length);
                bool meu = Sim(foco, "HumanControlled");
                linhas.Add(Paineis.D("pessoa", r.Pessoas[i], "uid", r.Uids[i], "foco", Codigo(De(foco, "IndividualTrainingTypeRow")), "intensidade", intensidade, "semBola", Codigo(De(sem, "IndividualOOPTrainingRoleRow")), "posicao", Codigo(De(pos, "NewPositionAndRole")),
                    "intensidadeNome", Texto(De(forca, "IndividualTrainingIntensityRow", "DisplayValue")), "mudaIntensidade", Sim(forca, "CanEdit"),
                    "meu", meu, "edita", meu && Sim(foco, "CanEdit") && Sim(foco, "Available"), "motivo", Texto(De(foco, "UnavailableReason")), "carga", Texto(Ler(resp, q + "Workload")), "nota", Ler(resp, q + "TrainingRating"),
                    "propria", propria, "focos", guardar(Ler(resp, q + "IndividualTrainingAdditionalFocusList")), "intensidades", guardar(Ler(resp, q + "IndividualTrainingIntensityList")), "posicoes", guardar(outras), "semBolas", guardar(De(sem, "PossibleIndividualOOPTrainingRoles"))));
            }
            return Paineis.D("linhas", linhas, "listas", listas);
        }

        // ---------- as semanas ----------

        private static string Data(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public object DasSemanas()
        {
            string t;
            // O dia de agora, e nao o da ultima leitura: a semana que passou nao interessa mais.
            DateTime? hoje = canal.Perguntar(new[] { "jogo/CurrentGameDate" }).TryGetValue("jogo/CurrentGameDate", out t) ? Conferencia.Dia(t) : null;
            if (!hoje.HasValue) throw new Recusa("o jogo não disse em que dia está");
            DateTime primeira = hoje.Value.AddDays(-(((int)hoje.Value.DayOfWeek + 6) % 7));
            var perguntas = new List<string> { "tatica/TacticalEffectiveness" };
            for (int s = 0; s < Semanas; s++)
            {
                string d = "semana:" + Data(primeira.AddDays(7 * s));
                foreach (string p in new[] { "TrainingScheduleWeek", "GeneralTrainingHumanControlled", "ProjectedTacticalEffectiveness", "TrainingCategoryAndSessionsDropdown", "TrainingScheduleCategoryDropdown" }) perguntas.Add(d + "/" + p);
                for (int c = 0; c < Categorias; c++) perguntas.Add(d + ":" + c + "/TrainingSchedules");
            }
            Dictionary<string, string> resp = canal.Perguntar(perguntas);
            var semanas = new List<object>();
            var times = new List<string>();
            for (int s = 0; s < Semanas; s++)
            {
                string inicio = Data(primeira.AddDays(7 * s)), q = "semana:" + inicio;
                object w = Ler(resp, q + "/TrainingScheduleWeek");
                if (w == null) continue;
                var nomes = new Dictionary<string, string>();
                foreach (object c in Lista(Ler(resp, q + "/TrainingScheduleCategoryDropdown"))) nomes[Codigo(c)] = Texto(De(c, "DisplayValue"));
                var planos = new List<object>();
                for (int c = 0; c < Categorias; c++)
                    foreach (object p in Lista(Ler(resp, q + ":" + c + "/TrainingSchedules")))
                    {
                        string g;
                        planos.Add(Paineis.D("id", Texto(De(p, "EventData", "1953723504")), "categoria", c, "grupo", nomes.TryGetValue(c.ToString(CultureInfo.InvariantCulture), out g) ? g : "", "nome", Texto(De(p, "DescriptionShort")), "bom", Sim(p, "Recommended"), "efeitos", Efeitos(p)));
                    }
                var dias = new List<object>();
                foreach (string d in Dias)
                {
                    object dia = De(w, d);
                    var sessoes = new List<object>();
                    foreach (object e in Lista(De(dia, "Events")))
                    {
                        string rival = Texto(De(e, "TeamOpponent"));
                        if (De(e, "SessionType") != null) sessoes.Add(Paineis.D("i", De(e, "SessionIndex"), "t", Texto(De(e, "SessionType")), "n", Texto(De(e, "SessionName")), "e", Sim(e, "CanEdit")));
                        else sessoes.Add(Paineis.D("jogo", rival, "onde", Texto(De(e, "MatchVenue"))));
                        if (rival.Length > 0 && !times.Contains(rival)) times.Add(rival);
                    }
                    dias.Add(Paineis.D("dia", De(dia, "Date"), "sigla", Texto(De(dia, "DayOfTheWeek")), "passou", Sim(dia, "HasDayPassed"), "hoje", Sim(dia, "IsCurrentDay"), "sessoes", sessoes));
                }
                bool meu = false;
                var quem = Ler(resp, q + "/GeneralTrainingHumanControlled") as Dic;
                if (quem != null) foreach (object v in quem.Values) meu |= true.Equals(v);
                object previsao = Ler(resp, q + "/ProjectedTacticalEffectiveness");
                var mudam = new List<object>();
                for (int a = 0; a < Areas.GetLength(0); a++) mudam.Add(De(previsao, Areas[a, 0], "RecentChange"));
                semanas.Add(Paineis.D("inicio", inicio, "plano", Texto(De(w, "TrainingScheduleID")), "categoria", De(w, "ScheduleCategory", "PropertyValue"), "nome", Texto(De(w, "TrainingScheduleName")), "edita", meu && Sim(w, "CanEditTrainingSchedule"), "meu", meu,
                    "intensidade", De(w, "TrainingIntensitiesAverage"), "efeitos", Efeitos(w), "dias", dias, "planos", planos, "opcoes", Opcoes(De(Ler(resp, q + "/TrainingCategoryAndSessionsDropdown"), "Dropdown")), "previsao", mudam, "geral", De(previsao, "OverallEffectiveness", "RecentChange")));
            }
            if (times.Count > 0)
            {
                Dictionary<string, string> n = canal.Perguntar(times.ConvertAll(delegate(string x) { return x + "/Name"; }));
                foreach (object s in semanas) foreach (object d in (List<object>)((Dic)s)["dias"]) foreach (object e in (List<object>)((Dic)d)["sessoes"])
                {
                    var x = (Dic)e;
                    if (x.ContainsKey("jogo")) x["jogo"] = n.TryGetValue(x["jogo"] + "/Name", out t) ? t : "Jogo";
                }
            }
            return Paineis.D("semanas", semanas, "areas", AsAreas(Ler(resp, "tatica/TacticalEffectiveness")));
        }

        private static List<object> Efeitos(object plano)
        {
            var r = new List<object>();
            foreach (object x in Lista(De(plano, "ScheduleImpactList"))) r.Add(new[] { De(x, "Name"), De(x, "PropertyValue") });
            return r;
        }

        // ---------- a eficacia da tatica ----------

        public object DaTatica()
        {
            Dictionary<string, string> r = canal.Perguntar(new[] { "tatica/TacticalEffectiveness", "tatica/Name" });
            object t = Ler(r, "tatica/TacticalEffectiveness");
            if (t == null) throw new Recusa("o jogo não informou a eficácia da tática");
            var partes = new List<object>();
            foreach (string[] p in Partes)
            {
                object parte = De(t, p[0]);
                var fatores = new List<object>();
                for (int i = 2; i < p.Length; i += 2) { object f = De(parte, p[i]); fatores.Add(new[] { p[i + 1], Meio(De(f, "OverallEffectiveness") ?? f) }); }
                partes.Add(Paineis.D("nome", p[1], "valor", Meio(De(parte, "OverallEffectiveness")), "mudou", De(parte, "OverallEffectiveness", "RecentChange"), "conselho", Conselho(De(parte, "AdviceForComponent") ?? De(parte, "AdviceForTacticalComprehension")), "fatores", fatores));
            }
            return Paineis.D("tatica", Texto(Ler(r, "tatica/Name")), "geral", Meio(De(t, "OverallEffectiveness")), "partes", partes, "areas", AsAreas(t), "conselho", Conselho(De(t, "TacticalUnderstanding", "AdviceForTacticalAreas")));
        }

        // Tipo 0 e "nada a dizer".
        private static string Conselho(object c) { return c == null || Texto(De(c, "Type")) == "0" ? "" : Texto(De(c, "Text")); }

        private static List<object> AsAreas(object t)
        {
            var r = new List<object>();
            for (int a = 0; a < Areas.GetLength(0); a++)
            {
                object x = De(t, "TacticalUnderstanding", Areas[a, 0]);
                r.Add(Paineis.D("nome", Areas[a, 1], "valor", Meio(De(x, "OverallEffectiveness") ?? x), "treino", Meio(De(x, "TrainingContribution")), "jogos", Meio(De(x, "MatchExposure"))));
            }
            return r;
        }

        // ---------- mudar ----------

        private static readonly Regex Numero = new Regex("^-?\\d{1,20}(:\\d{1,20})?$"), Dia = new Regex("^\\d{4}-\\d\\d-\\d\\d$");

        private static string Um(Dic m, string campo, Regex forma)
        {
            object o;
            string t = m.TryGetValue(campo, out o) ? Texto(o) : "";
            if (!forma.IsMatch(t)) throw new Recusa("pedido de treino que não entendi");
            return t;
        }

        /// Uma resposta por mudanca, na ordem: "" se o jogo mudou, ou por que nao.
        public object Mudar(Dic q)
        {
            var linhas = new List<string> { "treinar" };
            foreach (object o in (q["linhas"] as ArrayList) ?? new ArrayList())
            {
                var m = (Dic)o;
                string tipo = Texto(De(m, "tipo"));
                if (tipo == "semana") linhas.Add(string.Join("\t", new[] { tipo, Um(m, "dia", Dia), Um(m, "categoria", Numero), Um(m, "plano", Numero) }));
                else if (tipo == "sessao") linhas.Add(string.Join("\t", new[] { tipo, Um(m, "dia", Dia), Um(m, "qual", Numero), Um(m, "antes", Numero), Um(m, "depois", Numero) }));
                else if (tipo == "foco" || tipo == "intensidade" || tipo == "posicao" || tipo == "semBola")
                    linhas.Add(string.Join("\t", new[] { tipo, Um(m, "pessoa", Numero), unchecked((int)Convert.ToUInt32(De(m, "uid"), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture), Um(m, "antes", Numero), Um(m, "depois", Numero) }));
                else throw new Recusa("pedido de treino que não entendi");
            }
            Dictionary<string, string> r = canal.Mandar(linhas);
            var respostas = new List<object>();
            for (int i = 0; i < linhas.Count - 1; i++)
            {
                string t;
                respostas.Add(!r.TryGetValue("treino:" + i.ToString(CultureInfo.InvariantCulture), out t) ? "o mod não respondeu" : t == "ok" ? "" : t);
            }
            return Paineis.D("respostas", respostas);
        }
    }
}