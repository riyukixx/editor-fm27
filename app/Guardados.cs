// O que o app guarda ao lado dele, fora do jogo: as escolhas da pessoa e o retrato dos atributos do elenco de tempos em tempos.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace EditorInGame
{
    internal static class Arquivos
    {
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        /// Arquivo que falta ou esta estragado: comeca de novo.
        public static T Ler<T>(string arquivo) where T : class, new()
        {
            try { return Json().Deserialize<T>(File.ReadAllText(arquivo, Encoding.UTF8)) ?? new T(); }
            catch (IOException) { return new T(); }
            catch (UnauthorizedAccessException) { return new T(); }
            catch (ArgumentException) { return new T(); }
            catch (InvalidOperationException) { return new T(); }
        }

        /// Escreve ao lado e troca no fim: se faltar luz no meio, o arquivo de antes continua inteiro.
        public static void Escrever(string arquivo, object o)
        {
            string novo = arquivo + ".novo";
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            File.WriteAllText(novo, Json().Serialize(o), new UTF8Encoding(false));
            if (File.Exists(arquivo)) File.Replace(novo, arquivo, null); else File.Move(novo, arquivo);
        }
    }

    /// O modo legit (esconde CA, PA e ocultos), as buscas salvas e os modelos de jogador da pessoa. Valem para todos os saves.
    internal class Preferencias
    {
        public const int MaximoDeBuscas = 30, MaximoDeModelos = 40;
        private readonly string arquivo;
        private readonly object trava = new object();

        public Preferencias(string arquivo) { this.arquivo = arquivo; }

        public bool Legit { get { lock (trava) return true.Equals(Valor("legit")); } }

        private object Valor(string nome)
        {
            object v;
            return Arquivos.Ler<Dictionary<string, object>>(arquivo).TryGetValue(nome, out v) ? v : null;
        }

        public object Todas()
        {
            lock (trava) return Paineis.D("legit", true.Equals(Valor("legit")), "idioma", Idioma(Valor("idioma") as string), "buscas", Valor("buscas") as ArrayList ?? new ArrayList(), "modelos", Valor("modelos") as ArrayList ?? new ArrayList());
        }

        /// Quem nunca escolheu fica com o idioma do Windows: portugues ou, em qualquer outro, ingles.
        public static string Idioma(string escolhido)
        {
            return escolhido == "pt" || escolhido == "en" ? escolhido : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en";
        }

        /// q: so o que mudou.
        public void Mudar(Dictionary<string, object> q)
        {
            lock (trava)
            {
                Dictionary<string, object> tudo = Arquivos.Ler<Dictionary<string, object>>(arquivo);
                object v;
                if (q.TryGetValue("legit", out v) && v is bool) tudo["legit"] = v;
                if (q.TryGetValue("idioma", out v)) tudo["idioma"] = Idioma(v as string);
                var buscas = q.TryGetValue("buscas", out v) ? v as ArrayList : null;
                if (buscas != null)
                {
                    if (buscas.Count > MaximoDeBuscas) throw new Recusa("cabem " + MaximoDeBuscas + " buscas salvas. Apague alguma antes");
                    tudo["buscas"] = buscas;
                }
                var modelos = q.TryGetValue("modelos", out v) ? v as ArrayList : null;
                if (modelos != null)
                {
                    if (modelos.Count > MaximoDeModelos) throw new Recusa("cabem " + MaximoDeModelos + " modelos seus. Apague algum antes");
                    tudo["modelos"] = modelos;
                }
                try { Arquivos.Escrever(arquivo, tudo); }
                catch (IOException e) { throw new Recusa("não consegui guardar: " + e.Message); }
                catch (UnauthorizedAccessException e) { throw new Recusa("não consegui guardar: " + e.Message); }
            }
        }
    }

    /// Um retrato dos atributos, do CA e do PA do elenco a cada leitura, um arquivo por save. Vale a data do jogo, nao a do Windows.
    internal class Evolucao
    {
        public static readonly string[] Campos = Juntar();
        /// Dias entre um retrato e o seguinte; os de mais de um ano ficam mais espacados. O primeiro e o ultimo ficam sempre.
        private const int Intervalo = 7, IntervaloAntigo = 28, Antigo = 365;
        private readonly string pasta;
        private readonly object trava = new object();

        public class Foto { public string dia; public Dictionary<string, int[]> j = new Dictionary<string, int[]>(); }
        public class Arquivo { public List<string> campos = new List<string>(); public List<Foto> fotos = new List<Foto>(); }

        public Evolucao(string pasta) { this.pasta = pasta; }

        private static string[] Juntar()
        {
            var r = new List<string>(Rotulos.Buscaveis);
            r.Add("CA");
            r.Add("PA");
            return r.ToArray();
        }

        private string Onde(string save)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) save = save.Replace(c, '_');
            return Path.Combine(pasta, save + ".json");
        }

        private static DateTime Dia(Foto f)
        {
            DateTime d;
            return DateTime.TryParseExact(f.dia, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MaxValue;
        }

        private Arquivo Ler(string save)
        {
            Arquivo a = Arquivos.Ler<Arquivo>(Onde(save));
            if (a.fotos == null || a.campos == null) return new Arquivo();
            a.fotos.RemoveAll(delegate(Foto f) { return f == null || f.j == null || Dia(f) == DateTime.MaxValue; });
            if (string.Join(",", a.campos.ToArray()) == string.Join(",", Campos)) return a;
            // Feito por outra versao do app: cada valor vai para o lugar de agora pelo nome do atributo.
            foreach (Foto f in a.fotos)
                foreach (string uid in new List<string>(f.j.Keys))
                {
                    int[] velho = f.j[uid];
                    f.j[uid] = Array.ConvertAll(Campos, delegate(string c) { int i = a.campos.IndexOf(c); return i >= 0 && i < velho.Length ? velho[i] : 0; });
                }
            return a;
        }

        /// Guarda como o elenco esta hoje. Nao poder guardar nunca atrapalha a leitura do jogo.
        public void Anotar(Retrato r)
        {
            if (!r.Hoje.HasValue || r.Save.Length == 0) return;
            var hoje = new Foto { dia = r.Hoje.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
            for (int i = 0; i < r.Uids.Count; i++)
            {
                Dictionary<string, int> v = r.Valores[i];
                if (v != null) hoje.j[r.Uids[i].ToString(CultureInfo.InvariantCulture)] = Array.ConvertAll(Campos, delegate(string c) { int n; return v.TryGetValue(c, out n) ? n : 0; });
            }
            if (hoje.j.Count == 0) return;
            lock (trava)
                try
                {
                    Arquivo a = Ler(r.Save);
                    a.campos = new List<string>(Campos);
                    Juntar(a.fotos, hoje);
                    Arquivos.Escrever(Onde(r.Save), a);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }

        public static void Juntar(List<Foto> fotos, Foto nova)
        {
            DateTime d = Dia(nova);
            // Retrato de um dia que ainda nao chegou: o save voltou, e aquele futuro nao existe mais.
            fotos.RemoveAll(delegate(Foto f) { return Dia(f) >= d; });
            fotos.Sort(delegate(Foto a, Foto b) { return string.CompareOrdinal(a.dia, b.dia); });
            int n = fotos.Count;
            if (n > 1 && (Dia(fotos[n - 1]) - Dia(fotos[n - 2])).TotalDays < Intervalo) fotos.RemoveAt(n - 1);
            for (int i = 1; i < fotos.Count; i++)
                if ((d - Dia(fotos[i])).TotalDays > Antigo && (Dia(fotos[i]) - Dia(fotos[i - 1])).TotalDays < IntervaloAntigo) fotos.RemoveAt(i--);
            fotos.Add(nova);
        }

        /// Para cada um do elenco de agora, os valores em cada dia guardado (null se ele nao estava).
        public object De(Retrato r)
        {
            lock (trava)
            {
                List<Foto> fotos = Ler(r.Save).fotos;
                var j = new Dictionary<string, object>();
                foreach (uint u in r.Uids)
                {
                    string uid = u.ToString(CultureInfo.InvariantCulture);
                    j[uid] = fotos.ConvertAll(delegate(Foto f) { int[] v; return f.j.TryGetValue(uid, out v) ? v : null; });
                }
                return Paineis.D("campos", Campos, "dias", fotos.ConvertAll(delegate(Foto f) { return f.dia; }), "j", j);
            }
        }
    }
}