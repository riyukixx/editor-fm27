// A tela Contrato do jogador: salario e ano em que o contrato acaba.
// O salario na memoria e por semana e em libras; a tela mostra por mes, na moeda escolhida no FM.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private static readonly string SalarioNoJogo = "ContextContractWeeklyWage" + SI.Bindable.Bindings.Separator + "PropertyValue";
        private static readonly string FimNoJogo = "FullContract" + SI.Bindable.Bindings.Separator + "EndDate";
        private const string DataDeHoje = "CurrentGameDate";
        private const int FolgaDoFim = 30;
        private static readonly int[] PassosDoSalario = { -50000, -5000, 5000, 50000, 500000 };

        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDoContrato = Guardado.Contrato;

        // So libera se o salario e a data do fim na memoria forem os que o jogo responde.
        [HideFromIl2Cpp]
        private void ConferirContrato(Jogador j)
        {
            if (j.BloqueioContrato == null) return;
            if (memoria.Mapa.Contrato.Count == 0) { j.BloqueioContrato = "Falta o mapa do contrato para esta versão do FM."; return; }
            bool tempo = Time.realtimeSinceStartup - j.PedidoEm > 5f;
            long salario;
            int ano, dia;
            if (!Ligacao.Numero(dados, j.Caminho, SalarioNoJogo, out salario) || !DataDoJogo(Ligacao.Texto(dados, j.Caminho, FimNoJogo), out ano, out dia))
            {
                if (tempo) j.BloqueioContrato = "O jogo não informou o contrato deste jogador. Sem conferência, não edito.";
                return;
            }
            j.Contrato = memoria.LerContrato(j.Uid, j.Onde);
            if (j.Contrato == null) { j.BloqueioContrato = "Contrato não encontrado na memória."; return; }
            Dictionary<string, int> antes = Originais(originaisDoContrato, j.Uid, j.Contrato);
            int velho, diaAntes;
            if (!antes.TryGetValue("FimDia", out diaAntes)) diaAntes = j.Contrato["FimDia"];
            bool bate = salario == j.Contrato["Salario"] || (antes.TryGetValue("Salario", out velho) && salario == velho);
            bool fim = (dia == j.Contrato["FimDia"] && ano == j.Contrato["FimAno"]) || (antes.TryGetValue("FimAno", out velho) && ano == velho && dia == diaAntes);
            // De quem voce nao observou o jogo so responde uma estimativa do salario.
            j.BloqueioContrato = bate && fim ? null : fim ? "O jogo só sabe o salário dele por alto, porque você não o observou. Sem conferir, não edito." : "O contrato na memória não bate com o jogo. Edição bloqueada.";
        }

        // O jogo responde a data num numero so: ano a partir do bit 17, dia do ano a partir do bit 8.
        private static bool DataDoJogo(string texto, out int ano, out int dia)
        {
            ano = dia = 0;
            uint n;
            Match m = Regex.Match(texto ?? "", "Data1 = (\\d+)");
            if (!m.Success || !uint.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
            ano = (int)(n >> 17);
            dia = (int)(n >> 8 & 0x1FF);
            return ano > 1900 && dia >= 1 && dia <= 366;
        }

        [HideFromIl2Cpp]
        private void AplicarContrato(Jogador j, Dictionary<string, int> alvo)
        {
            if (j.BloqueioContrato != null || j.Bloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(j.Contrato, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarContrato(j, alvo); })) return;
            string erro = memoria.GravarContrato(j.Uid, j.Onde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Contrato UID " + j.Uid + ": " + erro);
                return;
            }
            Registrar(originaisDoContrato, j.Uid, "contrato de " + (j.Nome ?? "?"), mudancas);
            j.Contrato = memoria.LerContrato(j.Uid, j.Onde);
            j.NovosDoContrato.Clear();
            if (j.Contrato == null) j.BloqueioContrato = "Contrato não encontrado na memória.";
            mensagem = "Gravado. O contrato muda na tela depois que você passar o dia. Salve o jogo para manter.";
        }

        // ---------- desenho ----------

        // Esta tela tem os proprios botoes de gravar: o contrato fica em outro objeto da memoria.
        private void DesenharContrato()
        {
            DesenharTransferencia(410);
            if (atual.Contrato != null)
            {
                bool pode = atual.BloqueioContrato == null && atual.Bloqueio == null;
                int salario = DoContrato("Salario"), ano = DoContrato("FimAno");
                GUI.color = atual.NovosDoContrato.ContainsKey("Salario") ? Color.yellow : Color.white;
                GUI.Label(new Rect(340, 190, 160, 24), "Salário por mês");
                GUI.Label(new Rect(500, 190, 130, 24), EmDinheiro(salario * SemanasPorMes));
                GUI.color = Color.white;
                for (int k = 0; pode && k < PassosDoSalario.Length; k++)
                    if (Botao(630 + k * 98, 190, 90, NomeDoPasso(PassosDoSalario[k])))
                        GuardarContrato("Salario", (int)Math.Round(salario + PassosDoSalario[k] / cambio / SemanasPorMes), PassosDoSalario[k] > 0);
                var fim = new System.DateTime(ano, 1, 1).AddDays(DoContrato("FimDia") - 1);
                GUI.color = atual.NovosDoContrato.ContainsKey("FimAno") ? Color.yellow : Color.white;
                GUI.Label(new Rect(340, 234, 160, 24), "Contrato até");
                GUI.Label(new Rect(500, 234, 130, 24), fim.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture));
                GUI.color = Color.white;
                if (pode && Botao(630, 234, 90, "-1 ano")) MudarFim(ano, -1);
                if (pode && Botao(728, 234, 90, "+1 ano")) MudarFim(ano, 1);
            }
            string aviso = atual.Bloqueio ?? atual.BloqueioContrato;
            if (aviso != null) { GUI.Label(new Rect(340, 290, 820, 40), aviso); return; }
            GUI.Label(new Rect(340, 290, 820, 40), "Muda o contrato direto, sem negociar. As cláusulas e os bônus ficam como estão.");
            if (Botao(340, 340, 180, "Gravar contrato")) AplicarContrato(atual, new Dictionary<string, int>(atual.NovosDoContrato));
            if (Botao(530, 340, 180, "Descartar mudanças")) atual.NovosDoContrato.Clear();
            if (atual.Contrato == null) return;
            Dictionary<string, int> volta = Originais(originaisDoContrato, atual.Uid, atual.Contrato);
            if (volta.Count > 0 && Botao(720, 340, 220, "Voltar ao original")) AplicarContrato(atual, volta);
        }

        // Muda o ano e mantem o dia do calendario. O fim nao pode ficar no passado nem perto dele: o jogador sairia do clube.
        private void MudarFim(int ano, int passo)
        {
            int dia = Memoria.DiaEmOutroAno(DoContrato("FimDia"), ano, ano + passo), hojeAno, hojeDia;
            if (passo < 0)
            {
                if (!DataDoJogo(Ligacao.Texto(dados, caminhoDoJogo, DataDeHoje), out hojeAno, out hojeDia)) { mensagem = "O jogo não informou a data de hoje. Não dá para encurtar o contrato."; return; }
                if (new System.DateTime(ano + passo, 1, 1).AddDays(dia - 1) < new System.DateTime(hojeAno, 1, 1).AddDays(hojeDia - 1 + FolgaDoFim))
                {
                    mensagem = "O contrato não pode acabar no passado nem nos próximos " + FolgaDoFim + " dias.";
                    return;
                }
            }
            GuardarContrato("FimAno", ano + passo, passo > 0);
            if (DoContrato("FimAno") == ano + passo) GuardarDia(dia);
        }

        private void GuardarDia(int dia)
        {
            if (dia == atual.Contrato["FimDia"]) atual.NovosDoContrato.Remove("FimDia");
            else atual.NovosDoContrato["FimDia"] = dia;
        }

        private int DoContrato(string campo)
        {
            int v;
            return atual.NovosDoContrato.TryGetValue(campo, out v) ? v : atual.Contrato[campo];
        }

        // Quem ja esta alem do limite nao e puxado para ele.
        private void GuardarContrato(string campo, int valor, bool subindo)
        {
            int agora = DoContrato(campo), novo = Math.Max(Memoria.PisoDoContrato(campo, atual.Contrato), Math.Min(Memoria.TetoDoContrato(campo, atual.Contrato), valor));
            if (subindo ? novo < agora : novo > agora) return;
            if (novo == atual.Contrato[campo]) atual.NovosDoContrato.Remove(campo);
            else atual.NovosDoContrato[campo] = novo;
        }
    }
}
