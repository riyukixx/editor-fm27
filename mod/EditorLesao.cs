// Curar lesao, na tela Fisico. O editor so antecipa o prazo; quem encerra a lesao e o proprio jogo, em ate duas semanas.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private const string LesionadoNoJogo = "IsInjured", LesaoNoJogo = "InjuryPreventingTraining";

        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDasLesoes = Guardado.Lesoes;

        // So libera se a memoria e o jogo concordam que ele esta, ou nao esta, lesionado.
        [HideFromIl2Cpp]
        private void ConferirLesao(Jogador j)
        {
            if (j.BloqueioLesao == null) return;
            string noJogo = (Ligacao.Texto(dados, j.Caminho, LesionadoNoJogo) ?? "").ToLowerInvariant();
            if (noJogo != "true" && noJogo != "false")
            {
                if (Time.realtimeSinceStartup - j.PedidoEm > 5f) j.BloqueioLesao = "o jogo não informou";
                return;
            }
            j.Lesoes = memoria.LerLesoes(j.Uid, j.Onde);
            j.BloqueioLesao = j.Lesoes == null ? "não encontrada na memória" : j.Lesoes.Count > 0 == (noJogo == "true") ? null : "a memória não bate com o jogo";
            if (j.BloqueioLesao == null && j.Lesoes.Count > 0) ContarDias(j);
        }

        // Ha quantos dias ele esta parado, pela data do jogo.
        [HideFromIl2Cpp]
        private void ContarDias(Jogador j)
        {
            int ano, dia;
            Dictionary<string, System.DateTime> inicio = memoria.InicioDasLesoes(j.Uid, j.Onde);
            if (inicio == null || !DataDoJogo(Ligacao.Texto(dados, caminhoDoJogo, DataDeHoje), out ano, out dia)) { j.BloqueioLesao = "o jogo não informou a data"; return; }
            System.DateTime hoje = new System.DateTime(ano, 1, 1).AddDays(dia - 1);
            j.DiasDeLesao.Clear();
            foreach (KeyValuePair<string, System.DateTime> i in inicio) j.DiasDeLesao[i.Key] = (int)(hoje - i.Value).TotalDays;
            foreach (string c in j.Lesoes.Keys)
                if (!j.DiasDeLesao.ContainsKey(c) || j.DiasDeLesao[c] < 0) { j.BloqueioLesao = "a data da lesão não faz sentido"; return; }
        }

        [HideFromIl2Cpp]
        private void AplicarLesoes(Jogador j, Dictionary<string, int> alvo)
        {
            if (j.BloqueioLesao != null || j.Bloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(j.Lesoes, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarLesoes(j, alvo); })) return;
            string erro = memoria.GravarLesoes(j.Uid, j.Onde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Lesao UID " + j.Uid + ": " + erro);
                return;
            }
            Registrar(originaisDasLesoes, j.Uid, "lesao de " + (j.Nome ?? "?"), mudancas);
            j.Lesoes = memoria.LerLesoes(j.Uid, j.Onde);
            if (j.Lesoes == null) j.BloqueioLesao = "não encontrada na memória";
            // Sem clube, ele recupera a condicao mas segue marcado (dois casos em 24/12/2026).
            mensagem = !j.DoElenco && string.IsNullOrEmpty(j.Clube) ? "Gravado. Ele recupera a condição, mas sem clube pode seguir marcado como lesionado. Salve o jogo para manter." :
                "Gravado. O jogo dá a alta em até duas semanas. Salve o jogo para manter.";
        }

        private void DesenharLesao(float y, bool podeEditar)
        {
            GUI.Label(new Rect(340, y, 180, 24), "Lesão");
            if (atual.BloqueioLesao != null || atual.Lesoes == null) { GUI.Label(new Rect(530, y, 600, 24), atual.BloqueioLesao ?? "não encontrada na memória"); return; }
            if (atual.Lesoes.Count == 0) { GUI.Label(new Rect(530, y, 300, 24), "nenhuma"); return; }
            bool curta = true;
            int minimo = 0, maximo = 0;
            foreach (KeyValuePair<string, int> l in atual.Lesoes)
            {
                int decorridos = atual.DiasDeLesao[l.Key];
                curta &= !Memoria.PrecisaCurar(l.Value, decorridos);
                minimo = Math.Max(minimo, (l.Value >> 16) - decorridos);
                maximo = Math.Max(maximo, (l.Value & 0xFFFF) - decorridos);
            }
            string qual = Ligacao.Limpar(Ligacao.Texto(dados, atual.Caminho, LesaoNoJogo) ?? "");
            GUI.Label(new Rect(530, y, 440, 24), (qual == "" ? "lesionado" : qual) + (maximo <= 0 ? ", esperando a alta do jogo" : ", volta em " + (minimo > 0 ? minimo.ToString(CultureInfo.InvariantCulture) + " a " : "até ") + maximo.ToString(CultureInfo.InvariantCulture) + " dias"));
            if (!podeEditar) return;
            if (!curta && Botao(980, y, 160, "Curar"))
            {
                var alvo = new Dictionary<string, int>();
                foreach (string c in atual.Lesoes.Keys) alvo[c] = Memoria.PrecisaCurar(atual.Lesoes[c], atual.DiasDeLesao[c]) ? Memoria.DuracaoCurada(atual.Lesoes[c], atual.DiasDeLesao[c]) : atual.Lesoes[c];
                AplicarLesoes(atual, alvo);
                return;
            }
            Dictionary<string, int> volta = Originais(originaisDasLesoes, atual.Uid, atual.Lesoes);
            if (volta.Count > 0 && Botao(980, y, 160, "Desfazer a cura")) AplicarLesoes(atual, volta);
        }
    }
}
