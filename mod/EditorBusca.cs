// Busca de qualquer jogador do save pelo nome. A regra da procura esta em Busca.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace EditorInGame
{
    public partial class Editor
    {
        private const int MaxAchados = 45;
        private const float PausaDaDigitacao = 0.35f;
        private static readonly string ClubeDele = "ContractClub" + SI.Bindable.Bindings.Separator + "Name";

        // Campo invisivel, so para ficar com o foco: assim as letras nao caem em um campo de texto do jogo.
        private TextField campo;
        // As letras vem direto do teclado, na ordem. Enquanto isso, os atalhos de teclado do FM ficam desligados: um espaco avancaria o dia.
        private Keyboard ouvido;
        private Il2CppSystem.Action<char> aoDigitar;
        private readonly List<InputAction> atalhosDesligados = new List<InputAction>();
        private string teclas = "";
        private float apagarEm;
        private string digitado = "", buscado = "";
        private float digitadoEm;
        // Indices dos achados, na ordem da procura. Null se nao ha procura: a lista mostra quem o jogo tem na tela.
        private List<int> achadosNaBusca;

        private void PassoBusca()
        {
            bool clube = ProcurandoClube();
            if (memoria == null || !memoria.Terminou || (!clube && (!verTodos || nosReforcos || noClube || naAnalise || naComissao))) { SoltarCampo(); return; }
            if (clube) { PrenderCampo(); OuvirTeclado(); return; }
            memoria.IniciarNomes();
            PrenderCampo();
            OuvirTeclado();
            if (teclas != digitado) { digitado = teclas; digitadoEm = Time.realtimeSinceStartup; }
            if (digitado == buscado || memoria.Nomes == null || Time.realtimeSinceStartup - digitadoEm < PausaDaDigitacao) return;
            buscado = digitado;
            pagina = 0;
            if (Busca.Simples(buscado).Length < Busca.MinimoDeLetras) { achadosNaBusca = null; Filtrar(); mensagem = Dica(); return; }
            achadosNaBusca = new List<int>();
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            List<Nomeado> encontrados = Busca.Procurar(memoria.Nomes, buscado, MaxAchados);
            Plugin.Registro.LogInfo("Busca: " + memoria.Nomes.Count + " nomes lidos em " + memoria.MsDosNomes + " ms, procura em " + relogio.ElapsedMilliseconds + " ms");
            foreach (Nomeado n in encontrados)
            {
                achadosNaBusca.Add(n.Indice);
                if (indices.Add(n.Indice)) Adicionar(n.Indice, false);
            }
            int quantos = achadosNaBusca.Count;
            mensagem = quantos == 0 ? "Nenhum jogador com esse nome." : quantos == MaxAchados ? "Muitos com esse nome. Mostrando os " + MaxAchados + " melhores." :
                quantos + (quantos == 1 ? " jogador encontrado." : " jogadores encontrados.");
            Filtrar();
        }

        // Na ordem da procura, e so quem o jogo ja confirmou com o mesmo UID da memoria.
        private void FiltrarBusca()
        {
            var por = new Dictionary<int, Jogador>();
            foreach (Jogador j in achados) por[j.Indice] = j;
            foreach (int i in achadosNaBusca)
            {
                Jogador j;
                if (por.TryGetValue(i, out j)) lista.Add(j);
            }
        }

        private void PrenderCampo()
        {
            if (campo == null)
            {
                if (barreiras.Count == 0) return;
                campo = new TextField();
                campo.name = "editoringame-busca";
                campo.selectAllOnFocus = false;
                campo.selectAllOnMouseUp = false;
                campo.maxLength = 40;
                campo.style.position = Position.Absolute;
                campo.style.left = 0f;
                campo.style.top = 0f;
                campo.style.width = 20f;
                campo.style.height = 20f;
                campo.style.opacity = 0f;
                barreiras[barreiras.Count - 1].Add(campo);
                campo.Focus();
            }
            else if (Time.frameCount % 10 == 0) campo.Focus(); // um clique na janela tira o foco
        }

        private void OuvirTeclado()
        {
            Keyboard teclado = Keyboard.current;
            if (teclado == null) return;
            if (ouvido == null)
            {
                if (aoDigitar == null) aoDigitar = new Action<char>(Digitou);
                teclado.add_onTextInput(aoDigitar);
                ouvido = teclado;
                DesligarAtalhos();
            }
            else if (Time.frameCount % 10 == 0) DesligarAtalhos(); // o jogo pode religar algum
            if (!teclado.backspaceKey.isPressed) return;
            bool agora = teclado.backspaceKey.wasPressedThisFrame;
            if (!agora && Time.realtimeSinceStartup < apagarEm) return;
            apagarEm = Time.realtimeSinceStartup + (agora ? 0.45f : 0.05f);
            if (teclas.Length > 0) teclas = teclas.Substring(0, teclas.Length - 1);
        }

        private void Digitou(char c)
        {
            if (!char.IsControl(c) && teclas.Length < 40) teclas += c;
        }

        // So as acoes que usam o teclado e nao usam o mouse.
        private void DesligarAtalhos()
        {
            var ligadas = new Il2CppSystem.Collections.Generic.List<InputAction>();
            InputSystem.ListEnabledActions(ligadas);
            for (int i = 0; i < ligadas.Count; i++)
            {
                InputAction acao = ligadas[i];
                var controles = acao.controls;
                bool teclado = false, mouse = false;
                for (int k = 0; k < controles.Count; k++)
                {
                    InputDevice d = controles[k].device;
                    if (d == null) continue;
                    if (d.TryCast<Keyboard>() != null) teclado = true;
                    else if (d.TryCast<Pointer>() != null) mouse = true;
                }
                if (!teclado || mouse) continue;
                acao.Disable();
                if (!atalhosDesligados.Exists(a => a.Pointer == acao.Pointer)) atalhosDesligados.Add(acao);
            }
        }

        // Religa exatamente o que foi desligado aqui.
        private void PararTeclado()
        {
            if (ouvido == null) return;
            try { ouvido.remove_onTextInput(aoDigitar); }
            catch (Exception e) { Plugin.Registro.LogWarning("Teclado: " + e.Message); }
            ouvido = null;
            int falhas = 0;
            foreach (InputAction a in atalhosDesligados)
            {
                try { a.Enable(); }
                catch (Exception) { falhas++; }
            }
            Plugin.Registro.LogInfo("Atalhos do jogo religados: " + (atalhosDesligados.Count - falhas) + " de " + atalhosDesligados.Count);
            atalhosDesligados.Clear();
        }

        // O botao Buscar comeca uma busca nova.
        private void LimparBusca()
        {
            teclas = digitado = buscado = "";
            achadosNaBusca = null;
        }

        private void SoltarCampo()
        {
            PararTeclado();
            if (campo == null) return;
            campo.Blur();
            campo.RemoveFromHierarchy();
            campo = null;
        }

        private void ZerarBusca()
        {
            PararTeclado();
            campo = null; // sai junto com a barreira
            teclas = digitado = buscado = "";
            achadosNaBusca = null;
        }

        private void DesenharBusca()
        {
            bool pisca = (int)(Time.realtimeSinceStartup * 2) % 2 == 0;
            string texto = memoria == null || memoria.Nomes == null ? "Lendo os nomes..." :
                digitado == "" ? "Digite um nome" + (pisca ? " |" : "") : digitado + (pisca ? "|" : "");
            GUI.Box(new Rect(80, 110, 230, 24), "");
            GUI.color = digitado == "" ? new Color(0.72f, 0.72f, 0.72f) : Color.yellow;
            GUI.Label(new Rect(88, 111, 215, 24), texto);
            GUI.color = Color.white;
        }

        // Fora do elenco o nome sozinho nao basta: mostra o clube.
        [HideFromIl2Cpp]
        private static string ComClube(Jogador j)
        {
            string t = (j.Nome ?? j.Uid.ToString(CultureInfo.InvariantCulture)) + (string.IsNullOrEmpty(j.Clube) ? "" : ", " + j.Clube);
            return t.Length > 32 ? t.Substring(0, 31).TrimEnd() + "\u2026" : t;
        }
    }
}
