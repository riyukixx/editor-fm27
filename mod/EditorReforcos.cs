// A tela Reforcos, na aba Jogadores: filtros a esquerda, tabela a direita. So le. A conta esta em Reforcos.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private const int ReforcosPorPagina = 15, MaxReforcos = 300;
        private static readonly string[] Prazos = { "Qualquer", "Até 6 meses", "Até 1 ano", "Sem clube" };

        private bool nosReforcos, refazerReforcos, reforcosComElenco;
        private int paginaReforcos, totalReforcos;
        private DateTime hojeDosReforcos;
        // Fica como o usuario deixou ate ele fechar o jogo.
        private FiltroDeReforcos filtro = new FiltroDeReforcos();
        private List<Nomeado> reforcos;

        private void AbrirReforcos()
        {
            nosReforcos = true;
            verTodos = false;
            refazerReforcos |= reforcos == null;
            Filtrar();
            mensagem = Dica();
        }

        private void ZerarReforcos()
        {
            nosReforcos = false;
            reforcos = null;
            paginaReforcos = 0;
        }

        private void PassoReforcos()
        {
            if (!nosReforcos || noClube || naAnalise || naComissao || memoria == null || !memoria.Terminou) return;
            memoria.IniciarNomes();
            if (memoria.Nomes == null || (!refazerReforcos && reforcosComElenco == elencoLido)) return;
            int ano, dia;
            if (!DataDoJogo(Ligacao.Texto(dados, caminhoDoJogo, DataDeHoje), out ano, out dia)) return;
            hojeDosReforcos = new DateTime(ano, 1, 1).AddDays(dia - 1);
            var meus = new HashSet<int>();
            foreach (Jogador j in todos) if (j.DoElenco) meus.Add(j.Indice);
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            reforcos = Reforcos.Procurar(memoria.Nomes, filtro, hojeDosReforcos, meus, MaxReforcos, out totalReforcos);
            Plugin.Registro.LogInfo("Reforcos: posicoes " + filtro.Posicoes + ", idade " + filtro.IdadeDe + "-" + filtro.IdadeAte + ", CA " + filtro.CA + ", PA " + filtro.PA + ", contrato " + filtro.Prazo +
                ": " + totalReforcos + " de " + memoria.Nomes.Count + " em " + relogio.ElapsedMilliseconds + " ms (leitura " + memoria.MsDosNomes + " ms)");
            refazerReforcos = false;
            reforcosComElenco = elencoLido;
            paginaReforcos = 0;
            PedirPagina();
        }

        // O clube so o jogo sabe dizer. Pede so de quem aparece na pagina.
        private void PedirPagina()
        {
            for (int i = paginaReforcos * ReforcosPorPagina; i < Math.Min(reforcos.Count, (paginaReforcos + 1) * ReforcosPorPagina); i++)
                if (indices.Add(reforcos[i].Indice)) Adicionar(reforcos[i].Indice, false);
        }

        [HideFromIl2Cpp]
        private Jogador Pedido(Nomeado n)
        {
            foreach (Jogador j in todos) if (j.Indice == n.Indice) return j;
            return null;
        }

        // A ficha abre na tela da busca, com os outros da mesma pagina na lista ao lado.
        [HideFromIl2Cpp]
        private void AbrirFichaDoReforco(Nomeado n)
        {
            Jogador j = Pedido(n);
            if (j == null || j.Onde == 0 || j.Uid != n.Uid) { mensagem = "O jogo ainda não respondeu sobre " + n.Nome + ". Tente de novo."; return; }
            nosReforcos = false;
            verTodos = true;
            LimparBusca();
            achadosNaBusca = new List<int>();
            for (int i = paginaReforcos * ReforcosPorPagina; i < Math.Min(reforcos.Count, (paginaReforcos + 1) * ReforcosPorPagina); i++) achadosNaBusca.Add(reforcos[i].Indice);
            pagina = 0;
            Filtrar();
            Clicar(j);
            if (!comparando) mensagem = "Para voltar à lista, clique em Reforços.";
        }

        // ---------- desenho ----------

        // Os tres botoes de baixo da aba Jogadores.
        private void DesenharModos()
        {
            GUI.color = verTodos || nosReforcos ? Color.white : Color.yellow;
            if (Botao(80, 655, 72, "Elenco") && elencoLido) { nosReforcos = verTodos = false; pagina = 0; Filtrar(); mensagem = Dica(); }
            GUI.color = verTodos && !nosReforcos ? Color.yellow : Color.white;
            if (Botao(159, 655, 72, "Buscar")) { nosReforcos = false; verTodos = true; pagina = 0; LimparBusca(); Filtrar(); mensagem = Dica(); }
            GUI.color = nosReforcos ? Color.yellow : Color.white;
            if (Botao(238, 655, 72, "Reforços")) AbrirReforcos();
            GUI.color = Color.white;
        }

        private void DesenharReforcos()
        {
            DesenharFiltros();
            if (reforcos == null) { GUI.Label(new Rect(340, 144, 600, 24), "Lendo os jogadores do save..."); return; }
            GUI.Label(new Rect(340, 104, 120, 24), "JOGADOR");
            Ordem(570, 56, "Idade", OrdemDosReforcos.Idade);
            GUI.Label(new Rect(640, 104, 130, 24), "POSIÇÕES");
            Ordem(780, 40, "CA", OrdemDosReforcos.CA);
            Ordem(824, 40, "PA", OrdemDosReforcos.PA);
            Ordem(876, 76, "Contrato", OrdemDosReforcos.Contrato);
            GUI.Label(new Rect(966, 104, 200, 24), "CLUBE");
            int paginas = Math.Max(1, (reforcos.Count + ReforcosPorPagina - 1) / ReforcosPorPagina);
            for (int i = 0; i < ReforcosPorPagina && paginaReforcos * ReforcosPorPagina + i < reforcos.Count; i++)
            {
                Nomeado n = reforcos[paginaReforcos * ReforcosPorPagina + i];
                float y = 136 + i * 30;
                if (Botao(340, y, 222, Cortar(n.Nome, 30))) { AbrirFichaDoReforco(n); return; }
                GUI.Label(new Rect(586, y, 40, 24), Reforcos.Idade(n, hojeDosReforcos).ToString(CultureInfo.InvariantCulture));
                GUI.Label(new Rect(640, y, 136, 24), Reforcos.Posicoes(n, 3));
                GUI.Label(new Rect(788, y, 40, 24), n.CA.ToString(CultureInfo.InvariantCulture));
                GUI.Label(new Rect(832, y, 40, 24), n.PA.ToString(CultureInfo.InvariantCulture));
                GUI.Label(new Rect(880, y, 80, 24), Reforcos.Contrato(n));
                Jogador j = Pedido(n);
                GUI.Label(new Rect(966, y, 206, 24), n.FimAno == Reforcos.SemContrato ? "-" : j == null || j.Clube == null ? "..." : Cortar(j.Clube, 28));
            }
            if (paginas > 1)
            {
                if (Botao(340, 600, 60, "<") && paginaReforcos > 0) { paginaReforcos--; PedirPagina(); }
                GUI.Label(new Rect(425, 600, 80, 24), (paginaReforcos + 1) + " de " + paginas);
                if (Botao(510, 600, 60, ">") && paginaReforcos < paginas - 1) { paginaReforcos++; PedirPagina(); }
            }
            GUI.Label(new Rect(590, 600, 580, 24), totalReforcos == 0 ? "Ninguém com esses filtros. Afrouxe algum." :
                totalReforcos.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".") + (totalReforcos == 1 ? " jogador serve." : " jogadores servem.") +
                (totalReforcos > MaxReforcos ? " Aqui estão os " + MaxReforcos + " primeiros." : ""));
            GUI.Label(new Rect(340, 640, 830, 60), (comparando ? "Clique no nome para pôr na comparação e no" : "Clique no nome para abrir a ficha e no") + " título da coluna para ordenar. O seu elenco não entra na lista. Os números são os de quando você abriu o editor.");
        }

        [HideFromIl2Cpp]
        private void Ordem(float x, float largura, string texto, OrdemDosReforcos ordem)
        {
            GUI.color = filtro.Ordem == ordem ? Color.yellow : Color.white;
            if (Botao(x, 104, largura, texto) && filtro.Ordem != ordem) { filtro.Ordem = ordem; refazerReforcos = true; }
            GUI.color = Color.white;
        }

        private void DesenharFiltros()
        {
            GUI.Label(new Rect(80, 104, 230, 24), "POSIÇÃO");
            GUI.color = filtro.Posicoes == 0 ? Color.yellow : Color.white;
            if (Botao(198, 104, 112, "Todas") && filtro.Posicoes != 0) { filtro.Posicoes = 0; refazerReforcos = true; }
            for (int i = 0; i < Busca.Posicoes.GetLength(0); i++)
            {
                GUI.color = (filtro.Posicoes >> i & 1) == 1 ? Color.yellow : Color.white;
                if (Botao(80 + i % 2 * 118, 132 + i / 2 * 28, 112, Busca.Posicoes[i, 2])) { filtro.Posicoes ^= 1 << i; refazerReforcos = true; }
            }
            GUI.color = Color.white;
            int v = filtro.IdadeDe;
            if (Numero(340, "Idade de", 5, ref v)) filtro.MudarIdade(false, v);
            v = filtro.IdadeAte;
            if (Numero(370, "Idade até", 5, ref v)) filtro.MudarIdade(true, v);
            v = filtro.CA;
            if (Numero(400, "CA mínimo", 10, ref v)) filtro.CA = Math.Max(0, Math.Min(FiltroDeReforcos.Teto, v));
            v = filtro.PA;
            if (Numero(430, "PA mínimo", 10, ref v)) filtro.PA = Math.Max(0, Math.Min(FiltroDeReforcos.Teto, v));
            GUI.Label(new Rect(80, 464, 230, 24), "CONTRATO ACABA EM");
            for (int i = 0; i < Prazos.Length; i++)
            {
                GUI.color = (int)filtro.Prazo == i ? Color.yellow : Color.white;
                if (Botao(80 + i % 2 * 118, 490 + i / 2 * 28, 112, Prazos[i]) && (int)filtro.Prazo != i) { filtro.Prazo = (PrazoDoContrato)i; refazerReforcos = true; }
            }
            GUI.color = Color.white;
            if (Botao(80, 560, 230, "Limpar filtros")) { filtro = new FiltroDeReforcos { Ordem = filtro.Ordem }; refazerReforcos = true; }
        }

        // Uma linha com -passo, -1, o valor, +1 e +passo. True se mudou.
        [HideFromIl2Cpp]
        private bool Numero(float y, string nome, int passo, ref int valor)
        {
            GUI.Label(new Rect(80, y, 74, 24), nome);
            GUI.Label(new Rect(222, y, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
            int muda = 0;
            if (Botao(156, y, 34, "-" + passo)) muda = -passo;
            if (Botao(193, y, 26, "-1")) muda = -1;
            if (Botao(250, y, 26, "+1")) muda = 1;
            if (Botao(279, y, 34, "+" + passo)) muda = passo;
            if (muda == 0) return false;
            valor += muda;
            refazerReforcos = true;
            return true;
        }

        private static string Cortar(string t, int maximo) { return t.Length > maximo ? t.Substring(0, maximo - 1).TrimEnd() + "\u2026" : t; }
    }
}
