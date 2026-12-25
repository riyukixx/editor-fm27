// A segunda tela da aba Clube: reputacao e instalacoes do clube do usuario.
// Os lugares na memoria vem do mapa-instalacoes.json, conferido por _tools\mapear_instalacoes.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        // Nome no mapa, nome na tela.
        private static readonly string[,] Instalacoes = Rotulos.Instalacoes;
        private static readonly string TreinoNoJogo = "TrainingFacilityRating" + Bindings.Separator + "Rating";
        private static readonly string BaseNoJogo = "YouthFacilityRating" + Bindings.Separator + "Rating";
        private static readonly string[] PedidosDasInstalacoes =
            { "Reputation", "PotentialReputation", "TrainingFacilityRating", "YouthFacilityRating", TreinoNoJogo, BaseNoJogo, "YouthCoachingLevel" };
        private static readonly int[] PassosDaReputacao = { -1000, -100, 100, 1000 };

        private bool nasInstalacoes;
        private string instalacoesBloqueio;
        private Dictionary<string, int> instalacoesNaMemoria;
        private readonly Dictionary<string, int> instalacoesNovas = new Dictionary<string, int>();
        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDasInstalacoes = Guardado.Instalacoes;

        private void ZerarInstalacoes()
        {
            instalacoesNaMemoria = null;
            instalacoesNovas.Clear();
            instalacoesBloqueio = "Conferindo com o jogo...";
        }

        // Depois de ConferirClube, que acha o clube. So libera se o que o jogo mostra for o da memoria, ou o de antes da nossa edicao.
        private void ConferirInstalacoes()
        {
            if (instalacoesBloqueio == null || caminhoDoClube == null) return;
            if (memoria.Instalacoes == null) { instalacoesBloqueio = "Falta o mapa das instalações para esta versão do FM."; return; }
            bool tempo = Time.realtimeSinceStartup - clubeDesde > 5f;
            if (clubeUid == 0) { if (tempo) instalacoesBloqueio = "O jogo não informou qual é o " + QueClube() + "."; return; }
            instalacoesNaMemoria = memoria.LerInstalacoes(clubeUid, clubeOnde);
            if (instalacoesNaMemoria == null) { instalacoesBloqueio = "Instalações não encontradas na memória. Feche e abra o editor."; return; }
            long reputacao, alvo, treino, daBase, jovens;
            if (!Ligacao.Numero(dados, caminhoDoClube, "Reputation", out reputacao) || !Ligacao.Numero(dados, caminhoDoClube, "PotentialReputation", out alvo) ||
                !Ligacao.Numero(dados, caminhoDoClube, TreinoNoJogo, out treino) || !Ligacao.Numero(dados, caminhoDoClube, BaseNoJogo, out daBase) ||
                !Ligacao.Numero(dados, caminhoDoClube, "YouthCoachingLevel", out jovens))
            {
                if (tempo) instalacoesBloqueio = "O jogo não respondeu a reputação e as instalações. Sem conferência, não edito.";
                return;
            }
            var antes = new Dictionary<string, int>(instalacoesNaMemoria);
            foreach (KeyValuePair<string, int> o in Originais(originaisDasInstalacoes, clubeUid, instalacoesNaMemoria)) antes[o.Key] = o.Value;
            string errado = null;
            // A reputacao que o jogo mostra demora a mudar; o alvo muda antes. Basta um dos dois.
            foreach (Dictionary<string, int> v in new[] { instalacoesNaMemoria, antes })
            {
                errado = reputacao != v["Reputacao"] && alvo != Math.Max(v["Reputacao"], v["Alvo"]) ? "A reputação" :
                    treino != MapaInstalacoes.Palavra(v["Treino"]) ? "O centro de treinamento" :
                    daBase != MapaInstalacoes.Palavra(v["Base"]) ? "As instalações da base" : jovens != v["Jovens"] ? "O nível dos treinadores da base" : null;
                if (errado == null) break;
            }
            instalacoesBloqueio = errado == null ? null : errado + " na memória não bate com o jogo. Edição bloqueada.";
        }

        [HideFromIl2Cpp]
        private void AplicarInstalacoes(Dictionary<string, int> alvo)
        {
            if (instalacoesBloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(instalacoesNaMemoria, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarInstalacoes(alvo); })) return;
            string erro = memoria.GravarInstalacoes(clubeUid, clubeOnde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Instalacoes " + clubeUid + ": " + erro);
                return;
            }
            Registrar(originaisDasInstalacoes, clubeUid, "instalacoes " + (clubeNome ?? "?"), mudancas);
            instalacoesNaMemoria = memoria.LerInstalacoes(clubeUid, clubeOnde);
            instalacoesNovas.Clear();
            if (instalacoesNaMemoria == null) instalacoesBloqueio = "Instalações não encontradas na memória. Feche e abra o editor.";
            bool reputacao = mudancas.Exists(delegate(Mudanca x) { return x.Atributo == "Reputacao"; });
            mensagem = reputacao ? "Gravado. A reputação pode levar até um mês do jogo para aparecer. Salve o jogo para manter."
                                 : "Gravado. Aparece no jogo depois que você passar o dia. Salve o jogo para manter.";
        }

        // ---------- desenho ----------

        private void DesenharTelasDoClube()
        {
            GUI.color = nasInstalacoes ? Color.white : Color.yellow;
            if (Botao(700, 110, 180, "Dinheiro e estádio")) nasInstalacoes = false;
            GUI.color = nasInstalacoes ? Color.yellow : Color.white;
            if (Botao(890, 110, 240, "Reputação e instalações")) nasInstalacoes = true;
            GUI.color = Color.white;
        }

        private void DesenharInstalacoes()
        {
            GUI.Label(new Rect(80, 110, 600, 24), (clubeNome ?? "Clube") + (clubeUid == 0 ? "" : "   UID " + clubeUid));
            bool pode = instalacoesBloqueio == null;
            if (instalacoesNaMemoria != null)
            {
                int reputacao = DasInstalacoes("Reputacao");
                LinhaDasInstalacoes(170, "Reputacao", "Reputação do clube", reputacao.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".") + " de 10.000");
                for (int k = 0; pode && k < PassosDaReputacao.Length; k++)
                    if (Botao(480 + k * 98, 170, 90, (PassosDaReputacao[k] > 0 ? "+" : "") + PassosDaReputacao[k])) MudarReputacao(reputacao + PassosDaReputacao[k]);
                for (int i = 0; i < Instalacoes.GetLength(0); i++)
                {
                    string c = Instalacoes[i, 0];
                    float y = 230 + i * 44;
                    int v = DasInstalacoes(c);
                    LinhaDasInstalacoes(y, c, Instalacoes[i, 1], v + " de 20");
                    if (!pode) continue;
                    if (Botao(480, y, 90, "-1") && v > 1) GuardarInstalacoes(c, v - 1);
                    if (Botao(578, y, 90, "+1") && v < 20) GuardarInstalacoes(c, v + 1);
                    if (Botao(676, y, 90, "Máximo")) GuardarInstalacoes(c, 20);
                }
            }
            if (!pode) { GUI.Label(new Rect(80, 470, 900, 24), instalacoesBloqueio); return; }
            if (Botao(80, 470, 180, "Gravar mudanças")) AplicarInstalacoes(new Dictionary<string, int>(instalacoesNovas));
            if (Botao(270, 470, 180, "Descartar mudanças")) instalacoesNovas.Clear();
            if (instalacoesNaMemoria == null) return;
            Dictionary<string, int> volta = Originais(originaisDasInstalacoes, clubeUid, instalacoesNaMemoria);
            if (volta.Count > 0 && Botao(460, 470, 220, "Voltar aos originais")) AplicarInstalacoes(volta);
        }

        private int DasInstalacoes(string campo)
        {
            int v;
            return instalacoesNovas.TryGetValue(campo, out v) ? v : instalacoesNaMemoria[campo];
        }

        private void LinhaDasInstalacoes(float y, string campo, string nome, string valor)
        {
            GUI.color = instalacoesNovas.ContainsKey(campo) ? Color.yellow : Color.white;
            GUI.Label(new Rect(80, y, 210, 24), nome);
            GUI.Label(new Rect(300, y, 170, 24), valor);
            GUI.color = Color.white;
        }

        private void MudarReputacao(int valor)
        {
            GuardarInstalacoes("Reputacao", Math.Max(1, Math.Min(10000, valor)));
        }

        private void GuardarInstalacoes(string campo, int valor)
        {
            if (valor == instalacoesNaMemoria[campo]) instalacoesNovas.Remove(campo);
            else instalacoesNovas[campo] = valor;
        }
    }
}
