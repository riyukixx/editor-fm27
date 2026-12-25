// As travas da edicao pelo app: o que perguntar ao jogo, se a memoria bate com a resposta, e o que nao pode ser gravado.
// Sao as mesmas travas das telas do F9. Nao usa nada do jogo nem do Unity: _tools\TesteConferencia.cs testa.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    /// O que ja foi editado desde que o jogo abriu, pelo F9 ou pelo app. Serve para desfazer, e para aceitar que o jogo ainda
    /// mostre o valor de antes ate o dia passar.
    internal static class Guardado
    {
        /// Por pessoa, clube ou estadio, e por campo: o original (Antes) e o ultimo gravado (Depois).
        public static readonly Dictionary<uint, Dictionary<string, Mudanca>> Jogador = Novo(), Contrato = Novo(), Lesoes = Novo(), Dinheiro = Novo(), Instalacoes = Novo(), Estadio = Novo(), Comissao = Novo();
        /// O desvio da conta de CA de cada jogador antes da primeira edicao. A chave leva o save.
        public static readonly Dictionary<string, double> Desvios = new Dictionary<string, double>();
        /// Quantas caracteristicas ele tinha antes de cada gravacao.
        public static readonly Dictionary<string, HashSet<int>> Quantidades = new Dictionary<string, HashSet<int>>();
        /// O que ja foi trocado em cada atributo da comissao.
        public static readonly Dictionary<string, HashSet<int>> VelhosDaComissao = new Dictionary<string, HashSet<int>>();
        /// O numero que cada tipo de bonus ou clausula mostrava antes de uma edicao. Zero: ele nao tinha.
        public static readonly Dictionary<string, HashSet<int>> VelhosDoContrato = new Dictionary<string, HashSet<int>>();
        /// O clube de antes de cada jogador transferido.
        public static readonly Dictionary<uint, uint> ClubeDeAntes = new Dictionary<uint, uint>();

        private static Dictionary<uint, Dictionary<string, Mudanca>> Novo() { return new Dictionary<uint, Dictionary<string, Mudanca>>(); }

        public static void Registrar(Dictionary<uint, Dictionary<string, Mudanca>> onde, uint uid, List<Mudanca> mudancas)
        {
            Dictionary<string, Mudanca> antigos;
            if (!onde.TryGetValue(uid, out antigos)) onde[uid] = antigos = new Dictionary<string, Mudanca>();
            foreach (Mudanca m in mudancas)
            {
                Mudanca velho;
                if (antigos.TryGetValue(m.Atributo, out velho) && velho.Depois == m.Antes) velho.Depois = m.Depois;
                else antigos[m.Atributo] = velho = new Mudanca { Atributo = m.Atributo, Antes = m.Antes, Depois = m.Depois, Velhos = new HashSet<int>() };
                velho.Velhos.Add(m.Antes);
            }
        }

        /// So desfaz o que ainda esta como o editor deixou: em outro save, ou depois de o jogo mexer, o original nao vale mais.
        public static Dictionary<string, int> Originais(Dictionary<uint, Dictionary<string, Mudanca>> onde, uint uid, Dictionary<string, int> naMemoria)
        {
            var volta = new Dictionary<string, int>();
            Dictionary<string, Mudanca> antigos;
            if (naMemoria != null && onde.TryGetValue(uid, out antigos))
                foreach (KeyValuePair<string, Mudanca> v in antigos)
                {
                    int agora;
                    if (v.Value.Antes != v.Value.Depois && naMemoria.TryGetValue(v.Key, out agora) && agora == v.Value.Depois) volta[v.Key] = v.Value.Antes;
                }
            return volta;
        }

        /// O que o jogo pode estar mostrando: o que esta na memoria ou, se fomos nos que o pusemos la, algum dos valores que
        /// trocamos. Sao todos, e nao so o original, porque o dia pode ter passado entre uma edicao e outra.
        public static List<int> Possiveis(Dictionary<uint, Dictionary<string, Mudanca>> onde, uint uid, string campo, int agora)
        {
            var r = new List<int> { agora };
            Dictionary<string, Mudanca> antigos;
            Mudanca m;
            if (onde.TryGetValue(uid, out antigos) && antigos.TryGetValue(campo, out m) && m.Depois == agora) r.AddRange(m.Velhos);
            return r;
        }

        public static void Somar(Dictionary<string, HashSet<int>> onde, string chave, int valor)
        {
            if (!onde.ContainsKey(chave)) onde[chave] = new HashSet<int>();
            onde[chave].Add(valor);
        }

        public static bool Tem(Dictionary<string, HashSet<int>> onde, string chave, int valor)
        {
            HashSet<int> v;
            return onde.TryGetValue(chave, out v) && v.Contains(valor);
        }
    }

    /// Compara a memoria com o que o jogo respondeu. "jogo" devolve o texto de uma propriedade, ou null se ele nao respondeu.
    /// Todo motivo de bloqueio sai pronto para a tela; null quer dizer que bate.
    internal static class Conferencia
    {
        public const int MinConferidos = 20, MinConferidosNaComissao = 15, PeDesconhecido = 5;
        public const string Pe = "Footedness/PreferredFoot", Nascimento = "DateOfBirth", Salario = "ContextContractWeeklyWage/PropertyValue", Fim = "FullContract/EndDate",
            Lesionado = "IsInjured", Lesao = "InjuryPreventingTraining", ClubeDoContrato = "ContractClub/UniqueId",
            Lealdade = "FullContract/LoyaltyBonus/SortValue", Tempo = "FullContract/AgreedPlayingTime/SortValue", Camisa = "SquadNumber", Felicidade = "HierarchyOverallHappinessLevel",
            Venda = "TransferStatusDetails/TransferStatusCategory", Emprestimo = "LoanStatusDetails/TransferStatusCategory", Preco = "TransferValueRange/AskingPrice", FaixaDeValor = "TransferValueRange/TransferValueRangeString",
            Comeco = "FullContract/StartDate", Premios = "FullContract/ContractBonuses/List";
        private static readonly string[] Mascaras = { "Position", "NaturalPositionMask" }, DasCaracteristicas = { "PlayerTraitsVisible", "PlayerTraitsCount" };
        private const string Treino = "TrainingFacilityRating", Base = "YouthFacilityRating";
        public static readonly string[] DoEstadio = { "Name", "TotalCapacity", "PitchLength", "PitchWidth", "PitchCondition" };

        // ---------- perguntas ----------

        public static IEnumerable<string> PerguntasDoJogador()
        {
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) foreach (string s in Formas(Rotulos.Campos[i, 0])) yield return s;
            for (int i = 0; i < Rotulos.DoGoleiro.GetLength(0); i++) foreach (string s in Formas(Rotulos.DoGoleiro[i, 0])) yield return s;
            foreach (string s in Mascaras) yield return s;
            foreach (string s in DasCaracteristicas) yield return s;
            for (int i = 0; i < Rotulos.Fisico.GetLength(0); i++) yield return Rotulos.Fisico[i, 2];
            foreach (string s in new[] { Pe, Nascimento, Salario, Fim, Lesionado, Lesao, ClubeDoContrato }) yield return s;
        }

        public static IEnumerable<string> PerguntasDaComissao()
        {
            foreach (string[,] g in Rotulos.DaComissao)
                for (int i = 0; i < g.GetLength(0); i++) yield return NaComissao(g[i, 0]);
        }

        public static IEnumerable<string> PerguntasDoClube()
        {
            for (int i = 0; i < Rotulos.Dinheiro.GetLength(0); i++) yield return Rotulos.Dinheiro[i, 2];
            foreach (string s in new[] { "Reputation", "PotentialReputation", Treino + "/Rating", Base + "/Rating", "YouthCoachingLevel" }) yield return s;
        }

        // O atributo pode vir como numero ou dentro de um objeto.
        private static string[] Formas(string campo) { return new[] { "Attribute" + campo, "Attribute" + campo + "/PropertyValue" }; }

        private static string NaComissao(string campo) { return campo + "Attribute/PropertyValue"; }

        public static bool Numero(string t, out long n)
        {
            n = 0;
            return t != null && long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
        }

        /// O jogo responde a data num numero so: ano a partir do bit 17, dia do ano a partir do bit 8.
        public static bool Data(string texto, out int ano, out int dia)
        {
            ano = dia = 0;
            uint n;
            Match m = Regex.Match(texto ?? "", "Data1 = (\\d+)");
            if (!m.Success || !uint.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
            ano = (int)(n >> 17);
            dia = (int)(n >> 8 & 0x1FF);
            return ano > 1900 && ano < 3000 && dia >= 1 && dia <= 366;
        }

        public static DateTime? Dia(string texto)
        {
            int ano, dia;
            return Data(texto, out ano, out dia) ? new DateTime(ano, 1, 1).AddDays(dia - 1) : (DateTime?)null;
        }

        /// Por que o jogo nao esta parado, ou null se esta.
        public static string Ocupado(Func<string, string> jogo)
        {
            for (int i = 0; i < Rotulos.Ocupado.Length; i++)
            {
                string v = (jogo(Rotulos.Ocupado[i]) ?? "").ToLowerInvariant();
                if (v == "false" || v == "0") continue;
                return v == "true" || v == "1" ? Rotulos.Motivos[i] : "não consegui confirmar que o jogo está parado";
            }
            return null;
        }

        // ---------- jogador ----------

        /// Os bloqueios de cada parte da ficha: geral, posicoes, pes, goleiro, fisico e caracteristicas. So entram as bloqueadas.
        /// podem: os valores que o jogo pode estar mostrando num campo, dado o que esta na memoria (Guardado.Possiveis). quantas: se ele ja teve esta quantidade de caracteristicas antes de uma edicao.
        public static Dictionary<string, string> Jogador(Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, Func<string, int, List<int>> podem, ICollection<int> caracteristicas, Func<int, bool> quantas, out bool semCondicao)
        {
            var r = new Dictionary<string, string>();
            string posicoes = Posicoes(v, jogo, podem), fisico = Fisico(v, doElenco, jogo, podem, out semCondicao), geral = Geral(v, doElenco, jogo, podem, posicoes, fisico);
            Por(r, "geral", geral);
            Por(r, "posicoes", posicoes);
            Por(r, "fisico", fisico);
            Por(r, "pes", Pes(v, jogo, podem));
            Por(r, "goleiro", Goleiro(v, doElenco, jogo, podem, geral));
            Por(r, "caracteristicas", Caracteristicas(v, doElenco, jogo, caracteristicas, quantas, geral));
            return r;
        }

        private static void Por(Dictionary<string, string> r, string grupo, string motivo) { if (motivo != null) r[grupo] = motivo; }

        // O valor da memoria esta no que o jogo mostra, exato ou em faixa. False se ele nao mostrou.
        private static bool Mostrou(Dictionary<string, int> v, string campo, Func<string, string> jogo, Func<string, int, List<int>> podem, out bool bate)
        {
            int menor, maior;
            bate = false;
            foreach (string s in Formas(campo))
            {
                if (!Busca.Faixa(jogo(s), out menor, out maior)) continue;
                bate = podem(campo, v[campo]).Exists(delegate(int x) { return Memoria.Exibido(x) >= menor && Memoria.Exibido(x) <= maior; });
                return true;
            }
            return false;
        }

        private static string Geral(Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, Func<string, int, List<int>> podem, string posicoes, string fisico)
        {
            int vistos = 0, diferentes = 0;
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++)
            {
                bool bate;
                if (!Mostrou(v, Rotulos.Campos[i, 0], jogo, podem, out bate)) continue;
                vistos++;
                if (!bate) diferentes++;
            }
            if (diferentes > 0) return diferentes + (diferentes == 1 ? " atributo não bate" : " atributos não batem") + " com o jogo. Edição bloqueada.";
            // De quem nao foi bem observado o jogo mostra faixas, ou nada. Alem do UID, a altura e as posicoes ele diz de todos.
            if (!doElenco) return !v.ContainsKey("Altura") || !v.ContainsKey("PosST") ? "Sem o mapa extra, só edito jogadores do seu elenco." : fisico ?? posicoes;
            return vistos < MinConferidos ? "O jogo só mostra " + vistos + " atributos deste jogador. Sem conferência, não edito." : null;
        }

        // Cada posicao tem de estar na memoria como o jogo a mostra, ou como estava antes da nossa edicao.
        private static string Posicoes(Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            if (!v.ContainsKey("PosST")) return "Falta o mapa das posições para esta versão do FM.";
            long lista, natural;
            if (!Numero(jogo(Mascaras[0]), out lista) || !Numero(jogo(Mascaras[1]), out natural)) return "O jogo não respondeu as posições deste jogador. Sem conferência, não edito.";
            int diferentes = 0;
            for (int i = 0; i < Rotulos.Posicoes.GetLength(0); i++)
            {
                string c = (string)Rotulos.Posicoes[i, 0];
                int bit = (int)Rotulos.Posicoes[i, 2];
                bool naLista = (lista >> bit & 1) == 1, ehNatural = (natural >> bit & 1) == 1;
                if (!podem(c, v[c]).Exists(delegate(int x) { return x >= Memoria.PosicaoBoa == naLista && x >= Memoria.PosicaoNatural == ehNatural; })) diferentes++;
            }
            return diferentes == 0 ? null : diferentes + " posições não batem com o jogo. Edição bloqueada.";
        }

        // O jogo so diz o pe preferido de quem foi observado; sem resposta, vale a conferencia dos atributos.
        private static string Pes(Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            if (!v.ContainsKey("PeEsquerdo")) return "Falta o mapa dos pés para esta versão do FM.";
            long pe;
            bool sabe = Numero(jogo(Pe), out pe) && pe != PeDesconhecido;
            List<int> direitos = podem("PeDireito", v["PeDireito"]);
            return !sabe || podem("PeEsquerdo", v["PeEsquerdo"]).Exists(delegate(int e) { return direitos.Exists(delegate(int d) { return pe == Memoria.PePreferido(e, d); }); }) ? null : "Os pés não batem com o jogo. Edição bloqueada.";
        }

        // So libera se os 11 numeros forem os que o jogo mostra. De quem nao foi observado ele mostra menos; ai vale a conferencia do jogador.
        private static string Goleiro(Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, Func<string, int, List<int>> podem, string geral)
        {
            if (!v.ContainsKey("Reflexes")) return "Falta o mapa dos atributos de goleiro para esta versão do FM.";
            int vistos = 0, diferentes = 0, total = Rotulos.DoGoleiro.GetLength(0);
            for (int i = 0; i < total; i++)
            {
                bool bate;
                if (!Mostrou(v, Rotulos.DoGoleiro[i, 0], jogo, podem, out bate)) continue;
                vistos++;
                if (!bate) diferentes++;
            }
            if (diferentes > 0) return diferentes + " atributos de goleiro não batem com o jogo. Edição bloqueada.";
            if (vistos == total) return null;
            return doElenco ? "O jogo só mostrou " + vistos + " dos 11 atributos de goleiro deste jogador. Sem conferência, não edito." : geral;
        }

        /// O numero que o jogo mostra para uma medida: condicao e ritmo em %, altura em cm e cansaco sem mudanca.
        public static int MedidaExibida(string campo, int bruto) { return campo == "Condicao" || campo == "Ritmo" ? (bruto + 50) / 100 : bruto; }

        // A altura e o nascimento o jogo diz de todos. O resto, so dos jogadores do usuario.
        private static string Fisico(Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, Func<string, int, List<int>> podem, out bool semCondicao)
        {
            semCondicao = false;
            if (!v.ContainsKey("Altura")) return "Falta o mapa dos dados físicos para esta versão do FM.";
            int iguais = 0, precisa = doElenco ? Rotulos.Fisico.GetLength(0) : 1;
            string errado = null;
            for (int i = 0; i < precisa; i++)
            {
                long n;
                string c = Rotulos.Fisico[i, 0];
                if (!Numero(jogo(Rotulos.Fisico[i, 2]), out n)) continue;
                // De quem esta lesionado o jogo responde -1 no lugar da condicao: ela fica sem conferencia, e por isso sem edicao.
                if (c == "Condicao" && n == -1) { semCondicao = true; iguais++; continue; }
                if (podem(c, v[c]).Exists(delegate(int x) { return n == MedidaExibida(c, x); })) iguais++;
                else errado = Rotulos.Fisico[i, 1];
            }
            if (errado == null && v.ContainsKey("NascAno"))
            {
                int ano, dia;
                precisa++;
                if (Data(jogo(Nascimento), out ano, out dia))
                {
                    if (podem("NascAno", v["NascAno"]).Contains(ano) && podem("NascDia", v["NascDia"]).Contains(dia)) iguais++;
                    else errado = "Data de nascimento";
                }
            }
            if (errado != null) return errado + ": o valor na memória não bate com o jogo. Edição bloqueada.";
            return iguais == precisa ? null : "O jogo não respondeu os dados físicos deste jogador. Sem conferência, não edito.";
        }

        // O jogo diz quantas ele tem se o jogador foi observado. Dos outros, vale a conferencia do jogador.
        private static string Caracteristicas(Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, ICollection<int> bits, Func<int, bool> quantas, string geral)
        {
            if (!v.ContainsKey(Mapa.CampoDoBit(0))) return "Falta o mapa das características para esta versão do FM.";
            string visivel = (jogo(DasCaracteristicas[0]) ?? "").ToLowerInvariant();
            long n;
            if (visivel != "true" && visivel != "1") return doElenco ? "O jogo não mostrou as características deste jogador. Sem conferência, não edito." : geral;
            if (!Numero(jogo(DasCaracteristicas[1]), out n)) return "O jogo não disse quantas características ele tem. Sem conferência, não edito.";
            return n == Quantas(v, bits) || quantas((int)n) ? null : "O jogo mostra " + n + " características, e a memória não bate. Edição bloqueada.";
        }

        public static int Quantas(Dictionary<string, int> v, ICollection<int> bits)
        {
            int n = 0;
            foreach (int bit in bits) if (Mapa.Ligada(delegate(string c) { return v[c]; }, bit)) n++;
            return n;
        }

        // De quem voce nao observou o jogo so responde uma estimativa do salario.
        public static string Contrato(Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            long salario;
            int ano, dia;
            if (!Numero(jogo(Salario), out salario) || !Data(jogo(Fim), out ano, out dia)) return "O jogo não informou o contrato deste jogador. Sem conferência, não edito.";
            if (v == null) return "Contrato não encontrado na memória.";
            bool bate = podem("Salario", v["Salario"]).Exists(delegate(int x) { return x == salario; });
            bool fim = podem("FimAno", v["FimAno"]).Contains(ano) && podem("FimDia", v["FimDia"]).Contains(dia);
            return bate && fim ? null : fim ? "O jogo só sabe o salário dele por alto, porque você não o observou. Sem conferir, não edito." : "O contrato na memória não bate com o jogo. Edição bloqueada.";
        }

        /// O jogo responde o tempo de jogo por um numero de ordem. Estes dois nao dizem o que esta no contrato.
        private const int NaoObservado = 1, Emprestado = 2;

        /// O que perguntar para conferir os detalhes. As respostas dos bonus e das clausulas sao exatas ate de quem nao foi observado.
        public static IEnumerable<string> PerguntasDosDetalhes(MapaContrato mapa)
        {
            foreach (string s in new[] { Lealdade, Tempo, Camisa, Felicidade }) yield return s;
            foreach (TipoDeItem t in mapa.Itens.Values) if (t.Propriedade != "") yield return NoContrato(t.Propriedade);
        }

        private static string NoContrato(string propriedade) { return "FullContract/" + propriedade + "/SortValue"; }

        /// Os bloqueios dos detalhes do contrato: acordo (premio de lealdade, bonus e clausulas), tempo, camisa e felicidade.
        /// velho: se este numero ja foi trocado por nos neste tipo de item.
        public static Dictionary<string, string> Detalhes(MapaContrato mapa, Dictionary<string, int> v, bool doElenco, Func<string, string> jogo, Func<string, int, List<int>> podem, Func<int, int, bool> velho)
        {
            var r = new Dictionary<string, string>();
            long tempo, n;
            bool sabe = Numero(jogo(Tempo), out tempo);
            string emprestado = sabe && tempo == Emprestado ? "Ele está emprestado, e o jogo mostra o combinado com o outro clube. Não edito." : null;
            Por(r, "acordo", Acordo(mapa, v, jogo, podem, velho));
            Por(r, "tempo", emprestado ?? (!sabe || tempo == NaoObservado ? "O jogo não mostra o tempo de jogo dele, porque você não o observou. Sem conferir, não edito." :
                podem("Tempo", v["Tempo"]).Exists(delegate(int x) { int o; return mapa.Ordem.TryGetValue(x, out o) && o == tempo; }) ? null : "O tempo de jogo na memória não bate com o jogo. Edição bloqueada."));
            Por(r, "camisa", !doElenco ? "Só dá para mudar a camisa dos seus jogadores." : emprestado ?? (!Numero(jogo(Camisa), out n) ? "O jogo não informou a camisa dele. Sem conferência, não edito." :
                podem("Camisa", v["Camisa"]).Exists(delegate(int x) { return x == MapaContrato.SemCamisa ? n < 1 : x == n; }) ? null : "A camisa na memória não bate com o jogo. Edição bloqueada."));
            Por(r, "felicidade", !doElenco ? "O jogo só mostra a felicidade dos seus jogadores. Sem conferir, não edito." : emprestado ?? (!Numero(jogo(Felicidade), out n) ? "O jogo não informou a felicidade dele. Sem conferência, não edito." :
                podem("Felicidade", v["Felicidade"]).Contains((int)n) ? null : "A felicidade na memória não bate com o jogo. Edição bloqueada."));
            return r;
        }

        private static string Acordo(MapaContrato mapa, Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem, Func<int, int, bool> velho)
        {
            long n;
            // O jogo mostra o premio de lealdade somado ate o fim do contrato: tem de ser o valor semanal vezes um numero inteiro de semanas.
            if (!Numero(jogo(Lealdade), out n)) return "O jogo não informou os bônus do contrato. Sem conferência, não edito.";
            if (!podem("Lealdade", v["Lealdade"]).Exists(delegate(int x) { return x == 0 ? n == 0 : n > 0 && n % x == 0; })) return "O prêmio de lealdade na memória não bate com o jogo. Edição bloqueada.";
            int vistos = 0;
            foreach (TipoDeItem t in mapa.Itens.Values)
            {
                if (t.Propriedade == "" || !Numero(jogo(NoContrato(t.Propriedade)), out n)) continue;
                vistos++;
                bool tem = false, bate = false;
                for (int i = 0; i < v["Itens"]; i++)
                {
                    if (v["Item" + i + "Tipo"] != t.Tipo) continue;
                    tem = true;
                    bate |= t.Principal(v["Item" + i + "Valor"], v["Item" + i + "Extra"]) == n;
                }
                // Esta o jogo responde tambem de quem nao tem a clausula.
                if (!tem && (n == 0 || t.Propriedade.StartsWith("MajorContinental", StringComparison.Ordinal))) continue;
                if (!bate && !velho(t.Tipo, (int)n)) return "\"" + t.Nome + "\" na memória não bate com o jogo. Edição bloqueada.";
            }
            return vistos == 0 ? "O jogo não informou as cláusulas do contrato. Sem conferência, não edito." : null;
        }

        public static IEnumerable<string> PerguntasDoMercado()
        {
            foreach (string s in new[] { Venda, Emprestimo, Preco, FaixaDeValor, Comeco }) yield return s;
            yield return Premios + "|AddOnNameString,AddOnValueString";
        }

        /// Quantos itens vem antes dos premios na lista de bonus do jogo: a lealdade e os bonus que ja estao em Detalhes.
        public static int BonusFixos(MapaContrato mapa, Dictionary<string, int> detalhes)
        {
            int n = detalhes["Lealdade"] > 0 ? 1 : 0;
            for (int i = 0; i < detalhes["Itens"]; i++)
            {
                TipoDeItem t;
                if (mapa.Itens.TryGetValue(detalhes["Item" + i + "Tipo"], out t) && t.EhBonus && !t.ComDois) n++; // os de meta na temporada o jogo lista com as clausulas
            }
            return n;
        }

        public static int QuantosPremios(Dictionary<string, int> v)
        {
            int n = 0;
            while (v.ContainsKey("Premio" + n)) n++;
            return n;
        }

        /// Os bloqueios da situacao, do preco pedido, do comeco do contrato e dos premios. daqui: o contrato dele e com o clube do usuario.
        /// valor: o de mercado, ou null. fixos: BonusFixos, ou -1 se nao se sabe. dinheiro: como o jogo escreve um valor em libras.
        public static Dictionary<string, string> Mercado(Dictionary<string, int> v, int? valor, bool daqui, int fixos, Func<string, string> jogo, Func<string, int, List<int>> podem, Func<double, string> dinheiro)
        {
            var r = new Dictionary<string, string>();
            long venda, emprestimo, n;
            Por(r, "situacao", !Numero(jogo(Venda), out venda) || !Numero(jogo(Emprestimo), out emprestimo) ? "O jogo não informou a situação de transferência dele. Sem conferência, não edito." :
                podem("Situacao", v["Situacao"]).Exists(delegate(int x) { return venda == ((x & MapaMercado.NaVenda) != 0 ? 0 : 2) && emprestimo == ((x & MapaMercado.Emprestimo) != 0 ? 0 : (x & MapaMercado.SemEmprestimo) != 0 ? 1 : 2); }) ? null :
                "A situação de transferência na memória não bate com o jogo. Edição bloqueada.");
            // Sem preco pedido, o jogo responde -1 ou o valor de mercado.
            Por(r, "preco", !daqui ? "Só dá para mudar o preço dos seus jogadores: nos outros clubes, o jogo faz a conta na hora da proposta." : !Numero(jogo(Preco), out n) ? "O jogo não informou o preço pedido por ele. Sem conferência, não edito." :
                podem("Preco", v["Preco"]).Exists(delegate(int x) { return x == n || (x == MapaMercado.SemPreco && valor.HasValue && valor.Value == n); }) ? null : "O preço na memória não bate com o jogo. Edição bloqueada.");
            int ano, dia;
            Por(r, "inicio", !Data(jogo(Comeco), out ano, out dia) ? "O jogo não informou quando o contrato começou. Sem conferência, não edito." :
                podem("DataInicio", v["DataInicio"]).Exists(delegate(int x) { return x >> 16 == ano && (x & 0x1FF) == dia; }) ? null : "O começo do contrato na memória não bate com o jogo. Edição bloqueada.");
            int quantos = QuantosPremios(v);
            if (quantos > 0) Por(r, "premios", DosPremios(v, quantos, fixos, jogo, podem, dinheiro));
            return r;
        }

        private static string DosPremios(Dictionary<string, int> v, int quantos, int fixos, Func<string, string> jogo, Func<string, int, List<int>> podem, Func<double, string> dinheiro)
        {
            long n;
            if (!Numero(jogo(Premios), out n) || n == 0) return "O jogo não mostra os prêmios dele, porque você não o observou. Sem conferir, não edito.";
            if (fixos < 0 || n != fixos + quantos) return "A lista de prêmios na memória não bate com a do jogo. Se você mexeu nos bônus agora, passe o dia e abra de novo.";
            for (int i = 0; i < quantos; i++)
            {
                string texto = jogo(Premios + "#" + (fixos + i) + "/AddOnValueString");
                if (!podem("Premio" + i, v["Premio" + i]).Exists(delegate(int x) { return MesmoDinheiro(texto, x, dinheiro); })) return "Um prêmio na memória não bate com o jogo. Edição bloqueada.";
            }
            return null;
        }

        // "825m €" vira 825 e "m €".
        private static bool Quantia(string t, out double n, out string resto)
        {
            Match m = Regex.Match(t ?? "", "(\\d[\\d.,]*)(.*)$");
            n = 0;
            resto = m.Groups[2].Value.Trim();
            return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n);
        }

        /// Na lista dos premios o jogo arredonda (814 mil vira 825 mil): vale com 6% de folga, ou 1 nos valores pequenos.
        public static bool MesmoDinheiro(string texto, int libras, Func<double, string> dinheiro)
        {
            double n, m;
            string a, b;
            if (!Quantia(texto, out n, out a)) return false;
            // O arredondado pode ter passado de "mil" para "milhao": ai se compara com o valor um pouco maior.
            foreach (double f in new[] { 1, 1.06 })
                if (Quantia(dinheiro(libras * f), out m, out b) && a == b) return Math.Abs(n - m) <= Math.Max(Regex.IsMatch(a, "^[kKmMbB]") ? 0 : 1, 0.06 * m);
            return false;
        }

        // So libera se a memoria e o jogo concordam que ele esta, ou nao esta, lesionado.
        public static string DaLesao(Dictionary<string, int> v, Func<string, string> jogo)
        {
            string t = (jogo(Lesionado) ?? "").ToLowerInvariant();
            if (t != "true" && t != "false") return "O jogo não informou se ele está lesionado.";
            return v == null ? "Lesão não encontrada na memória." : v.Count > 0 == (t == "true") ? null : "A lesão na memória não bate com o jogo.";
        }

        /// O clube na memoria tem de ser o que o jogo diz; ou, se nos o transferimos e o dia nao passou, o de antes.
        public static string Clube(uint naMemoria, Func<string, string> jogo, uint? antes)
        {
            long n;
            if (!Numero(jogo(ClubeDoContrato), out n)) return "o jogo não informou o clube dele";
            uint u = unchecked((uint)n);
            return u == naMemoria || (antes.HasValue && u == antes.Value) ? null : "o clube na memória não é o que o jogo mostra";
        }

        // ---------- clube, estadio e comissao ----------

        public static string Dinheiro(Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            if (v == null) return "Clube não encontrado na memória.";
            int iguais = 0;
            for (int i = 0; i < Rotulos.Dinheiro.GetLength(0); i++)
            {
                long n;
                string c = Rotulos.Dinheiro[i, 0];
                if (!Numero(jogo(Rotulos.Dinheiro[i, 2]), out n)) continue;
                if (!podem(c, v[c]).Exists(delegate(int x) { return x == n; })) return "O dinheiro na memória não bate com o jogo. Edição bloqueada.";
                iguais++;
            }
            return iguais == Rotulos.Dinheiro.GetLength(0) ? null : "O jogo não respondeu o dinheiro do clube. Sem conferência, não edito.";
        }

        public static string Instalacoes(Dictionary<string, int> v, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            if (v == null) return "Instalações não encontradas na memória.";
            long reputacao, alvo, treino, daBase, jovens;
            if (!Numero(jogo("Reputation"), out reputacao) || !Numero(jogo("PotentialReputation"), out alvo) || !Numero(jogo(Treino + "/Rating"), out treino) ||
                !Numero(jogo(Base + "/Rating"), out daBase) || !Numero(jogo("YouthCoachingLevel"), out jovens))
                return "O jogo não respondeu a reputação e as instalações. Sem conferência, não edito.";
            Func<string, Predicate<int>, bool> bate = delegate(string c, Predicate<int> serve) { return podem(c, v[c]).Exists(serve); };
            // A reputacao que o jogo mostra demora a mudar; o alvo muda antes. Basta um dos dois.
            string errado = !bate("Reputacao", delegate(int x) { return x == reputacao || alvo == Math.Max(x, v["Alvo"]); }) ? "A reputação" :
                !bate("Treino", delegate(int x) { return treino == MapaInstalacoes.Palavra(x); }) ? "O centro de treinamento" :
                !bate("Base", delegate(int x) { return daBase == MapaInstalacoes.Palavra(x); }) ? "As instalações da base" :
                !bate("Jovens", delegate(int x) { return x == jovens; }) ? "O nível dos treinadores da base" : null;
            return errado == null ? null : errado + " na memória não bate com o jogo. Edição bloqueada.";
        }

        public static string Estadio(Dictionary<string, int> v, string nomeNaMemoria, Func<string, string> jogo, Func<string, int, List<int>> podem)
        {
            foreach (string s in DoEstadio) if (string.IsNullOrEmpty(jogo(s))) return "O jogo não informou o estádio deste clube.";
            if (v == null) return "Estádio não encontrado na memória.";
            string errado = jogo("Name") != nomeNaMemoria.Trim() ? "O nome" :
                !NoEstadio(jogo("TotalCapacity"), v, podem, "Limite") && !NoEstadio(jogo("TotalCapacity"), v, podem, "Capacidade") ? "A capacidade" :
                !NoEstadio(jogo("PitchLength"), v, podem, "Comprimento") || !NoEstadio(jogo("PitchWidth"), v, podem, "Largura") ? "O tamanho do campo" :
                !NoEstadio(jogo("PitchCondition"), v, podem, "Gramado") ? "O gramado" : null;
            return errado == null ? null : errado + " do estádio na memória não bate com o jogo. Edição bloqueada.";
        }

        private static bool NoEstadio(string texto, Dictionary<string, int> naMemoria, Func<string, int, List<int>> podem, string campo)
        {
            int n, corte = campo == "Comprimento" || campo == "Largura" ? 10 : 1; // o jogo corta a casa decimal
            if (!int.TryParse(Regex.Replace(texto, "\\D", ""), NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
            return podem(campo, naMemoria[campo]).Exists(delegate(int x) { return x / corte == n; });
        }

        /// velho: se este numero ja foi trocado por nos neste atributo.
        public static string Comissao(Dictionary<string, int> v, MapaComissao mapa, Func<string, string> jogo, Func<string, int, bool> velho)
        {
            if (v == null) return "Não achei esta pessoa na memória. O técnico que é você não pode ser editado aqui.";
            int mostrados = 0, diferentes = 0;
            foreach (string[,] g in Rotulos.DaComissao)
                for (int i = 0; i < g.GetLength(0); i++)
                {
                    long n;
                    if (!Numero(jogo(NaComissao(g[i, 0])), out n) || n < 1) continue; // 0: o jogo nao mostra
                    mostrados++;
                    if (n != mapa.Exibido(g[i, 0], v[g[i, 0]]) && !velho(g[i, 0], (int)n)) diferentes++;
                }
            if (diferentes > 0) return diferentes + " atributos não batem com o jogo. Edição bloqueada.";
            return mostrados < MinConferidosNaComissao ? "O jogo não mostra os atributos de quem tem este cargo. Sem conferência, não edito." : null;
        }
    }

    /// O que o app pode mudar, e os limites que nao estao em Memoria.cs. As faixas de cada campo sao conferidas la, na gravacao.
    internal static class Regras
    {
        public const int IdadeMinima = 15, IdadeMaxima = 42, FolgaDoFim = 30;
        private static readonly Dictionary<string, string> doJogador = new Dictionary<string, string>(), doClube = new Dictionary<string, string>(), daComissao = new Dictionary<string, string>();

        static Regras()
        {
            Por(doJogador, "geral", Rotulos.Campos);
            Por(doJogador, "geral", Rotulos.Ocultos);
            Por(doJogador, "goleiro", Rotulos.DoGoleiro);
            Por(doJogador, "pes", Rotulos.Pes);
            Por(doJogador, "fisico", Rotulos.Fisico);
            for (int i = 0; i < Rotulos.Posicoes.GetLength(0); i++) doJogador[(string)Rotulos.Posicoes[i, 0]] = "posicoes";
            for (int i = 0; i < 64; i += 8) doJogador[Mapa.CampoDoBit(i)] = "caracteristicas";
            foreach (string c in new[] { "CA", "PA" }) doJogador[c] = daComissao[c] = "geral";
            foreach (string c in new[] { "NascDia", "NascAno", "Moral" }) doJogador[c] = "fisico";
            foreach (string c in new[] { "Salario", "FimDia", "FimAno" }) doJogador[c] = "contrato";
            for (int i = 0; i < 8; i++) doJogador["Lesao" + i] = "lesao";
            foreach (string c in new[] { "Lealdade", "Itens" }) doJogador[c] = "acordo";
            for (int i = 0; i < MapaContrato.MaximoDeItens; i++) foreach (string c in new[] { "Tipo", "Valor", "Extra" }) doJogador["Item" + i + c] = "acordo";
            foreach (string c in new[] { "Tempo", "Futuro0", "Futuro1", "Futuro2", "Futuro3" }) doJogador[c] = "tempo";
            foreach (string c in new[] { "Felicidade", "Satisfacao" }) doJogador[c] = "felicidade";
            doJogador["Camisa"] = "camisa";
            foreach (string c in new[] { "Situacao", "Lista", "MotivoLista", "MotivoEmprestimo" }) doJogador[c] = "situacao";
            doJogador["Preco"] = "preco";
            doJogador["DataInicio"] = "inicio";
            for (int i = 0; i < MapaMercado.MaximoDePremios; i++) doJogador["Premio" + i] = "premios";
            Por(doClube, "dinheiro", Rotulos.Dinheiro);
            Por(doClube, "instalacoes", Rotulos.Instalacoes);
            doClube["Reputacao"] = "instalacoes";
            foreach (string c in MapaEstadio.Nomes) doClube[c] = "estadio";
            foreach (string[,] g in Rotulos.DaComissao) Por(daComissao, "geral", g);
        }

        private static void Por(Dictionary<string, string> onde, string grupo, string[,] campos) { for (int i = 0; i < campos.GetLength(0); i++) onde[campos[i, 0]] = grupo; }

        /// A parte da ficha a que o campo pertence, ou null se ele nao pode ser editado.
        public static string Grupo(string tipo, string campo)
        {
            string g;
            return (tipo == "jogador" ? doJogador : tipo == "clube" ? doClube : daComissao).TryGetValue(campo, out g) ? g : null;
        }

        /// Por que este conjunto de mudancas nao pode ser gravado, ou null se pode. Voltar ao original pode sempre.
        public static string Jogador(Dictionary<string, int> agora, Dictionary<string, int> novos, Dictionary<string, int> originais, bool semCondicao, DateTime? hoje)
        {
            Func<string, int> fica = delegate(string c) { int x; return novos.TryGetValue(c, out x) ? x : agora[c]; };
            Func<string, bool> volta = delegate(string c) { int x; return !novos.ContainsKey(c) || (originais.TryGetValue(c, out x) && x == novos[c]); };
            if (semCondicao && novos.ContainsKey("Condicao")) return "ele está lesionado, e o jogo não mostra a condição para conferir";
            // No jogo todo jogador tem um pe no maximo.
            if ((!volta("PeEsquerdo") || !volta("PeDireito")) && Memoria.Exibido(Math.Max(fica("PeEsquerdo"), fica("PeDireito"))) < 20 && (fica("PeEsquerdo") < agora["PeEsquerdo"] || fica("PeDireito") < agora["PeDireito"]))
                return "um dos pés tem de ficar em 20";
            if (!volta("NascAno") || !volta("NascDia"))
            {
                if (!hoje.HasValue) return "o jogo não informou a data de hoje";
                int idade = Memoria.Idade(fica("NascAno"), fica("NascDia"), hoje.Value), antes = Memoria.Idade(agora["NascAno"], agora["NascDia"], hoje.Value);
                // Quem ja esta fora da faixa pode se aproximar dela, nao se afastar.
                if ((idade < IdadeMinima && idade <= antes) || (idade > IdadeMaxima && idade >= antes)) return "a idade tem de ficar entre " + IdadeMinima + " e " + IdadeMaxima + " anos";
            }
            return null;
        }

        /// O fim nao pode ficar no passado nem perto dele: o jogador sairia do clube.
        public static string Contrato(Dictionary<string, int> agora, Dictionary<string, int> novos, Dictionary<string, int> originais, DateTime? hoje)
        {
            if (!novos.ContainsKey("FimAno") && !novos.ContainsKey("FimDia")) return null;
            int ano = novos.ContainsKey("FimAno") ? novos["FimAno"] : agora["FimAno"], dia = novos.ContainsKey("FimDia") ? novos["FimDia"] : agora["FimDia"], x;
            if (ano < 1901 || ano > 3000 || dia < 1 || dia > 366) return "a data do fim do contrato não existe";
            DateTime fim = new DateTime(ano, 1, 1).AddDays(dia - 1), era = new DateTime(agora["FimAno"], 1, 1).AddDays(agora["FimDia"] - 1);
            bool volta = (!novos.ContainsKey("FimAno") || (originais.TryGetValue("FimAno", out x) && x == ano)) && (!novos.ContainsKey("FimDia") || (originais.TryGetValue("FimDia", out x) && x == dia));
            if (volta || fim >= era) return null;
            if (!hoje.HasValue) return "o jogo não informou a data de hoje, e sem ela não dá para encurtar o contrato";
            return fim < hoje.Value.AddDays(FolgaDoFim) ? "o contrato não pode acabar no passado nem nos próximos " + FolgaDoFim + " dias" : null;
        }

        /// Os detalhes do contrato: o que nao faz sentido no jogo, mesmo cabendo na memoria. donoDaCamisa: quem do elenco usa o numero, ou null.
        public static string Detalhes(MapaContrato mapa, Dictionary<string, int> agora, Dictionary<string, int> novos, Dictionary<string, int> originais, bool goleiro, Func<int, string> donoDaCamisa)
        {
            foreach (KeyValuePair<string, int> n in novos)
            {
                int x;
                if (originais.TryGetValue(n.Key, out x) && x == n.Value) continue;
                if (n.Key == "Camisa")
                {
                    if (n.Value < 1 || n.Value > 99) return "o número da camisa vai de 1 a 99";
                    string dono = donoDaCamisa(n.Value);
                    if (dono != null) return "a camisa " + n.Value + " já é de " + dono;
                }
                if ((n.Key == "Felicidade" || n.Key == "Satisfacao") && (n.Value < -100 || n.Value > 100)) return "a felicidade vai de -100 a 100";
                if (n.Key == "Lealdade" && (n.Value < 0 || n.Value > 10000000)) return "o prêmio de lealdade passou do limite";
                if (n.Key == "Tempo" || n.Key.StartsWith("Futuro", StringComparison.Ordinal))
                    if (!(n.Value == 0 && n.Key != "Tempo") && (!mapa.Ordem.ContainsKey(n.Value) || !MapaContrato.TempoServe(n.Value, goleiro))) return "esse tempo de jogo não serve para ele";
            }
            return Itens(mapa, agora, novos, originais);
        }

        private static string Itens(MapaContrato mapa, Dictionary<string, int> agora, Dictionary<string, int> novos, Dictionary<string, int> originais)
        {
            Func<string, int> fica = delegate(string c) { int x; return novos.TryGetValue(c, out x) ? x : agora[c]; };
            int eram = agora["Itens"], n = fica("Itens"), lugares = agora["Lugares"];
            if (n != eram && n < 1) return "o contrato tem de ficar com pelo menos um bônus ou uma cláusula";
            if (n > lugares) return "não cabe mais nenhum bônus ou cláusula neste contrato";
            Dictionary<int, int> antes = new Dictionary<int, int>(), depois = new Dictionary<int, int>();
            var havia = new HashSet<string>();
            for (int i = 0; i < eram; i++)
            {
                Contar(antes, agora["Item" + i + "Tipo"]);
                havia.Add(agora["Item" + i + "Tipo"] + " " + agora["Item" + i + "Valor"] + " " + agora["Item" + i + "Extra"]);
            }
            for (int i = 0; i < lugares; i++)
            {
                string k = "Item" + i;
                bool mexeu = false, volta = true;
                foreach (string p in new[] { "Tipo", "Valor", "Extra" })
                {
                    int x;
                    if (!novos.ContainsKey(k + p)) continue;
                    mexeu = true;
                    volta &= originais.TryGetValue(k + p, out x) && x == novos[k + p];
                }
                if (i >= n) { if (mexeu && !volta) return "mudança num item que não existe"; continue; }
                int tipo = fica(k + "Tipo"), valor = fica(k + "Valor"), extra = fica(k + "Extra");
                Contar(depois, tipo);
                // O item que so mudou de lugar porque outro saiu, ou que voltou ao que era, nao precisa de mais nada.
                if ((!mexeu && i < eram) || (mexeu && volta) || havia.Contains(tipo + " " + valor + " " + extra)) continue;
                TipoDeItem t;
                if (!mapa.Itens.TryGetValue(tipo, out t) || t.Fixo) return "esse tipo de cláusula não dá para editar";
                if (!t.Aceita(valor, extra)) return "o valor de \"" + t.Nome + "\" não serve";
            }
            foreach (KeyValuePair<int, int> d in depois)
            {
                TipoDeItem t;
                bool varios = mapa.Itens.TryGetValue(d.Key, out t) && t.ComDois;
                if (d.Value > (varios ? 6 : 1) && d.Value > Conta(antes, d.Key)) return "\"" + (t == null ? "Outra cláusula" : t.Nome) + "\" já está no contrato";
            }
            foreach (KeyValuePair<int, int> a in antes)
                if (!mapa.Itens.ContainsKey(a.Key) && Conta(depois, a.Key) != a.Value) return "não dá para tirar uma cláusula que o editor não conhece";
            return null;
        }

        private static void Contar(Dictionary<int, int> onde, int tipo) { onde[tipo] = Conta(onde, tipo) + 1; }

        private static int Conta(Dictionary<int, int> onde, int tipo) { int n; return onde.TryGetValue(tipo, out n) ? n : 0; }

        /// A situacao, o preco pedido, o comeco do contrato e os premios. fim: quando o contrato acaba, com as mudancas.
        public static string Mercado(Dictionary<string, int> agora, Dictionary<string, int> novos, Dictionary<string, int> originais, DateTime? hoje, DateTime fim)
        {
            Func<string, int> fica = delegate(string c) { int x; return novos.TryGetValue(c, out x) ? x : agora[c]; };
            Func<string, bool> volta = delegate(string c) { int x; return !novos.ContainsKey(c) || (originais.TryGetValue(c, out x) && x == novos[c]); };
            if (!volta("Situacao") || !volta("Lista") || !volta("MotivoLista") || !volta("MotivoEmprestimo"))
            {
                int f = fica("Situacao");
                const int conhecidos = MapaMercado.NaVenda | MapaMercado.Emprestimo | MapaMercado.SemEmprestimo;
                if (((f ^ agora["Situacao"]) & ~conhecidos) != 0) return "essa situação de transferência não existe";
                if ((f & MapaMercado.Emprestimo) != 0 && (f & MapaMercado.SemEmprestimo) != 0) return "ele não pode estar para empréstimo e fora de empréstimo ao mesmo tempo";
                foreach (string c in new[] { "MotivoLista", "MotivoEmprestimo" }) if (!volta(c) && novos[c] != 0 && novos[c] != 2) return "essa situação de transferência não existe";
                DateTime? lista = MapaMercado.Dia(fica("Lista"));
                bool semData = (fica("Lista") & ~0xFE00) == MapaMercado.SemData;
                if ((f & MapaMercado.NaVenda) == 0 ? !semData : !lista.HasValue || semData || (hoje.HasValue && lista.Value > hoje.Value.Date)) return "a data em que ele foi posto à venda não combina com a situação";
            }
            if (!volta("Preco") && novos["Preco"] != MapaMercado.SemPreco && (novos["Preco"] < 1 || novos["Preco"] > MapaMercado.PrecoMaximo)) return "o preço pedido passou do limite";
            if (!volta("DataInicio"))
            {
                DateTime? inicio = MapaMercado.Dia(novos["DataInicio"]);
                if (!inicio.HasValue) return "a data do começo do contrato não existe";
                if (!hoje.HasValue) return "o jogo não informou a data de hoje";
                if (inicio.Value > hoje.Value.Date) return "o contrato não pode começar no futuro";
                if (inicio.Value >= fim || inicio.Value.AddYears(15) < fim) return "o contrato tem de durar no máximo 15 anos";
            }
            foreach (KeyValuePair<string, int> n in novos)
                if (n.Key.StartsWith("Premio", StringComparison.Ordinal) && !volta(n.Key) && (n.Value < 1 || n.Value > MapaMercado.PremioMaximo)) return "o prêmio passou do limite";
            return null;
        }

        /// A lesao so pode ir para o prazo da cura ou voltar ao que era.
        public static string Lesao(Dictionary<string, int> novos, Dictionary<string, int> curada, Dictionary<string, int> originais)
        {
            foreach (KeyValuePair<string, int> n in novos)
            {
                int x;
                if ((curada.TryGetValue(n.Key, out x) && x == n.Value) || (originais.TryGetValue(n.Key, out x) && x == n.Value)) continue;
                return "a lesão só pode ser curada ou voltar ao que era";
            }
            return null;
        }
    }
}
