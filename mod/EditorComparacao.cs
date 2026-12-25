// Comparar dois jogadores, na aba Jogadores: a lista da esquerda continua valendo e escolhe quem entra. So le. As contas estao em Duelo.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        /// Um dos dois lados: o que a memoria diz dele, e os numeros da temporada quando o jogo responder.
        private class Lado
        {
            public Jogador Quem;
            public Dictionary<string, int> Valores, Contrato;
            public int Idade;
            public Ficha Temporada;
            public string Caminho; // so enquanto os numeros estao pedidos ao jogo
            public Bindings.Key Raiz;
            public float PedidoEm, CompletoEm;
            public bool SemNumeros;
        }

        private static readonly string[] TelasDoPar = { "Resumo", "Temporada", "Atributos", "Ocultos", "Goleiro" };
        private static readonly string[] MenorMelhor = Rotulos.MenorMelhor;
        private static readonly Color[] CoresDoPar = { new Color(0.45f, 0.85f, 1f), new Color(1f, 0.68f, 0.35f) };
        private static readonly Color Apagado = new Color(0.72f, 0.72f, 0.72f);
        private const int MaisVantagens = 6;

        private bool comparando;
        private readonly Lado[] par = new Lado[2];
        private int vez, telaDoPar, pedidosDoPar;
        private string[] curtos = { "", "" };
        // As linhas de cada bloco, prontas para desenhar. Refeitas quando muda alguem ou chegam os numeros.
        private readonly Dictionary<string, List<LinhaDoDuelo>> blocos = new Dictionary<string, List<LinhaDoDuelo>>();

        // ---------- dados ----------

        private void AbrirComparacao()
        {
            comparando = true;
            nosReforcos = false;
            if (atual != null && !NoPar(atual))
            {
                TirarDoPar(0);
                TirarDoPar(1);
                vez = 0;
                PorNoPar(atual);
            }
            else
            {
                foreach (Lado l in par) if (l != null) LerLado(l); // pode ter sido editado desde a ultima vez
                Montar();
            }
            mensagem = Dica();
        }

        [HideFromIl2Cpp]
        private bool NoPar(Jogador j) { return (par[0] != null && par[0].Quem == j) || (par[1] != null && par[1].Quem == j); }

        /// O clique num nome da lista: abre a ficha, ou poe o jogador na comparacao.
        [HideFromIl2Cpp]
        private void Clicar(Jogador j)
        {
            if (!comparando) { Escolher(j); return; }
            if (NoPar(j)) { mensagem = (j.Nome ?? "Este jogador") + " já está na comparação."; return; }
            PorNoPar(j);
        }

        [HideFromIl2Cpp]
        private void PorNoPar(Jogador j)
        {
            var l = new Lado { Quem = j };
            LerLado(l);
            if (l.Valores == null) { mensagem = "Jogador não encontrado na memória. Feche e abra o editor."; return; }
            TirarDoPar(vez);
            par[vez] = l;
            PedirTemporada(l);
            vez = par[0] == null ? 0 : 1;
            Montar();
            mensagem = Dica();
        }

        [HideFromIl2Cpp]
        private void LerLado(Lado l)
        {
            Jogador j = l.Quem;
            l.Valores = memoria != null && memoria.AindaEh(j.Uid, j.Onde) ? memoria.LerAtributos(j.Onde) : null;
            l.Contrato = l.Valores == null || memoria.Mapa.Contrato.Count == 0 ? null : memoria.LerContrato(j.Uid, j.Onde);
            l.Idade = -1;
            int ano, dia, nasceu;
            if (l.Valores != null && l.Valores.TryGetValue("NascAno", out nasceu) && DataDoJogo(Ligacao.Texto(dados, caminhoDoJogo, DataDeHoje), out ano, out dia) && nasceu >= 1900 && nasceu <= ano)
                l.Idade = Memoria.Idade(nasceu, l.Valores["NascDia"], new System.DateTime(ano, 1, 1).AddDays(dia - 1));
        }

        // Um caminho so para isto: o da lista e dividido com a aba Analise.
        [HideFromIl2Cpp]
        private void PedirTemporada(Lado l)
        {
            l.Caminho = "editoringame_d" + sessao.ToString(CultureInfo.InvariantCulture) + "_" + (++pedidosDoPar).ToString(CultureInfo.InvariantCulture);
            l.Raiz = Ligacao.Pendurar(dados, l.Caminho, new FM.UI.PersonReference(l.Quem.Indice));
            for (int i = 0; i < Numeros.GetLength(0); i++) Ligacao.Ligar(dados, this, l.Caminho, CaminhoDoNumero(i));
            l.PedidoEm = Time.realtimeSinceStartup;
        }

        [HideFromIl2Cpp]
        private void SoltarTemporada(Lado l)
        {
            if (l.Caminho == null || dados == null) return;
            for (int i = 0; i < Numeros.GetLength(0); i++) Ligacao.Desligar(dados, l.Caminho, CaminhoDoNumero(i));
            dados.Remove(ref l.Raiz);
            l.Caminho = null;
        }

        private void TirarDoPar(int q)
        {
            if (par[q] != null) SoltarTemporada(par[q]);
            par[q] = null;
        }

        private void PassoComparacao()
        {
            if (Time.frameCount % 15 != 0 || dados == null) return;
            bool chegou = false;
            float agora = Time.realtimeSinceStartup;
            foreach (Lado l in par)
            {
                if (l == null || l.Caminho == null) continue;
                double v;
                bool respondeu = Ligacao.Decimal(dados, l.Caminho, Minutos, out v);
                if (respondeu && l.CompletoEm == 0) l.CompletoEm = agora;
                // Os minutos chegam primeiro; os outros numeros, logo depois.
                if (!(l.CompletoEm > 0 && agora - l.CompletoEm > 0.7f) && agora - l.PedidoEm < 8f) continue;
                if (respondeu)
                {
                    var f = new Ficha { Nome = l.Quem.Nome ?? "?", Grupo = Analise.GrupoDe(l.Valores) };
                    for (int i = 0; i < Numeros.GetLength(0); i++)
                        if (Ligacao.Decimal(dados, l.Caminho, CaminhoDoNumero(i), out v)) f.N[Numeros[i, 0]] = v;
                    l.Temporada = f;
                }
                else l.SemNumeros = true;
                Plugin.Registro.LogInfo("Comparacao: UID " + l.Quem.Uid + (respondeu ? ", " + l.Temporada.N.Count + " numeros em " + Analise.F(agora - l.PedidoEm, 1) + " s" : ", sem numeros da temporada"));
                SoltarTemporada(l);
                chegou = true;
            }
            if (chegou) Montar();
        }

        private void SoltarComparacao() { foreach (Lado l in par) if (l != null) SoltarTemporada(l); }

        private void ZerarComparacao()
        {
            comparando = false;
            par[0] = par[1] = null;
            vez = 0;
            blocos.Clear();
        }

        // ---------- as linhas ----------

        private void Montar()
        {
            blocos.Clear();
            Lado a = par[0], b = par[1];
            if (a == null || b == null || a.Valores == null || b.Valores == null) return;
            curtos = Duelo.Curtos(a.Quem.Nome ?? "", b.Quem.Nome ?? "", a.Idade, b.Idade);

            var atributos = new List<LinhaDoDuelo>();
            for (int g = 0; g < 3; g++)
            {
                var grupo = new List<LinhaDoDuelo>();
                for (int i = Grupos[g]; i < Grupos[g + 1]; i++) grupo.Add(Exibida(Campos[i, 1], Campos[i, 0], Melhor.Maior));
                blocos[Titulos[g]] = grupo;
                atributos.AddRange(grupo);
            }
            if (Tem("PeEsquerdo")) blocos["PÉS"] = new List<LinhaDoDuelo> { Exibida(Pes[0, 1], Pes[0, 0], Melhor.Maior), Exibida(Pes[1, 1], Pes[1, 0], Melhor.Maior) };
            if (Tem("Reflexes"))
            {
                var gol = new List<LinhaDoDuelo>();
                var estilo = new List<LinhaDoDuelo>();
                for (int i = 0; i < DoGoleiro.GetLength(0); i++)
                    if (i < PrimeiroDoEstilo) gol.Add(Exibida(DoGoleiro[i, 1], DoGoleiro[i, 0], Melhor.Maior));
                    else estilo.Add(Exibida(DoGoleiro[i, 1], DoGoleiro[i, 0], Melhor.Nenhum));
                blocos["GOLEIRO"] = gol;
                blocos["ESTILO"] = estilo;
                if (Analise.GrupoDe(a.Valores) == 0 && Analise.GrupoDe(b.Valores) == 0) atributos.AddRange(gol);
            }
            if (Tem(Ocultos[0, 0]))
            {
                var ocultos = new List<LinhaDoDuelo>();
                var personalidade = new List<LinhaDoDuelo>();
                for (int i = 0; i < Ocultos.GetLength(0); i++)
                {
                    string c = Ocultos[i, 0];
                    Melhor m = Array.IndexOf(MenorMelhor, c) >= 0 ? Melhor.Menor : Melhor.Maior;
                    if (i < PrimeiroDaPersonalidade) ocultos.Add(Exibida(Ocultos[i, 1], c, m));
                    else personalidade.Add(Duelo.Linha(Ocultos[i, 1], a.Valores[c], b.Valores[c], m));
                }
                blocos["OCULTOS"] = ocultos;
                blocos["PERSONALIDADE"] = personalidade;
            }
            blocos["todos"] = atributos;
            blocos["RESUMO"] = Resumo(a, b);
            blocos["leva 0"] = Duelo.Leva(atributos, 0);
            blocos["leva 1"] = Duelo.Leva(atributos, 1);
            if (a.Temporada == null || b.Temporada == null) return;
            blocos["TEMPORADA"] = Duelo.Totais(a.Temporada, b.Temporada);
            blocos["POR 90 MINUTOS"] = Duelo.Taxas(a.Temporada, b.Temporada);
        }

        private bool Tem(string campo) { return par[0].Valores.ContainsKey(campo) && par[1].Valores.ContainsKey(campo); }

        [HideFromIl2Cpp]
        private LinhaDoDuelo Exibida(string nome, string campo, Melhor melhor)
        {
            return Duelo.Linha(nome, Memoria.Exibido(par[0].Valores[campo]), Memoria.Exibido(par[1].Valores[campo]), melhor);
        }

        [HideFromIl2Cpp]
        private List<LinhaDoDuelo> Resumo(Lado a, Lado b)
        {
            var r = new List<LinhaDoDuelo>();
            if (Tem("CA") && Tem("PA"))
            {
                int ca = a.Valores["CA"], cb = b.Valores["CA"], pa = a.Valores["PA"], pb = b.Valores["PA"];
                r.Add(Duelo.Linha("CA", ca, cb, Melhor.Maior));
                r.Add(Duelo.Linha("PA", pa, pb, Melhor.Maior));
                // Sem vencedor: para um veterano, estar longe do PA nao quer dizer que ele ainda vai crescer.
                r.Add(Duelo.Linha("Falta para o PA", pa - ca, pb - cb, Melhor.Nenhum));
            }
            r.Add(Duelo.Informa("Idade", a.Idade < 0 ? "-" : a.Idade + " anos", b.Idade < 0 ? "-" : b.Idade + " anos"));
            if (Tem("Altura")) r.Add(Duelo.Informa("Altura", NaTela("Altura", a.Valores["Altura"]), NaTela("Altura", b.Valores["Altura"])));
            if (Tem("PeEsquerdo")) r.Add(Duelo.Informa("Pé bom", PeBom(a), PeBom(b)));
            if (Tem("PosST")) r.Add(Duelo.Informa("Posições", PosicoesDele(a), PosicoesDele(b)));
            r.Add(Duelo.Informa("Salário por mês", SalarioDele(a), SalarioDele(b)));
            r.Add(Duelo.Informa("Contrato até", FimDele(a), FimDele(b)));
            return r;
        }

        [HideFromIl2Cpp]
        private static string PeBom(Lado l)
        {
            int pe = Memoria.PePreferido(l.Valores["PeEsquerdo"], l.Valores["PeDireito"]);
            return pe == 4 ? "os dois" : pe < 2 ? "esquerdo" : "direito";
        }

        [HideFromIl2Cpp]
        private static string PosicoesDele(Lado l)
        {
            var n = new Nomeado();
            for (int i = 0; i < Busca.Posicoes.GetLength(0); i++)
            {
                int v;
                if (!l.Valores.TryGetValue(Busca.Posicoes[i, 0], out v)) continue;
                if (v >= Memoria.PosicaoBoa) n.Posicoes |= 1 << i;
                if (v >= Memoria.PosicaoNatural) n.Naturais |= 1 << i;
            }
            return Reforcos.Posicoes(n, 3);
        }

        [HideFromIl2Cpp]
        private static string SalarioDele(Lado l) { return l.Contrato == null ? "-" : EmDinheiro(l.Contrato["Salario"] * SemanasPorMes); }

        [HideFromIl2Cpp]
        private static string FimDele(Lado l)
        {
            return l.Contrato == null ? "-" : new System.DateTime(l.Contrato["FimAno"], 1, 1).AddDays(l.Contrato["FimDia"] - 1).ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);
        }

        // ---------- desenho ----------

        // O botao fica embaixo dos tres modos da lista.
        private void DesenharBotaoComparar()
        {
            GUI.color = comparando && !nosReforcos ? Color.yellow : Color.white;
            if (Botao(80, 685, 230, !comparando ? "Comparar dois jogadores" : nosReforcos ? "Voltar à comparação" : "Sair da comparação"))
            {
                if (comparando && nosReforcos) { nosReforcos = false; mensagem = Dica(); }
                else if (comparando) { comparando = false; mensagem = Dica(); }
                else AbrirComparacao();
            }
            GUI.color = Color.white;
        }

        private void DesenharComparacao()
        {
            for (int q = 0; q < 2; q++) DesenharLado(q, 340 + q * 420);
            if (par[0] == null || par[1] == null)
            {
                GUI.Label(new Rect(340, 200, 820, 60), "Clique em um nome da lista ao lado. Em Buscar você acha qualquer jogador do save pelo nome, e em Reforços, por posição, idade, CA e PA.");
                return;
            }
            if (!blocos.ContainsKey("todos")) { GUI.Label(new Rect(340, 200, 820, 24), "Um dos dois não foi encontrado na memória. Feche e abra o editor."); return; }
            for (int i = 0; i < TelasDoPar.Length; i++)
            {
                GUI.color = telaDoPar == i ? Color.yellow : Color.white;
                if (Botao(340 + i * 118, 160, 112, TelasDoPar[i])) telaDoPar = i;
            }
            GUI.color = Color.white;
            if (telaDoPar == 0) DesenharResumoDoPar();
            else if (telaDoPar == 1) DesenharTemporadaDoPar();
            else if (telaDoPar == 2)
            {
                for (int g = 0; g < 3; g++) Bloco(Titulos[g], 340 + g * 280, 196, 140, 56, 28);
                Bloco("PÉS", 900, 464, 140, 56, 28);
            }
            else if (telaDoPar == 3)
            {
                Bloco("OCULTOS", 340, 196, 240, 70, 32);
                Bloco("PERSONALIDADE", 770, 196, 240, 70, 32);
            }
            else
            {
                Bloco("GOLEIRO", 340, 196, 240, 70, 32);
                Bloco("ESTILO", 770, 196, 240, 70, 32);
                GUI.Label(new Rect(770, 336, 390, 40), "Estilo não é qualidade: mais alto quer dizer que ele faz isso com mais frequência.");
            }
            GUI.Label(new Rect(340, 665, 830, 40), "Colorido: o melhor dos dois. Branco: igual, ou não dá para dizer qual é melhor. Um clique na lista troca quem está com \"Trocar\" em amarelo." +
                (atual != null && atual.Novos.Count > 0 && NoPar(atual) ? " As mudanças que você ainda não gravou não entram." : ""));
        }

        private void DesenharLado(int q, float x)
        {
            Lado l = par[q];
            if (l == null)
            {
                GUI.color = Apagado;
                GUI.Label(new Rect(x, 104, 400, 24), q == vez ? "Escolha o " + (q == 0 ? "primeiro" : "segundo") + " jogador" : "");
                GUI.color = Color.white;
                return;
            }
            GUI.color = CoresDoPar[q];
            GUI.Label(new Rect(x, 104, 310, 24), Cortar(l.Quem.Nome ?? "UID " + l.Quem.Uid, 40));
            GUI.color = Color.white;
            string clube = l.Quem.DoElenco ? "seu elenco" : l.Quem.Clube;
            GUI.Label(new Rect(x, 128, 400, 24), Cortar((l.Quem.Detalhe ?? "") + (string.IsNullOrEmpty(clube) ? "" : (l.Quem.Detalhe == null ? "" : ", ") + clube), 58));
            GUI.color = vez == q ? Color.yellow : Color.white;
            if (Botao(x + 316, 104, 84, "Trocar")) { vez = q; mensagem = "Escolha na lista quem entra no lugar de " + Cortar(l.Quem.Nome ?? "?", 24) + "."; }
            GUI.color = Color.white;
        }

        // O titulo com os dois nomes por cima das colunas, e as linhas.
        [HideFromIl2Cpp]
        private void Bloco(string qual, float x, float y, float nome, float coluna, float passo)
        {
            List<LinhaDoDuelo> linhas;
            if (!blocos.TryGetValue(qual, out linhas)) { GUI.Label(new Rect(x, y, nome + coluna * 2, 40), "Falta o mapa para esta versão do FM."); return; }
            GUI.Label(new Rect(x, y, nome, 24), qual);
            for (int q = 0; q < 2; q++)
            {
                GUI.color = CoresDoPar[q];
                GUI.Label(new Rect(x + nome + q * coluna, y, coluna, 24), Cortar(curtos[q], Math.Max(6, (int)(coluna / 8))));
            }
            GUI.color = Color.white;
            foreach (LinhaDoDuelo l in linhas)
            {
                y += passo;
                GUI.Label(new Rect(x, y, nome, 24), l.Nome);
                for (int q = 0; q < 2; q++)
                {
                    GUI.color = l.Vence < 0 ? Color.white : l.Vence == q ? CoresDoPar[q] : Apagado;
                    GUI.Label(new Rect(x + nome + q * coluna, y, coluna, 24), l.Textos[q]);
                }
                GUI.color = Color.white;
            }
        }

        private void DesenharResumoDoPar()
        {
            Bloco("RESUMO", 340, 196, 150, 130, 30);
            GUI.Label(new Rect(340, 510, 410, 40), Duelo.Frase(blocos["todos"], curtos[0], curtos[1]));
            float y = 196;
            for (int q = 0; q < 2; q++)
            {
                List<LinhaDoDuelo> leva = blocos["leva " + q];
                GUI.color = CoresDoPar[q];
                GUI.Label(new Rect(790, y, 380, 24), "Onde " + curtos[q] + " leva mais vantagem");
                GUI.color = Color.white;
                if (leva.Count == 0) GUI.Label(new Rect(790, y + 28, 380, 24), "Em nenhum atributo.");
                for (int i = 0; i < Math.Min(MaisVantagens, leva.Count); i++)
                {
                    LinhaDoDuelo l = leva[i];
                    float yy = y + 28 + i * 28;
                    GUI.Label(new Rect(790, yy, 200, 24), l.Nome);
                    GUI.Label(new Rect(1000, yy, 90, 24), l.Textos[q] + " contra " + l.Textos[1 - q]);
                }
                y += 224;
            }
        }

        private void DesenharTemporadaDoPar()
        {
            Lado a = par[0], b = par[1];
            if (a.Temporada == null || b.Temporada == null)
            {
                bool falhou = a.SemNumeros || b.SemNumeros;
                GUI.Label(new Rect(340, 200, 820, 24), falhou ? "O jogo não respondeu os números de " + (a.SemNumeros ? a.Quem.Nome : b.Quem.Nome) + " nesta temporada." : "Lendo os números da temporada...");
                return;
            }
            Bloco("TEMPORADA", 340, 196, 150, 90, 28);
            if (Duelo.DaParaComparar(a.Temporada, b.Temporada)) Bloco("POR 90 MINUTOS", 770, 196, 220, 90, Math.Min(26f, 445f / blocos["POR 90 MINUTOS"].Count));
            else GUI.Label(new Rect(770, 196, 390, 40), "Um é goleiro e o outro não: os números por 90 minutos medem coisas diferentes.");
            string pouco = "";
            foreach (Lado l in par)
                if (l.Temporada.Min < Analise.MinimoDeMinutos) pouco += (pouco == "" ? "" : " ") + (l.Quem.Nome ?? "?") + (l.Temporada.Min < 1 ? " não jogou nesta temporada." : " jogou só " + Analise.F(l.Temporada.Min, 0) + " minutos.");
            if (pouco != "") GUI.Label(new Rect(340, 470, 400, 60), pouco + " É pouco para tirar conclusões.");
        }
    }
}
