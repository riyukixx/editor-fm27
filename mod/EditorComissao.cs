// A aba Comissao: treinadores, olheiros, medicos e o resto de quem trabalha no clube do usuario.
// O lugar na memoria vem do mapa-comissao.json, escrito por _tools\mapear_comissao.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using FM.UI;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    internal class Membro
    {
        public int Indice;
        public string Caminho, Nome, Cargo, Bloqueio;
        public Bindings.Key Raiz;
        public uint Uid;
        public ulong Onde;
        public bool Pedido;
        public float PedidoEm;
        public Dictionary<string, int> NaMemoria;
        public readonly Dictionary<string, int> Novos = new Dictionary<string, int>();
    }

    public partial class Editor
    {
        private const string Comissao = "StaffAllList";
        private static readonly string CargoNoJogo = "PrimaryClubJobRecord" + Bindings.Separator + "JobString";
        // Nome no mapa e no jogo (mais "Attribute"), nome na tela. Uma coluna por grupo.
        private static readonly string[] TitulosDaComissao = Rotulos.TitulosDaComissao;
        private static readonly string[][,] DaComissao = Rotulos.DaComissao;
        private const int MinConferidosNaComissao = 15;

        private bool naComissao, comissaoLigada, comissaoLida;
        private int paginaDaComissao, comissoesAbertas;
        private float comissaoDesde;
        private Membro membro;
        private readonly List<Membro> comissao = new List<Membro>();
        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originaisDaComissao = Guardado.Comissao;
        // O que ja foi trocado em cada atributo: o jogo segue mostrando o valor velho ate o dia passar.
        private readonly Dictionary<string, HashSet<int>> velhosDaComissao = Guardado.VelhosDaComissao;

        private void AbrirComissao()
        {
            naComissao = true;
            noClube = naAnalise = false;
            mensagem = Dica();
            if (comissaoLigada || dados == null || caminhoDoJogo == null) return;
            comissaoLigada = true;
            comissaoDesde = Time.realtimeSinceStartup;
            comissoesAbertas++;
            Ligacao.Ligar(dados, this, RaizDoTime(), NoTime(Comissao));
        }

        private void SoltarComissao()
        {
            if (!comissaoLigada) return;
            Ligacao.Desligar(dados, RaizDoTime(), NoTime(Comissao));
            foreach (Membro m in comissao)
            {
                foreach (string s in PedidosDoMembro()) Ligacao.Desligar(dados, m.Caminho, s);
                if (m.Pedido) foreach (string s in AtributosDoMembro()) Ligacao.Desligar(dados, m.Caminho, s);
                dados.Remove(ref m.Raiz);
            }
        }

        private void ZerarComissao()
        {
            comissao.Clear();
            membro = null;
            comissaoLigada = comissaoLida = false;
            paginaDaComissao = 0;
        }

        private static IEnumerable<string> PedidosDoMembro()
        {
            foreach (string s in Ligacao.Nomes) yield return s;
            yield return "UniqueId";
            yield return CargoNoJogo;
        }

        private static IEnumerable<string> AtributosDoMembro()
        {
            foreach (string[,] g in DaComissao)
                for (int i = 0; i < g.GetLength(0); i++) yield return NoJogoDaComissao(g[i, 0]);
        }

        private static string NoJogoDaComissao(string campo) { return campo + "Attribute" + Bindings.Separator + "PropertyValue"; }

        // Chamada junto com Atualizar. A memoria ja foi procurada.
        private void AtualizarComissao()
        {
            if (!comissaoLigada || memoria.Comissao == null) return;
            if (!comissaoLida)
            {
                var itens = Ligacao.Itens(dados, RaizDoTime(), NoTime(Comissao));
                if (itens == null || itens.Count == 0) return;
                comissaoLida = true;
                for (int i = 0; i < itens.Count; i++)
                {
                    PersonReference pessoa = Ligacao.Pessoa(itens[i]);
                    if (pessoa == null) continue;
                    var m = new Membro { Indice = pessoa.Index };
                    m.Caminho = "editoringame_c" + comissoesAbertas.ToString(CultureInfo.InvariantCulture) + "_" + i.ToString(CultureInfo.InvariantCulture);
                    m.Raiz = Ligacao.Pendurar(dados, m.Caminho, new PersonReference(m.Indice));
                    foreach (string s in PedidosDoMembro()) Ligacao.Ligar(dados, this, m.Caminho, s);
                    comissao.Add(m);
                }
            }
            bool ordenar = false;
            foreach (Membro m in comissao)
            {
                long n;
                if (m.Nome == null) ordenar |= (m.Nome = Ligacao.Nome(dados, m.Caminho)) != null;
                if (m.Cargo == null)
                {
                    string cargo = Ligacao.Texto(dados, m.Caminho, CargoNoJogo);
                    if (!string.IsNullOrEmpty(cargo)) { m.Cargo = Ligacao.Limpar(cargo); ordenar = true; }
                }
                if (m.Uid == 0 && Ligacao.Numero(dados, m.Caminho, "UniqueId", out n) && n > 0 && n <= uint.MaxValue)
                {
                    m.Uid = (uint)n;
                    m.Onde = memoria.OndeComissao(m.Uid);
                    ordenar = true;
                }
            }
            if (ordenar) comissao.Sort(PorCargo);
            if (membro != null && membro.Bloqueio != null) ConferirMembro(membro);
        }

        [HideFromIl2Cpp]
        private static int PorCargo(Membro a, Membro b)
        {
            int c = string.Compare(a.Cargo ?? "\uFFFF", b.Cargo ?? "\uFFFF", StringComparison.CurrentCultureIgnoreCase);
            return c != 0 ? c : string.Compare(a.Nome ?? "\uFFFF", b.Nome ?? "\uFFFF", StringComparison.CurrentCultureIgnoreCase);
        }

        [HideFromIl2Cpp]
        private void EscolherMembro(Membro m)
        {
            membro = m;
            m.Novos.Clear();
            m.Bloqueio = "Conferindo com o jogo...";
            m.PedidoEm = Time.realtimeSinceStartup;
            m.NaMemoria = memoria.LerComissao(m.Uid, m.Onde);
            mensagem = Dica();
            if (m.Pedido) return;
            m.Pedido = true;
            foreach (string s in AtributosDoMembro()) Ligacao.Ligar(dados, this, m.Caminho, s);
        }

        // So libera se todo atributo que o jogo mostra for o da memoria, ou o de antes da nossa edicao.
        [HideFromIl2Cpp]
        private void ConferirMembro(Membro m)
        {
            if (m.NaMemoria == null) { m.Bloqueio = "O editor não acha esta pessoa na memória. O técnico que é você não pode ser editado aqui."; return; }
            int mostrados = 0, diferentes = 0, total = 0;
            foreach (string[,] g in DaComissao)
                for (int i = 0; i < g.GetLength(0); i++)
                {
                    long n;
                    total++;
                    if (!Ligacao.Numero(dados, m.Caminho, NoJogoDaComissao(g[i, 0]), out n) || n < 1) continue; // 0: o jogo nao mostra
                    mostrados++;
                    HashSet<int> velhos;
                    if (n != memoria.Comissao.Exibido(g[i, 0], m.NaMemoria[g[i, 0]]) &&
                        !(velhosDaComissao.TryGetValue(m.Uid + g[i, 0], out velhos) && velhos.Contains((int)n))) diferentes++;
                }
            if (mostrados < total && Time.realtimeSinceStartup - m.PedidoEm <= 4f) return;
            if (diferentes > 0) m.Bloqueio = diferentes + " atributos não batem com o jogo. Edição bloqueada.";
            else if (mostrados < MinConferidosNaComissao) m.Bloqueio = "O jogo não mostra os atributos de quem tem este cargo. Sem conferência, não edito.";
            else m.Bloqueio = null;
        }

        [HideFromIl2Cpp]
        private void AplicarComissao(Membro m, Dictionary<string, int> alvo)
        {
            if (m.Bloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(m.NaMemoria, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { AplicarComissao(m, alvo); })) return;
            string erro = memoria.GravarComissao(m.Uid, m.Onde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("Comissao UID " + m.Uid + ": " + erro);
                return;
            }
            foreach (Mudanca x in mudancas)
            {
                string chave = m.Uid + x.Atributo;
                if (!velhosDaComissao.ContainsKey(chave)) velhosDaComissao[chave] = new HashSet<int>();
                velhosDaComissao[chave].Add(memoria.Comissao.Exibido(x.Atributo, x.Antes));
            }
            Registrar(originaisDaComissao, m.Uid, "comissao " + (m.Nome ?? "?"), mudancas);
            m.NaMemoria = memoria.LerComissao(m.Uid, m.Onde);
            m.Novos.Clear();
            if (m.NaMemoria == null) m.Bloqueio = "O editor não acha mais esta pessoa. Feche e abra o editor.";
            mensagem = "Gravado. Aparece no jogo depois que você passar o dia. Salve o jogo para manter.";
        }

        // ---------- desenho ----------

        private void DesenharComissao()
        {
            if (memoria == null || DesenharEscolhaDeClube()) return;
            GUI.Label(new Rect(80, 684, 250, 24), clubeNome ?? "");
            if (memoria.Comissao == null) { GUI.Label(new Rect(80, 110, 700, 24), "Falta o mapa da comissão para esta versão do FM."); return; }
            if (comissao.Count == 0)
            {
                GUI.Label(new Rect(80, 110, 700, 24), Time.realtimeSinceStartup - comissaoDesde < 8f || !memoria.Terminou ? "Lendo a comissão..." : "O jogo não informou a comissão do " + QueClube() + ".");
                return;
            }
            int paginas = (comissao.Count + PorPagina - 1) / PorPagina;
            for (int i = paginaDaComissao * PorPagina; i < Math.Min(comissao.Count, (paginaDaComissao + 1) * PorPagina); i++)
            {
                Membro m = comissao[i];
                string t = (m.Nome ?? "...") + (m.Cargo == null ? "" : ", " + m.Cargo);
                GUI.color = m == membro ? Color.yellow : Color.white;
                if (Botao(80, 110 + (i % PorPagina) * 30, 230, t.Length > 34 ? t.Substring(0, 33).TrimEnd() + "\u2026" : t) && m.Uid != 0) EscolherMembro(m);
            }
            GUI.color = Color.white;
            if (paginas > 1)
            {
                if (Botao(80, 600, 60, "<") && paginaDaComissao > 0) paginaDaComissao--;
                GUI.Label(new Rect(165, 600, 80, 24), (paginaDaComissao + 1) + " de " + paginas);
                if (Botao(250, 600, 60, ">") && paginaDaComissao < paginas - 1) paginaDaComissao++;
            }
            if (membro == null) return;
            bool pode = membro.Bloqueio == null;
            GUI.Label(new Rect(340, 104, 280, 24), (membro.Nome ?? "") + "   UID " + membro.Uid);
            GUI.Label(new Rect(340, 132, 400, 24), membro.Cargo ?? "");
            if (membro.NaMemoria != null)
            {
                DesenharHabilidadeDaComissao("CA", 630, pode);
                DesenharHabilidadeDaComissao("PA", 900, pode);
                for (int g = 0; g < DaComissao.Length; g++)
                {
                    float x = 340 + g * 280;
                    GUI.Label(new Rect(x, 172, 240, 24), TitulosDaComissao[g]);
                    for (int i = 0; i < DaComissao[g].GetLength(0); i++) DesenharDaComissao(DaComissao[g][i, 0], DaComissao[g][i, 1], x, 200 + i * 32, pode);
                }
            }
            if (!pode) { GUI.Label(new Rect(340, 650, 800, 40), membro.Bloqueio); return; }
            if (Botao(340, 655, 180, "Gravar mudanças")) AplicarComissao(membro, new Dictionary<string, int>(membro.Novos));
            if (Botao(530, 655, 180, "Descartar mudanças")) membro.Novos.Clear();
            if (membro.NaMemoria == null) return;
            Dictionary<string, int> volta = Originais(originaisDaComissao, membro.Uid, membro.NaMemoria);
            if (volta.Count > 0 && Botao(720, 655, 220, "Voltar aos originais")) AplicarComissao(membro, volta);
            AvisarCADaComissao(volta);
        }

        // Compara com o de antes da primeira edicao: quem gravou so os atributos continua vendo o aviso.
        [HideFromIl2Cpp]
        private void AvisarCADaComissao(Dictionary<string, int> originais)
        {
            var antes = new Dictionary<string, int>(membro.NaMemoria);
            foreach (KeyValuePair<string, int> o in originais) antes[o.Key] = o.Value;
            var depois = new Dictionary<string, int>(membro.NaMemoria);
            foreach (KeyValuePair<string, int> o in membro.Novos) depois[o.Key] = o.Value;
            int ca = depois["CA"], pede = memoria.Comissao.PedidoDeCA(antes, depois), novo = Math.Min(pede, CAMaximo);
            if (pede <= antes["CA"] || pede <= ca) return;
            GUI.color = Color.yellow;
            GUI.Label(new Rect(340, 690, 830, 40), ca >= CAMaximo
                ? "O CA já está no máximo, 200. Com tantos pontos a mais, o jogo pode baixar os atributos nas próximas semanas."
                : "Sem subir o CA, o jogo pode baixar os atributos nas próximas semanas. Para garantir, suba o CA de " + ca + " para " + novo + ".");
            if (novo > ca && Botao(950, 655, 220, "Subir CA para " + novo)) MudarHabilidadeDaComissao("CA", novo);
            GUI.color = Color.white;
        }

        private int ValorDoMembro(string campo)
        {
            int v;
            return membro.Novos.TryGetValue(campo, out v) ? v : membro.NaMemoria[campo];
        }

        private void GuardarDoMembro(string campo, int valor)
        {
            if (valor == membro.NaMemoria[campo]) membro.Novos.Remove(campo);
            else membro.Novos[campo] = valor;
        }

        private void DesenharDaComissao(string campo, string nome, float x, float y, bool pode)
        {
            int valor = memoria.Comissao.Exibido(campo, ValorDoMembro(campo));
            GUI.color = membro.Novos.ContainsKey(campo) ? Color.yellow : Color.white;
            GUI.Label(new Rect(x, y, 142, 24), nome);
            GUI.Label(new Rect(x + 178, y, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
            GUI.color = Color.white;
            if (!pode) return;
            if (Botao(x + 144, y, 26, "-") && valor > 1) MudarDaComissao(campo, valor - 1);
            if (Botao(x + 208, y, 26, "+") && valor < 20) MudarDaComissao(campo, valor + 1);
        }

        // Voltou ao valor de antes: mantem o numero exato em vez de arredondar.
        private void MudarDaComissao(string campo, int valor)
        {
            bool igual = valor == memoria.Comissao.Exibido(campo, membro.NaMemoria[campo]);
            GuardarDoMembro(campo, igual ? membro.NaMemoria[campo] : memoria.Comissao.Bruto(campo, valor));
        }

        private void DesenharHabilidadeDaComissao(string campo, float x, bool pode)
        {
            int valor = ValorDoMembro(campo);
            GUI.color = membro.Novos.ContainsKey(campo) ? Color.yellow : Color.white;
            GUI.Label(new Rect(x, 104, 30, 24), campo);
            GUI.Label(new Rect(x + 104, 104, 36, 24), valor.ToString(CultureInfo.InvariantCulture));
            GUI.color = Color.white;
            if (!pode) return;
            if (Botao(x + 30, 104, 36, "-10")) MudarHabilidadeDaComissao(campo, valor - 10);
            if (Botao(x + 70, 104, 28, "-1")) MudarHabilidadeDaComissao(campo, valor - 1);
            if (Botao(x + 142, 104, 28, "+1")) MudarHabilidadeDaComissao(campo, valor + 1);
            if (Botao(x + 174, 104, 36, "+10")) MudarHabilidadeDaComissao(campo, valor + 10);
        }

        // Como nos jogadores: entre 1 e 200, e o PA nunca abaixo do CA.
        private void MudarHabilidadeDaComissao(string campo, int valor)
        {
            valor = Math.Max(1, Math.Min(200, valor));
            if (campo == "PA") valor = Math.Max(valor, ValorDoMembro("CA"));
            else if (valor > ValorDoMembro("PA")) GuardarDoMembro("PA", valor);
            GuardarDoMembro(campo, valor);
        }
    }
}
