// A proxima fornada da base: o que o jogo diz dela e, fora do modo legit, os garotos que ele ja criou e ainda nao mostra. So le.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace EditorInGame
{
    internal class Fornadas
    {
        private const string Clube = "jogo/GameCurrentManagerClubTeam/Club", Previa = Clube + "/YouthCandidatesPreview", Posicoes = Previa + "/YouthIntakePositionPreviews";

        private readonly Canal canal;
        private readonly IMemoria memoria;
        private readonly Preferencias preferencias;

        public Fornadas(Canal canal, IMemoria memoria, Preferencias preferencias) { this.canal = canal; this.memoria = memoria; this.preferencias = preferencias; }

        /// garotos: null no modo legit, ou se nao da para ler. Os do modo legit nem saem daqui.
        public object Proxima(Retrato r)
        {
            Dictionary<string, string> resp = canal.Perguntar(new[] { Clube, Clube + "/DaysUntilYouthIntake", Previa + "/YouthIntakeStatus", Previa + "/YouthIntakeDescription", Posicoes + "|YouthIntakeStatus,YouthIntakeGrade" });
            var frases = new List<object>();
            string t;
            for (int i = 0; resp.ContainsKey(Posicoes + "#" + i); i++)
                if (resp.TryGetValue(Posicoes + "#" + i + "/YouthIntakeStatus", out t) && t.Length > 0) frases.Add(Paineis.D("texto", t, "nota", Numero(resp, Posicoes + "#" + i + "/YouthIntakeGrade")));
            List<object> garotos = null;
            if (!preferencias.Legit)
            {
                List<Garoto> todos = memoria.Fornada();
                string meu;
                int clube;
                bool sei = resp.TryGetValue(Clube, out meu) && meu.StartsWith("clube:") && int.TryParse(meu.Substring(6), NumberStyles.None, CultureInfo.InvariantCulture, out clube) || Falso(out clube);
                if (todos != null && sei)
                {
                    garotos = new List<object>();
                    foreach (Garoto g in todos) if (g.Clube == clube) garotos.Add(Um(g, r));
                }
            }
            return Paineis.D("dias", Numero(resp, Clube + "/DaysUntilYouthIntake"), "nota", Pega(resp, Previa + "/YouthIntakeStatus"), "texto", Pega(resp, Previa + "/YouthIntakeDescription"), "frases", frases, "garotos", garotos);
        }

        private static bool Falso(out int n) { n = -1; return false; }

        private static string Pega(Dictionary<string, string> r, string p) { string t; return r.TryGetValue(p, out t) ? t : ""; }

        private static object Numero(Dictionary<string, string> r, string p)
        {
            int n;
            return int.TryParse(Pega(r, p), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? (object)n : null;
        }

        private static object Um(Garoto g, Retrato r)
        {
            int jogaEm = 0, natural = 0;
            var familiar = new int[Busca.Posicoes.GetLength(0)];
            for (int p = 0; p < familiar.Length; p++)
            {
                int nota;
                if (!g.Valores.TryGetValue(Busca.Posicoes[p, 0], out nota)) continue;
                familiar[p] = nota;
                if (nota >= Memoria.PosicaoBoa) jogaEm |= 1 << p;
                if (nota >= Memoria.PosicaoNatural) natural |= 1 << p;
            }
            DateTime? nasceu = MapaMercado.Dia(MapaMercado.Data(g.NascDia, g.NascAno));
            object idade = null;
            if (nasceu.HasValue && r.Hoje.HasValue)
            {
                int anos = r.Hoje.Value.Year - nasceu.Value.Year;
                if (nasceu.Value.AddYears(anos) > r.Hoje.Value) anos--;
                idade = anos;
            }
            return Paineis.D("uid", g.Uid, "nome", g.Nome, "nacao", g.Nacao, "cidade", g.Cidade, "idade", idade, "nasceu", nasceu.HasValue ? nasceu.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null, "altura", g.Altura, "ca", g.CA, "pa", g.PA,
                "jogaEm", jogaEm, "natural", natural, "familiar", familiar, "posicao", "", "valores", g.Valores,
                "atributos", Array.ConvertAll(Rotulos.Buscaveis, delegate(string a) { int x; return g.Valores.TryGetValue(a, out x) ? x : 0; }));
        }
    }
}