// O estadio do clube, na aba Clube: capacidade, gramado e tamanho do campo.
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
        private static readonly string[] PedidosDoEstadio = { "Name", "TotalCapacity", "PitchLength", "PitchWidth", "PitchCondition" };
        private static readonly int[] PassosDaCapacidade = { -5000, -1000, 1000, 5000, 20000 };

        private string caminhoDoEstadio, estadioNome, estadioBloqueio;
        private int estadioIndice;
        private ulong estadioOnde;
        private Dictionary<string, int> estadioNaMemoria;
        private Dictionary<string, int> estadioNovos = new Dictionary<string, int>();
        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDoEstadio = Guardado.Estadio;

        private void LigarEstadio()
        {
            estadioIndice = -1;
            estadioOnde = 0;
            estadioNome = null;
            estadioNaMemoria = null;
            estadioNovos.Clear();
            estadioBloqueio = "Conferindo com o jogo...";
            Ligacao.Ligar(dados, this, RaizDoTime(), NoTime("Stadium"));
            caminhoDoEstadio = RaizDoTime() + Bindings.Separator + NoTime("Stadium");
            foreach (string s in PedidosDoEstadio) Ligacao.Ligar(dados, this, caminhoDoEstadio, s);
        }

        private void DesligarEstadio()
        {
            if (caminhoDoEstadio == null) return;
            foreach (string s in PedidosDoEstadio) Ligacao.Desligar(dados, caminhoDoEstadio, s);
            Ligacao.Desligar(dados, RaizDoTime(), NoTime("Stadium"));
            caminhoDoEstadio = null;
        }

        // So libera se nome, capacidade, medidas e gramado na memoria forem os que o jogo mostra.
        private void ConferirEstadio()
        {
            if (estadioBloqueio == null || caminhoDoEstadio == null) return;
            if (memoria.Estadio == null) { estadioBloqueio = "Falta o mapa do estádio para esta versão do FM."; return; }
            bool tempo = Time.realtimeSinceStartup - clubeDesde > 5f;
            if (estadioIndice < 0) estadioIndice = Ligacao.IndiceDoEstadio(dados, RaizDoTime(), NoTime("Stadium"));
            var noJogo = new string[PedidosDoEstadio.Length];
            for (int i = 0; i < noJogo.Length; i++)
            {
                noJogo[i] = Ligacao.Texto(dados, caminhoDoEstadio, PedidosDoEstadio[i]);
                if (estadioIndice >= 0 && !string.IsNullOrEmpty(noJogo[i])) continue;
                if (tempo) estadioBloqueio = "O jogo não informou o estádio do " + QueClube() + ".";
                return;
            }
            estadioOnde = memoria.OndeEstadio(estadioIndice);
            estadioNaMemoria = memoria.LerEstadio(estadioIndice, estadioOnde);
            if (estadioNaMemoria == null) { estadioBloqueio = "Estádio não encontrado na memória. Feche e abra o editor."; return; }
            estadioNome = Ligacao.Limpar(noJogo[0]);
            Dictionary<string, int> antes = Originais(originaisDoEstadio, (uint)estadioIndice, estadioNaMemoria);
            string errado = estadioNome != memoria.NomeDoEstadio(estadioOnde).Trim() ? "O nome" :
                !NoEstadio(noJogo[1], antes, "Limite") && !NoEstadio(noJogo[1], antes, "Capacidade") ? "A capacidade" :
                !NoEstadio(noJogo[2], antes, "Comprimento") || !NoEstadio(noJogo[3], antes, "Largura") ? "O tamanho do campo" :
                !NoEstadio(noJogo[4], antes, "Gramado") ? "O gramado" : null;
            estadioBloqueio = errado == null ? null : errado + " do estádio na memória não bate com o jogo. Edição bloqueada.";
        }

        // O numero do jogo e o da memoria, ou o de antes da nossa edicao: a tela so muda depois que o dia passa.
        [HideFromIl2Cpp]
        private bool NoEstadio(string texto, Dictionary<string, int> antes, string campo)
        {
            int n, v = estadioNaMemoria[campo], velho;
            if (!int.TryParse(Regex.Replace(texto, "\\D", ""), NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
            if (!antes.TryGetValue(campo, out velho)) velho = v;
            if (campo == "Comprimento" || campo == "Largura") { v /= 10; velho /= 10; } // o jogo corta a casa decimal
            return n == v || n == velho;
        }

        [HideFromIl2Cpp]
        private void AplicarEstadio(Dictionary<string, int> alvo)
        {
            if (estadioBloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(estadioNaMemoria, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarEstadio(alvo); })) return;
            string erro = memoria.GravarEstadio(estadioIndice, estadioOnde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Estadio " + estadioIndice + ": " + erro);
                return;
            }
            Registrar(originaisDoEstadio, (uint)estadioIndice, "estadio " + (estadioNome ?? "?"), mudancas);
            estadioNaMemoria = memoria.LerEstadio(estadioIndice, estadioOnde);
            estadioNovos.Clear();
            if (estadioNaMemoria == null) estadioBloqueio = "Estádio não encontrado na memória. Feche e abra o editor.";
            mensagem = "Gravado. O estádio muda na tela depois que você passar o dia. Salve o jogo para manter.";
        }

        // ---------- desenho ----------

        private void DesenharEstadio()
        {
            const float y = 370;
            GUI.Label(new Rect(80, y, 900, 24), "ESTÁDIO" + (estadioNome == null ? "" : "   " + estadioNome + "  (vale para todos os times que jogam nele)"));
            if (estadioNaMemoria != null)
            {
                bool pode = estadioBloqueio == null;
                int capacidade = DoEstadio("Capacidade"), sentados = DoEstadio("Sentados");
                Linha(y + 34, "Capacidade", capacidade.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".") +
                    (sentados == capacidade ? "" : " (" + sentados.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".") + " sentados)"), "Capacidade");
                for (int k = 0; pode && k < PassosDaCapacidade.Length; k++)
                    if (Botao(460 + k * 98, y + 34, 90, NomeDoPasso(PassosDaCapacidade[k])))
                        estadioNovos = Memoria.ComCapacidade(estadioNaMemoria, estadioNovos, capacidade + PassosDaCapacidade[k]);
                int gramado = DoEstadio("Gramado");
                Linha(y + 74, "Gramado", gramado / 2 + "%", "Gramado");
                if (pode && Botao(460, y + 74, 188, "Deixar perfeito")) GuardarEstadio("Gramado", Memoria.TetoDoEstadio("Gramado"));
                Linha(y + 114, "Tamanho do campo", DoEstadio("Comprimento") / 10 + " x " + DoEstadio("Largura") / 10 + " m", "Comprimento", "Largura");
                if (pode)
                {
                    BotoesDeMedida(460, y + 114, "Comprimento", "Compr.");
                    BotoesDeMedida(656, y + 114, "Largura", "Largura");
                }
            }
            if (estadioBloqueio != null) { GUI.Label(new Rect(80, y + 160, 900, 24), estadioBloqueio); return; }
            if (Botao(80, y + 160, 180, "Gravar estádio")) AplicarEstadio(new Dictionary<string, int>(estadioNovos));
            if (Botao(270, y + 160, 180, "Descartar mudanças")) estadioNovos.Clear();
            if (estadioNaMemoria == null) return;
            Dictionary<string, int> volta = Originais(originaisDoEstadio, (uint)estadioIndice, estadioNaMemoria);
            if (volta.Count > 0 && Botao(460, y + 160, 220, "Voltar ao original")) AplicarEstadio(volta);
        }

        private int DoEstadio(string campo)
        {
            int v;
            return estadioNovos.TryGetValue(campo, out v) ? v : estadioNaMemoria[campo];
        }

        [HideFromIl2Cpp]
        private void Linha(float y, string nome, string valor, params string[] campos)
        {
            foreach (string c in campos) if (estadioNovos.ContainsKey(c)) GUI.color = Color.yellow;
            GUI.Label(new Rect(80, y, 200, 24), nome);
            GUI.Label(new Rect(290, y, 170, 24), valor);
            GUI.color = Color.white;
        }

        private void BotoesDeMedida(float x, float y, string campo, string nome)
        {
            if (Botao(x, y, 90, nome + " -1")) GuardarEstadio(campo, DoEstadio(campo) - 10);
            if (Botao(x + 98, y, 90, nome + " +1")) GuardarEstadio(campo, DoEstadio(campo) + 10);
        }

        private void GuardarEstadio(string campo, int valor)
        {
            if (valor < Memoria.PisoDoEstadio(campo) || valor > Memoria.TetoDoEstadio(campo)) return;
            if (valor == estadioNaMemoria[campo]) estadioNovos.Remove(campo);
            else estadioNovos[campo] = valor;
        }
    }
}
