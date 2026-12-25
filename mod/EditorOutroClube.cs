// Escolher outro clube nas abas Clube e Comissao. As telas sao as mesmas; muda so de qual clube elas falam.
// Os clubes vem da memoria e o nome de cada um, do jogo: sao cerca de 1.300, pedidos uma vez e guardados.
using System;
using System.Collections.Generic;
using System.Globalization;
using FM.UI;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private const int ClubesNaTela = 16;
        private static readonly string PaisDoClube = "DisplayNation" + Bindings.Separator + "Name";
        private static readonly string[] PedidosDoNome = { "Name", "Reputation", PaisDoClube };

        private class ClubePedido { public uint Uid; public int Indice; public string Caminho; public Bindings.Key Raiz; public bool Ligado; }

        private int clubeIndice = -1; // -1: o clube do usuario
        private bool escolhendoClube;
        private int clubesAbertos, cursorDosClubes;
        private float clubesDesde;
        private string caminhoAlheio, clubeBuscado = "";
        private Bindings.Key raizAlheia;
        private List<ClubePedido> clubesPedidos;
        private List<Nomeado> nomesDosClubes;
        private List<Nomeado> clubesAchados = new List<Nomeado>();

        /// De onde saem o time, o estadio e a comissao: do jogo, se for o clube do usuario, ou do clube escolhido.
        private string RaizDoTime() { return clubeIndice < 0 ? caminhoDoJogo : caminhoAlheio; }

        private string NoTime(string s) { return (clubeIndice < 0 ? OTime : "MainTeam") + Bindings.Separator + s; }

        private string QueClube() { return clubeIndice < 0 ? "seu clube" : "clube escolhido"; }

        private bool ProcurandoClube() { return (escolhendoClube && (noClube || naComissao)) || EscolhendoDestino(); }

        private void TrocarDeClube(int indice)
        {
            escolhendoClube = false;
            if (indice != clubeIndice && dados != null && caminhoDoJogo != null)
            {
                // Uma gravacao que ainda espera a copia do save era do clube anterior.
                if (copia != null) copia.Depois = null;
                SoltarComissao();
                ZerarComissao();
                DesligarEstadio();
                DesligarClube();
                clubeIndice = indice;
                LigarClube();
                LigarEstadio();
                if (naComissao) AbrirComissao();
            }
            mensagem = Dica();
        }

        // Pede os nomes aos poucos, colhe e solta. Ordena pela reputacao, que faz aqui o papel do CA na busca de jogador.
        private void PassoClubes()
        {
            if (!ProcurandoClube() || memoria == null || !memoria.Terminou || dados == null) return;
            if (nomesDosClubes == null)
            {
                if (clubesPedidos == null)
                {
                    clubesPedidos = new List<ClubePedido>();
                    foreach (KeyValuePair<uint, int> c in memoria.IndicesDosClubes()) clubesPedidos.Add(new ClubePedido { Uid = c.Key, Indice = c.Value });
                    cursorDosClubes = 0;
                }
                if (cursorDosClubes < clubesPedidos.Count)
                {
                    for (int n = 0; n < 40 && cursorDosClubes < clubesPedidos.Count; n++, cursorDosClubes++)
                    {
                        ClubePedido c = clubesPedidos[cursorDosClubes];
                        c.Caminho = "editoringame_n" + sessao.ToString(CultureInfo.InvariantCulture) + "_" + cursorDosClubes.ToString(CultureInfo.InvariantCulture);
                        c.Raiz = Ligacao.Pendurar(dados, c.Caminho, new ClubReference(c.Indice));
                        c.Ligado = true;
                        foreach (string s in PedidosDoNome) Ligacao.Ligar(dados, this, c.Caminho, s);
                    }
                    clubesDesde = Time.realtimeSinceStartup;
                    return;
                }
                if (Time.realtimeSinceStartup - clubesDesde < 1f) return;
                var nomes = new List<Nomeado>();
                foreach (ClubePedido c in clubesPedidos)
                {
                    string nome = Ligacao.Texto(dados, c.Caminho, "Name"), pais = Ligacao.Texto(dados, c.Caminho, PaisDoClube);
                    long reputacao;
                    if (string.IsNullOrEmpty(nome)) continue;
                    nome = Ligacao.Limpar(nome);
                    Ligacao.Numero(dados, c.Caminho, "Reputation", out reputacao);
                    nomes.Add(new Nomeado { Uid = c.Uid, Indice = c.Indice, CA = (int)reputacao, Nome = nome + (string.IsNullOrEmpty(pais) ? "" : ", " + Ligacao.Limpar(pais)), Chave = Busca.Chave(nome, "") });
                }
                SoltarClubes();
                nomesDosClubes = nomes;
                clubeBuscado = null;
                Plugin.Registro.LogInfo("Clubes com nome: " + nomes.Count + " de " + memoria.QuantosClubes);
            }
            if (teclas == clubeBuscado) return;
            clubeBuscado = teclas;
            clubesAchados = Busca.Procurar(nomesDosClubes, teclas, ClubesNaTela);
            mensagem = Busca.Simples(teclas).Length < Busca.MinimoDeLetras ? "Digite pelo menos 3 letras do nome do clube." :
                clubesAchados.Count == 0 ? "Nenhum clube com esse nome." : "Escolha o clube.";
        }

        private void SoltarClubes()
        {
            if (clubesPedidos == null) return;
            foreach (ClubePedido c in clubesPedidos)
            {
                if (!c.Ligado) continue;
                foreach (string s in PedidosDoNome) Ligacao.Desligar(dados, c.Caminho, s);
                dados.Remove(ref c.Raiz);
            }
            clubesPedidos = null;
        }

        private void ZerarClubes()
        {
            clubesPedidos = null;
            nomesDosClubes = null;
            clubesAchados.Clear();
            escolhendoClube = false;
            ZerarTransferencia();
            clubeIndice = -1;
        }

        // Os dois botoes de baixo, nas abas Clube e Comissao. True se a tela agora e a da busca.
        private bool DesenharEscolhaDeClube()
        {
            GUI.color = clubeIndice < 0 && !escolhendoClube ? Color.yellow : Color.white;
            if (Botao(80, 655, 112, "Meu clube")) TrocarDeClube(-1);
            GUI.color = clubeIndice >= 0 || escolhendoClube ? Color.yellow : Color.white;
            if (Botao(198, 655, 112, "Outro clube"))
            {
                escolhendoClube = true;
                AbrirListaDeClubes();
            }
            GUI.color = Color.white;
            if (!escolhendoClube) return false;
            Nomeado c = DesenharListaDeClubes();
            if (c != null) TrocarDeClube(c.Indice);
            return true;
        }

        private void AbrirListaDeClubes()
        {
            LimparBusca();
            Filtrar();
            clubeBuscado = null;
            clubesAchados.Clear();
            mensagem = "Lendo os clubes...";
        }

        // A caixa de busca e os achados. Devolve o clube clicado, ou null.
        [HideFromIl2Cpp]
        private Nomeado DesenharListaDeClubes()
        {
            Nomeado escolhido = null;
            bool pisca = (int)(Time.realtimeSinceStartup * 2) % 2 == 0;
            GUI.Box(new Rect(80, 110, 400, 24), "");
            GUI.color = teclas == "" ? new Color(0.72f, 0.72f, 0.72f) : Color.yellow;
            GUI.Label(new Rect(88, 111, 385, 24), nomesDosClubes == null ? "Lendo os clubes..." : teclas == "" ? "Digite o nome do clube" + (pisca ? " |" : "") : teclas + (pisca ? "|" : ""));
            GUI.color = Color.white;
            for (int i = 0; i < clubesAchados.Count; i++)
                if (Botao(80, 144 + i * 30, 400, clubesAchados[i].Nome)) { escolhido = clubesAchados[i]; break; }
            GUI.Label(new Rect(500, 111, 660, 60), "Aparecem os clubes que têm finanças próprias neste save. Os de ligas que o jogo não carregou podem faltar.");
            return escolhido;
        }
    }
}
