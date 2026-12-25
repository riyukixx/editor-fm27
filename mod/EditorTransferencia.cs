// Transferencia direta, na tela Contrato do jogador: traz para o seu clube ou manda para outro, sem negociar.
// O que se grava na memoria esta em Transferencia.cs. Pede confirmacao, porque mexe em dois clubes de uma vez.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private static readonly string ClubeDoContrato = "ContractClub" + Bindings.Separator + "UniqueId";

        // Lido quando o editor abre. Depois disso as telas podem estar em outro clube. 0 se o usuario nao tem clube.
        private uint meuClube;
        private bool escolhendoDestino;
        // O destino que espera a confirmacao, e para qual jogador ele vale. 0 se nao ha nenhum.
        private uint destinoUid;
        private string destinoNome;
        private Jogador transferindo;
        // Por jogador transferido desde que o jogo abriu: o clube de antes. Enquanto o dia nao passa, e o que o jogo ainda responde.
        private readonly Dictionary<uint, uint> clubeDeAntes = Guardado.ClubeDeAntes;

        private bool EscolhendoDestino() { return escolhendoDestino && atual != null && atual == transferindo && tela == 5 && !noClube && !naAnalise && !naComissao; }

        private void ZerarTransferencia()
        {
            escolhendoDestino = false;
            destinoUid = 0;
            transferindo = null;
        }

        private void PrepararDestino(uint uid, string nome)
        {
            ZerarTransferencia();
            transferindo = atual;
            destinoUid = uid;
            destinoNome = nome;
            mensagem = "Confira e confirme a transferência.";
        }

        private void DesenharDestino()
        {
            GUI.Label(new Rect(500, 150, 660, 24), "Para onde vai " + (atual.Nome ?? "o jogador") + "?");
            if (Botao(500, 184, 120, "Cancelar")) { ZerarTransferencia(); LimparBusca(); Filtrar(); mensagem = Dica(); return; }
            Nomeado c = DesenharListaDeClubes();
            if (c == null) return;
            LimparBusca();
            Filtrar();
            PrepararDestino(c.Uid, c.Nome);
        }

        // Na tela Contrato, abaixo do salario e do fim.
        private void DesenharTransferencia(float y)
        {
            if (memoria == null || !memoria.TemTransferencia) return;
            GUI.Label(new Rect(340, y, 400, 24), "TRANSFERÊNCIA DIRETA");
            if (atual.Bloqueio != null) return; // o motivo ja aparece em cima
            uint clube;
            string motivo = memoria.PodeTransferir(atual.Uid, atual.Onde, out clube) ?? ClubeNaoBate(clube);
            if (motivo != null) { GUI.Label(new Rect(340, y + 32, 820, 40), "Não dá para transferir: " + motivo + "."); return; }
            if (destinoUid != 0 && transferindo == atual)
            {
                GUI.color = Color.yellow;
                GUI.Label(new Rect(340, y + 32, 820, 24), (atual.Nome ?? "Este jogador") + " vai para: " + destinoNome);
                GUI.color = Color.white;
                if (Botao(340, y + 64, 220, "Confirmar transferência")) { Transferir(atual, destinoUid, destinoNome); return; }
                if (Botao(570, y + 64, 120, "Cancelar")) { ZerarTransferencia(); mensagem = Dica(); }
                return;
            }
            GUI.Label(new Rect(340, y + 32, 820, 40), "Vai na hora, sem negociar e sem pagar. O salário e o fim do contrato continuam os mesmos.");
            float x = 340;
            if (meuClube != 0 && meuClube != clube)
            {
                if (Botao(x, y + 76, 220, "Trazer para o meu clube")) { PrepararDestino(meuClube, "o seu clube"); return; }
                x += 230;
            }
            if (Botao(x, y + 76, 220, "Mandar para outro clube"))
            {
                transferindo = atual;
                escolhendoDestino = true;
                AbrirListaDeClubes();
                return;
            }
            uint antes;
            if (clubeDeAntes.TryGetValue(atual.Uid, out antes) && antes != clube && Botao(x + 230, y + 76, 220, "Voltar ao clube de antes"))
                PrepararDestino(antes, "o clube de antes");
        }

        // O clube na memoria tem de ser o que o jogo diz; ou, se nos o transferimos e o dia nao passou, o de antes.
        private string ClubeNaoBate(uint clube)
        {
            long n;
            if (!Ligacao.Numero(dados, atual.Caminho, ClubeDoContrato, out n))
                return Time.realtimeSinceStartup - atual.PedidoEm > 5f ? "o jogo não informou o clube dele" : "conferindo com o jogo";
            uint antes;
            return n == clube || (clubeDeAntes.TryGetValue(atual.Uid, out antes) && n == antes) ? null : "o clube na memória não é o que o jogo mostra";
        }

        [HideFromIl2Cpp]
        private void Transferir(Jogador j, uint destino, string nome)
        {
            if (j.Bloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não transferi: " + ocupado + "."; return; }
            if (!TemCopia(delegate { Transferir(j, destino, nome); })) return;
            uint antes;
            string erro = memoria.PodeTransferir(j.Uid, j.Onde, out antes) ?? memoria.Transferir(j.Uid, j.Onde, destino, memoria.OndeClube(destino));
            ZerarTransferencia();
            if (erro != null)
            {
                mensagem = "Não transferi: " + erro + ".";
                Plugin.Registro.LogWarning("Transferencia UID " + j.Uid + ": " + erro);
                return;
            }
            // Se o jogo ainda responde o clube de antes da primeira troca do dia, e esse que vale.
            long n;
            clubeDeAntes[j.Uid] = Ligacao.Numero(dados, j.Caminho, ClubeDoContrato, out n) && n != destino ? (uint)n : antes;
            j.Clube = nome;
            string registro = "Transferido " + (j.Nome ?? "?") + " UID " + j.Uid + ": clube " + antes + ">" + destino;
            Plugin.Registro.LogInfo(registro);
            string pasta = Path.Combine(Paths.BepInExRootPath, "editoringame");
            Directory.CreateDirectory(pasta);
            File.AppendAllText(Path.Combine(pasta, "edicoes.log"), System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + registro + Environment.NewLine);
            mensagem = "Transferido. Passe o dia para o jogo mostrar tudo e salve para manter.";
        }
    }
}
