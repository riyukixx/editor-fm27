// O aviso de CA: quando os atributos pedem mais CA do que o jogador tem, o jogo baixa todos os atributos dele, de uma vez, em
// alguma das semanas seguintes. O editor so avisa e oferece o numero; quem decide e o usuario.
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private const int CAMaximo = 200;
        // Menos que isto nao vale um aviso.
        private const int FaltaMinima = 2;
        private ContaCA contaCA;
        // O desvio de cada jogador antes da primeira edicao, por save. Sem isto, quem grava so os atributos perde o aviso ao voltar.
        private readonly Dictionary<string, double> desvios = Guardado.Desvios;

        [HideFromIl2Cpp]
        private string ChaveDoDesvio(Jogador j) { return j.Uid + " " + Copia.NomeDoSave(Ligacao.Texto(dados, caminhoDoJogo, NomeDoSave)); }

        [HideFromIl2Cpp]
        private void GuardarDesvio(Jogador j)
        {
            if (contaCA == null || !contaCA.Serve(j.NaMemoria)) return;
            string chave = ChaveDoDesvio(j);
            if (!desvios.ContainsKey(chave)) desvios[chave] = contaCA.Desvio(j.NaMemoria);
        }

        private void DesenharAvisoCA()
        {
            if (contaCA == null || atual.NaMemoria == null || !contaCA.Serve(atual.NaMemoria)) return;
            double desvio;
            if (!desvios.TryGetValue(ChaveDoDesvio(atual), out desvio)) desvio = contaCA.Desvio(atual.NaMemoria);
            int pede = contaCA.Pedido(Valor, desvio), ca = Valor("CA"), novo = Math.Min(pede, CAMaximo);
            if (pede - ca < FaltaMinima || novo <= ca && ca < CAMaximo) return;
            GUI.color = Color.yellow;
            GUI.Label(new Rect(340, 690, 830, 40), "Estes atributos pedem CA " + pede + " e ele tem " + ca + ". " +
                (ca >= CAMaximo ? "O máximo é 200, então o jogo deve baixar todos os atributos dele nas próximas semanas."
                                : "Sem subir o CA, o jogo deve baixar todos os atributos dele nas próximas semanas."));
            if (novo > ca && Botao(950, 655, 220, "Subir CA para " + novo)) MudarHabilidade("CA", novo);
            GUI.color = Color.white;
        }
    }
}
