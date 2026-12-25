// A tela Caracteristicas: o que o jogador gosta de fazer em campo ("Tenta Fintar", "Remata com Força"). Os nomes e o lugar na
// memoria vem do mapa-caracteristicas.json, escrito por _tools\mapear_caracteristicas.py. Cada caracteristica e um bit.
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private static readonly string[] Temas = Rotulos.Temas;
        private static readonly int[][] DoTema = Rotulos.DoTema;
        // Pares que se contradizem e que nenhum dos 14.454 jogadores com caracteristicas do save medido tem juntos.
        private static readonly int[,] Opostas = Rotulos.Opostas;
        private static readonly string[] PedidosDasCaracteristicas = { "PlayerTraitsVisible", "PlayerTraitsCount" };

        private int tema;
        // Quantas ele tinha antes de cada gravacao nossa: o jogo segue respondendo a quantidade velha ate o dia passar.
        private readonly Dictionary<string, HashSet<int>> quantidades = Guardado.Quantidades;

        [HideFromIl2Cpp]
        private int QuantasTem(Func<string, int> valor)
        {
            int n = 0;
            foreach (int bit in memoria.Mapa.Caracteristicas.Keys) if (Mapa.Ligada(valor, bit)) n++;
            return n;
        }

        [HideFromIl2Cpp]
        private void GuardarQuantidade(Jogador j)
        {
            if (!j.NaMemoria.ContainsKey(Mapa.CampoDoBit(0))) return;
            string chave = ChaveDoDesvio(j);
            if (!quantidades.ContainsKey(chave)) quantidades[chave] = new HashSet<int>();
            quantidades[chave].Add(QuantasTem(delegate(string c) { return j.NaMemoria[c]; }));
        }

        // O jogo diz quantas ele tem se o jogador foi observado. Dos outros, vale a conferencia do jogador.
        [HideFromIl2Cpp]
        private void ConferirCaracteristicas(Jogador j)
        {
            if (j.BloqueioCaracteristicas == null || j.NaMemoria == null || !j.NaMemoria.ContainsKey(Mapa.CampoDoBit(0))) return;
            string visivel = (Ligacao.Texto(dados, j.Caminho, PedidosDasCaracteristicas[0]) ?? "").ToLowerInvariant();
            long n;
            bool tempo = Time.realtimeSinceStartup - j.PedidoEm > 5f;
            if (visivel == "true" || visivel == "1")
            {
                if (!Ligacao.Numero(dados, j.Caminho, PedidosDasCaracteristicas[1], out n)) return;
                HashSet<int> velhas;
                bool bate = n == QuantasTem(delegate(string c) { return j.NaMemoria[c]; }) ||
                            (quantidades.TryGetValue(ChaveDoDesvio(j), out velhas) && velhas.Contains((int)n));
                j.BloqueioCaracteristicas = bate ? null : "O jogo mostra " + n + " características, e a memória não bate. Edição bloqueada.";
            }
            else if (!j.DoElenco && j.Bloqueio == null && (visivel.Length > 0 || tempo)) j.BloqueioCaracteristicas = null;
            else if (tempo) j.BloqueioCaracteristicas = "O jogo não mostrou as características deste jogador. Sem conferência, não edito.";
        }

        [HideFromIl2Cpp]
        private void TrocarCaracteristica(int bit)
        {
            string campo = Mapa.CampoDoBit(bit), tirei = "";
            bool ligar = !Mapa.Ligada(Valor, bit);
            Guardar(campo, Valor(campo) ^ (1 << bit % 8));
            if (ligar)
                for (int i = 0; i < Opostas.GetLength(0); i++)
                {
                    int outra = Opostas[i, 0] == bit ? Opostas[i, 1] : Opostas[i, 1] == bit ? Opostas[i, 0] : -1;
                    if (outra < 0 || !Mapa.Ligada(Valor, outra)) continue;
                    campo = Mapa.CampoDoBit(outra);
                    Guardar(campo, Valor(campo) ^ (1 << outra % 8));
                    tirei += (tirei.Length > 0 ? " e " : "") + "\"" + memoria.Mapa.Caracteristicas[outra] + "\"";
                }
            mensagem = tirei.Length > 0 ? "Tirei " + tirei + ": não combina com esta." : Dica();
        }

        private void DesenharCaracteristicas(bool podeEditar)
        {
            Dictionary<int, string> nomes = memoria.Mapa.Caracteristicas;
            if (!atual.NaMemoria.ContainsKey(Mapa.CampoDoBit(0))) { GUI.Label(new Rect(340, 180, 700, 24), "Falta o mapa das características para esta versão do FM."); return; }
            podeEditar &= atual.BloqueioCaracteristicas == null;
            string tem = "";
            int total = 0;
            for (int t = 0; t < Temas.Length; t++)
            {
                int n = 0;
                foreach (int bit in DoTema[t])
                {
                    if (!Mapa.Ligada(Valor, bit)) continue;
                    n++;
                    tem += (total++ > 0 ? ", " : "") + nomes[bit];
                }
                GUI.color = tema == t ? Color.yellow : Color.white;
                if (Botao(340 + t * 166, 176, 160, Temas[t] + (n > 0 ? " (" + n + ")" : ""))) tema = t;
            }
            for (int i = 0; i < DoTema[tema].Length; i++)
            {
                int bit = DoTema[tema][i];
                bool agora = Mapa.Ligada(Valor, bit), mudou = agora != Mapa.Ligada(delegate(string c) { return atual.NaMemoria[c]; }, bit);
                GUI.color = mudou ? Color.yellow : agora ? Color.green : Color.white;
                if (Botao(340 + i % 2 * 415, 216 + i / 2 * 32, 405, nomes[bit] + (mudou ? agora ? "  (pôr)" : "  (tirar)" : "")) && podeEditar) TrocarCaracteristica(bit);
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(340, 490, 820, 80), total == 0 ? "Ele não tem nenhuma característica." : "Ele tem " + total + ": " + tem + ".");
            GUI.Label(new Rect(340, 590, 820, 40), atual.BloqueioCaracteristicas ?? "Clique para pôr ou tirar. Verde é o que ele já tem; amarelo é o que vai mudar quando você gravar.");
        }
    }
}
