// O dinheiro na aba Clube do editor: saldo, verba de transferencias e folha salarial do clube do usuario.
// O jogo guarda tudo em libras (a folha, por semana); a tela mostra na moeda escolhida no FM.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using FM.UI;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        // Nome no mapa, nome na tela, propriedade do jogo.
        private static readonly string[,] Dinheiro = Rotulos.Dinheiro;
        private static readonly int[] Passos = { -10000000, -1000000, 1000000, 10000000, 100000000 };
        private static readonly int[] PassosDaFolha = { -1000000, -100000, 100000, 1000000, 10000000 };
        private const double SemanasPorMes = 52.0 / 12.0;

        private bool noClube;
        private string caminhoDoClube, clubeNome, clubeBloqueio;
        private uint clubeUid;
        private ulong clubeOnde;
        private float clubeDesde;
        private double cambio;
        private Dictionary<string, int> clubeNaMemoria;
        private readonly Dictionary<string, int> clubeNovos = new Dictionary<string, int>();
        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDoClube = Guardado.Dinheiro;

        private void LigarClube()
        {
            clubeUid = 0;
            clubeOnde = 0;
            clubeNome = null;
            clubeNaMemoria = null;
            clubeNovos.Clear();
            clubeBloqueio = "Conferindo com o jogo...";
            clubeDesde = Time.realtimeSinceStartup;
            cambio = Cambio();
            ZerarInstalacoes();
            if (clubeIndice < 0) caminhoDoClube = caminhoDoJogo + Bindings.Separator + OTime + Bindings.Separator + "Club";
            else
            {
                caminhoDoClube = caminhoAlheio = "editoringame_k" + (++clubesAbertos).ToString(CultureInfo.InvariantCulture);
                raizAlheia = Ligacao.Pendurar(dados, caminhoAlheio, new ClubReference(clubeIndice));
            }
            foreach (string s in PedidosDoClube()) Ligacao.Ligar(dados, this, caminhoDoClube, s);
        }

        private void DesligarClube()
        {
            if (caminhoDoClube == null) return;
            foreach (string s in PedidosDoClube()) Ligacao.Desligar(dados, caminhoDoClube, s);
            caminhoDoClube = null;
            if (caminhoAlheio != null) dados.Remove(ref raizAlheia);
            caminhoAlheio = null;
        }

        private static IEnumerable<string> PedidosDoClube()
        {
            yield return "UniqueId";
            foreach (string s in Ligacao.Nomes) yield return s;
            for (int i = 0; i < Dinheiro.GetLength(0); i++) yield return Dinheiro[i, 2];
            foreach (string s in PedidosDasInstalacoes) yield return s;
        }

        // So libera se saldo, verba e folha na memoria forem exatamente o que o jogo responde.
        private void ConferirClube()
        {
            if (clubeBloqueio == null || caminhoDoClube == null) return;
            if (memoria.Clube == null) { clubeBloqueio = "Falta o mapa do clube para esta versão do FM."; return; }
            long n;
            bool tempo = Time.realtimeSinceStartup - clubeDesde > 5f;
            if (clubeNome == null) clubeNome = Ligacao.Nome(dados, caminhoDoClube);
            if (!Ligacao.Numero(dados, caminhoDoClube, "UniqueId", out n) || n <= 0 || n > uint.MaxValue)
            {
                if (tempo) clubeBloqueio = "O jogo não informou qual é o " + QueClube() + ".";
                return;
            }
            clubeUid = (uint)n;
            if (clubeIndice < 0) meuClube = clubeUid;
            clubeOnde = memoria.OndeClube(clubeUid);
            clubeNaMemoria = memoria.LerFinancas(clubeUid, clubeOnde);
            if (clubeNaMemoria == null) { clubeBloqueio = "Clube não encontrado na memória. Feche e abra o editor."; return; }
            int iguais = 0, diferentes = 0;
            for (int i = 0; i < Dinheiro.GetLength(0); i++)
            {
                if (!Ligacao.Numero(dados, caminhoDoClube, Dinheiro[i, 2], out n)) continue;
                string c = Dinheiro[i, 0];
                Mudanca nossa;
                Dictionary<string, Mudanca> antigos;
                if (n == clubeNaMemoria[c] ||
                    (originaisDoClube.TryGetValue(clubeUid, out antigos) && antigos.TryGetValue(c, out nossa) && nossa.Depois == clubeNaMemoria[c] && nossa.Antes == n))
                    iguais++;
                else diferentes++;
            }
            if (diferentes > 0) clubeBloqueio = "O dinheiro na memória não bate com o jogo. Edição bloqueada.";
            else if (iguais == Dinheiro.GetLength(0)) clubeBloqueio = null;
            else if (tempo) clubeBloqueio = "O jogo não respondeu o dinheiro do clube. Sem conferência, não edito.";
        }

        [HideFromIl2Cpp]
        private void AplicarClube(Dictionary<string, int> alvo)
        {
            if (clubeBloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(clubeNaMemoria, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarClube(alvo); })) return;
            string erro = memoria.GravarFinancas(clubeUid, clubeOnde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Clube " + clubeUid + ": " + erro);
                return;
            }
            Registrar(originaisDoClube, clubeUid, "clube " + (clubeNome ?? "?"), mudancas);
            clubeNaMemoria = memoria.LerFinancas(clubeUid, clubeOnde);
            clubeNovos.Clear();
            if (clubeNaMemoria == null) clubeBloqueio = "Clube não encontrado na memória. Feche e abra o editor.";
            mensagem = "Gravado. O saldo aparece na tela depois que você passar o dia. Salve o jogo para manter.";
        }

        // ---------- desenho ----------

        private void DesenharClube()
        {
            GUI.Label(new Rect(80, 110, 600, 24), (clubeNome ?? "Clube") + (clubeUid == 0 ? "" : "   UID " + clubeUid));
            if (clubeNaMemoria != null)
                for (int i = 0; i < Dinheiro.GetLength(0); i++)
                {
                    string c = Dinheiro[i, 0];
                    float y = 160 + i * 44;
                    int valor;
                    bool mudou = clubeNovos.TryGetValue(c, out valor);
                    if (!mudou) valor = clubeNaMemoria[c];
                    GUI.color = mudou ? Color.yellow : Color.white;
                    GUI.Label(new Rect(80, y, 200, 24), Dinheiro[i, 1]);
                    GUI.Label(new Rect(290, y, 160, 24), EmDinheiro(c == "Folha" ? valor * SemanasPorMes : valor));
                    GUI.color = Color.white;
                    if (clubeBloqueio != null) continue;
                    int[] passos = c == "Folha" ? PassosDaFolha : Passos;
                    for (int k = 0; k < passos.Length; k++)
                        if (Botao(460 + k * 98, y, 90, NomeDoPasso(passos[k]))) MudarDinheiro(c, valor, passos[k]);
                }
            if (clubeBloqueio != null) { GUI.Label(new Rect(80, 300, 800, 24), clubeBloqueio); return; }
            if (Botao(80, 300, 180, "Gravar dinheiro")) AplicarClube(new Dictionary<string, int>(clubeNovos));
            if (Botao(270, 300, 180, "Descartar mudanças")) clubeNovos.Clear();
            if (clubeNaMemoria == null) return;
            Dictionary<string, int> volta = Originais(originaisDoClube, clubeUid, clubeNaMemoria);
            if (volta.Count > 0 && Botao(460, 300, 220, "Voltar aos originais")) AplicarClube(volta);
        }

        private void MudarDinheiro(string campo, int valor, int passo)
        {
            double libras = passo / cambio;
            if (campo == "Folha") libras /= SemanasPorMes;
            double novo = Math.Max(Memoria.Piso(campo), Math.Min(Memoria.Teto(campo), valor + libras));
            // Quem ja esta alem do limite nao e puxado para ele.
            if ((passo > 0 && novo < valor) || (passo < 0 && novo > valor)) return;
            int n = (int)Math.Round(novo);
            if (n == clubeNaMemoria[campo]) clubeNovos.Remove(campo);
            else clubeNovos[campo] = n;
        }

        private static string NomeDoPasso(int passo)
        {
            int v = Math.Abs(passo);
            return (passo < 0 ? "-" : "+") + (v >= 1000000 ? v / 1000000 + " mi" : v / 1000 + " mil");
        }

        // O mesmo texto que o jogo mostra, na moeda escolhida no FM.
        internal static string EmDinheiro(double libras)
        {
            try { return ChartCurrencyVisualFunctionLibrary.TranslateCurrencyValue(libras); }
            catch (Exception) { return "£ " + libras.ToString("N0", CultureInfo.InvariantCulture); }
        }

        // Quantas unidades da moeda da tela valem uma libra. 1 se nao der para saber: os botoes andam em libras.
        internal static double Cambio()
        {
            string pouco = EmDinheiro(50), muito = EmDinheiro(100000000);
            double a, b, c = 1;
            // "58 €" sem abreviacao da a ordem de grandeza; "116M €" da tres algarismos.
            if (!Regex.IsMatch(pouco, "\\d\\s*[A-Za-z]") && Quantia(pouco, out a) && a > 0 && Quantia(muito, out b) && b > 0)
            {
                c = b / 100000000;
                while (c < a / 50 / 30) c *= 1000;
                if (Math.Abs(c / (a / 50) - 1) > 0.05) c = 1;
                else c = Refinar(c, b);
            }
            Plugin.Registro.LogInfo("Moeda: 50 = " + pouco + ", 100000000 = " + muito + ", cambio " + c.ToString("0.####", CultureInfo.InvariantCulture));
            return c;
        }

        // O jogo corta os algarismos que sobram: o ponto em que "116M" vira "117M" da o cambio com precisao.
        private static double Refinar(double c, double mostrado)
        {
            double baixo = 100000000, alto = 102000000, n = mostrado;
            for (int i = 0; i < 24; i++)
            {
                double meio = (baixo + alto) / 2, m;
                if (!Quantia(EmDinheiro(meio), out m)) return c;
                if (m > mostrado) { alto = meio; n = m; } else baixo = meio;
            }
            double fino = c * n / mostrado * 100000000 / alto;
            return n > mostrado && Math.Abs(fino / c - 1) < 0.02 ? fino : c;
        }

        private static bool Quantia(string texto, out double n)
        {
            Match m = Regex.Match(texto, "\\d+(?:[.,]\\d{1,2}(?!\\d))?");
            return double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out n);
        }
    }
}
