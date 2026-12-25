// As telas Ocultos, Posicoes, Goleiro e Fisico do jogador, e os dois pes na tela Atributos. As posicoes na memoria vem do mapa-extra.json;
// sem ele, ou se ele for de outra versao do FM, as quatro telas so mostram um aviso e os pes somem.
using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EditorInGame
{
    public partial class Editor
    {
        private static readonly string[] Telas = { "Atributos", "Ocultos", "Posições", "Goleiro", "Físico", "Contrato", "Características" };

        // Nome no mapa, nome na tela.
        private static readonly string[,] Ocultos = Rotulos.Ocultos;
        private const int PrimeiroDaPersonalidade = Rotulos.PrimeiroDaPersonalidade;

        // Nome no mapa, nome na tela, bit na mascara de posicoes do jogo, linha e coluna no desenho.
        private static readonly object[,] Posicoes = Rotulos.Posicoes;
        // O jogo lista a posicao a partir de 15 e a chama de natural a partir de 18.
        private const int Lista = Memoria.PosicaoBoa, Natural = Memoria.PosicaoNatural;
        private static readonly string[] Mascaras = { "Position", "NaturalPositionMask" };

        private static readonly string[,] Pes = Rotulos.Pes;
        private static readonly string[] Preferido = Rotulos.Preferido;
        private static readonly string[] NiveisPe = Rotulos.NiveisPe;
        private static readonly int[] ValorDoNivel = Rotulos.ValorDoNivel;
        private static readonly float[] LarguraDoNivel = { 54, 108, 44, 54 };
        private const int PeDesconhecido = 5;
        private static readonly string PeNoJogo = "Footedness" + SI.Bindable.Bindings.Separator + "PreferredFoot";

        private static readonly string[,] DoGoleiro = Rotulos.DoGoleiro;
        private const int PrimeiroDoEstilo = Rotulos.PrimeiroDoEstilo;

        // Nome no mapa, nome na tela, propriedade do jogo.
        private static readonly string[,] Fisico = Rotulos.Fisico;
        private static readonly int[] PassosDaAltura = { -5, -1, 1, 5 }, PassosDaForma = { -1000, -100, 100, 1000 };
        private const int Descansado = -300, Cansado = 100;
        // O jogo diz o nascimento de todos. Fora desta faixa de idade ele aposenta, ou trata como garoto da base.
        private const string NascimentoNoJogo = "DateOfBirth";
        private const int IdadeMinima = 15, IdadeMaxima = 42;
        private static readonly int[] PassosDaIdade = { -5, -1, 1, 5 };

        private int tela;

        private static bool EhDoGoleiro(string campo)
        {
            for (int i = 0; i < DoGoleiro.GetLength(0); i++) if (DoGoleiro[i, 0] == campo) return true;
            return false;
        }

        // So libera se os 11 numeros forem os que o jogo mostra. De quem nao foi observado ele mostra menos; ai vale a conferencia do jogador.
        [HideFromIl2Cpp]
        private void ConferirGoleiro(Jogador j)
        {
            if (j.BloqueioGoleiro == null || j.NaMemoria == null || !j.NaMemoria.ContainsKey("Reflexes")) return;
            int vistos = 0, diferentes = 0;
            for (int i = 0; i < DoGoleiro.GetLength(0); i++)
            {
                string c = DoGoleiro[i, 0];
                int menor, maior;
                if (!FaixaNoJogo(j.Caminho, c, out menor, out maior)) continue;
                vistos++;
                if (!Bate(j, c, menor, maior)) diferentes++;
            }
            if (diferentes > 0) j.BloqueioGoleiro = diferentes + " atributos de goleiro não batem com o jogo. Edição bloqueada.";
            else if (vistos == DoGoleiro.GetLength(0) || (!j.DoElenco && j.Bloqueio == null)) j.BloqueioGoleiro = null;
            else if (j.DoElenco && Time.realtimeSinceStartup - j.PedidoEm > 5f)
                j.BloqueioGoleiro = "O jogo só mostrou " + vistos + " dos 11 atributos de goleiro deste jogador. Sem conferência, não edito.";
        }

        // O numero que o jogo mostra para uma medida: condicao e ritmo em %, altura em cm e cansaco sem mudanca.
        private static int MedidaExibida(string campo, int bruto)
        {
            return campo == "Condicao" || campo == "Ritmo" ? (bruto + 50) / 100 : bruto;
        }

        // A altura o jogo diz de todos. O resto ele so diz com exatidao dos jogadores do usuario; nos outros, vale a altura.
        [HideFromIl2Cpp]
        private void ConferirFisico(Jogador j)
        {
            if (j.BloqueioFisico == null || j.NaMemoria == null || !j.NaMemoria.ContainsKey("Altura")) return;
            int iguais = 0, precisa = j.DoElenco ? Fisico.GetLength(0) : 1;
            string errado = null;
            for (int i = 0; i < precisa; i++)
            {
                long n;
                string c = Fisico[i, 0];
                if (!Ligacao.Numero(dados, j.Caminho, Fisico[i, 2], out n)) continue;
                // De quem esta lesionado o jogo responde -1 no lugar da condicao: ela fica sem conferencia, e por isso sem edicao.
                if (c == "Condicao" && n == -1) { j.SemCondicao = true; iguais++; continue; }
                int agora = j.NaMemoria[c];
                if (n == MedidaExibida(c, agora) || n == MedidaExibida(c, AntesDaEdicao(j, c, agora))) iguais++;
                else errado = Fisico[i, 1];
            }
            if (errado == null && j.NaMemoria.ContainsKey("NascAno"))
            {
                int ano, dia, naMemoriaAno = j.NaMemoria["NascAno"], naMemoriaDia = j.NaMemoria["NascDia"];
                precisa++;
                if (DataDoJogo(Ligacao.Texto(dados, j.Caminho, NascimentoNoJogo), out ano, out dia))
                {
                    if ((ano == naMemoriaAno && dia == naMemoriaDia) || (ano == AntesDaEdicao(j, "NascAno", naMemoriaAno) && dia == AntesDaEdicao(j, "NascDia", naMemoriaDia))) iguais++;
                    else errado = "Data de nascimento";
                }
            }
            if (errado != null) j.BloqueioFisico = errado + ": o valor na memória não bate com o jogo. Edição bloqueada.";
            else if (iguais == precisa) j.BloqueioFisico = null;
            else if (Time.realtimeSinceStartup - j.PedidoEm > 5f) j.BloqueioFisico = "O jogo não respondeu os dados físicos deste jogador. Sem conferência, não edito.";
        }

        // O jogo so diz o pe preferido de quem foi observado; sem resposta, vale a conferencia dos atributos.
        [HideFromIl2Cpp]
        private void ConferirPes(Jogador j)
        {
            if (j.BloqueioPes == null || j.NaMemoria == null || !j.NaMemoria.ContainsKey("PeEsquerdo")) return;
            long pe;
            bool respondeu = Ligacao.Numero(dados, j.Caminho, PeNoJogo, out pe);
            if (!respondeu && Time.realtimeSinceStartup - j.PedidoEm <= 5f) return;
            int e = j.NaMemoria["PeEsquerdo"], d = j.NaMemoria["PeDireito"];
            bool bate = !respondeu || pe == PeDesconhecido || pe == Memoria.PePreferido(e, d) ||
                        pe == Memoria.PePreferido(AntesDaEdicao(j, "PeEsquerdo", e), AntesDaEdicao(j, "PeDireito", d));
            j.BloqueioPes = bate ? null : "Não bate com o jogo";
        }

        // O valor que o jogo ainda pode estar mostrando: o de antes da nossa edicao, se ela continua na memoria.
        [HideFromIl2Cpp]
        private int AntesDaEdicao(Jogador j, string campo, int agora)
        {
            Dictionary<string, Mudanca> antigos;
            Mudanca m;
            return originais.TryGetValue(j.Uid, out antigos) && antigos.TryGetValue(campo, out m) && m.Depois == agora ? m.Antes : agora;
        }

        // Cada posicao tem de estar na memoria como o jogo a mostra, ou como estava antes da nossa edicao.
        [HideFromIl2Cpp]
        private void ConferirPosicoes(Jogador j)
        {
            if (j.BloqueioPosicoes == null || j.NaMemoria == null || !j.NaMemoria.ContainsKey("PosST")) return;
            long lista, natural;
            if (!Ligacao.Numero(dados, j.Caminho, Mascaras[0], out lista) || !Ligacao.Numero(dados, j.Caminho, Mascaras[1], out natural))
            {
                if (Time.realtimeSinceStartup - j.PedidoEm > 5f) j.BloqueioPosicoes = "O jogo não respondeu as posições deste jogador. Sem conferência, não edito.";
                return;
            }
            int diferentes = 0;
            for (int i = 0; i < Posicoes.GetLength(0); i++)
            {
                string c = (string)Posicoes[i, 0];
                int bit = (int)Posicoes[i, 2];
                if (!Bate(j, c, Lista, (lista >> bit & 1) == 1) || !Bate(j, c, Natural, (natural >> bit & 1) == 1)) diferentes++;
            }
            j.BloqueioPosicoes = diferentes == 0 ? null : diferentes + " posições não batem com o jogo. Edição bloqueada.";
        }

        [HideFromIl2Cpp]
        private bool Bate(Jogador j, string campo, int corte, bool noJogo)
        {
            if (j.NaMemoria[campo] >= corte == noJogo) return true;
            return AntesDaEdicao(j, campo, j.NaMemoria[campo]) >= corte == noJogo;
        }

        // ---------- desenho ----------

        private void DesenharTelas()
        {
            for (int i = 0; i < Telas.Length; i++)
            {
                GUI.color = tela == i ? Color.yellow : Color.white;
                if (Botao(340 + i * 118, 136, 112, Telas[i])) tela = i;
            }
            GUI.color = Color.white;
        }

        private void DesenharPes(bool podeEditar)
        {
            if (!atual.NaMemoria.ContainsKey("PeEsquerdo")) return;
            const float x = 900, y = 464;
            GUI.Label(new Rect(x, y, 260, 24), "PÉS");
            for (int i = 0; i < 2; i++)
            {
                string c = Pes[i, 0];
                int valor = Memoria.Exibido(Valor(c));
                float yy = y + 24 + i * 58;
                // No jogo todo jogador tem um pe no maximo: so deixa baixar este se o outro estiver em 20.
                bool podeBaixar = Memoria.Exibido(Valor(Pes[1 - i, 0])) == 20;
                GUI.color = atual.Novos.ContainsKey(c) ? Color.yellow : Color.white;
                GUI.Label(new Rect(x, yy, 140, 24), Pes[i, 1]);
                GUI.Label(new Rect(x + 178, yy, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
                GUI.color = Color.white;
                if (!podeEditar || atual.BloqueioPes != null) continue;
                if (podeBaixar && Botao(x + 144, yy, 26, "-") && valor > 1) Mudar(c, valor - 1);
                if (Botao(x + 208, yy, 26, "+") && valor < 20) Mudar(c, valor + 1);
                float xx = x;
                for (int n = 0; n < NiveisPe.Length; n++)
                {
                    if (podeBaixar || n == NiveisPe.Length - 1)
                    {
                        GUI.color = n == Memoria.NivelPe(Valor(c)) ? Color.yellow : Color.white;
                        if (Botao(xx, yy + 27, LarguraDoNivel[n], NiveisPe[n])) Mudar(c, ValorDoNivel[n]);
                    }
                    xx += LarguraDoNivel[n] + 6;
                }
                GUI.color = Color.white;
            }
            GUI.Label(new Rect(x, y + 142, 285, 40), atual.BloqueioPes ?? ResumoDosPes());
        }

        private string ResumoDosPes()
        {
            int e = Valor("PeEsquerdo"), d = Valor("PeDireito"), pe = Memoria.PePreferido(e, d);
            if (pe == 4) return Preferido[pe];
            return Preferido[pe] + (e > d ? ". Direito: " : ". Esquerdo: ") + NiveisPe[Memoria.NivelPe(Math.Min(e, d))].ToLowerInvariant();
        }

        private void DesenharOcultos(bool podeEditar)
        {
            if (!atual.NaMemoria.ContainsKey(Ocultos[0, 0])) { GUI.Label(new Rect(340, 180, 700, 24), "Falta o mapa dos ocultos para esta versão do FM."); return; }
            GUI.Label(new Rect(340, 176, 300, 24), "OCULTOS");
            GUI.Label(new Rect(760, 176, 300, 24), "PERSONALIDADE");
            for (int i = 0; i < Ocultos.GetLength(0); i++)
            {
                bool p = i >= PrimeiroDaPersonalidade;
                float x = p ? 760 : 340, y = 208 + (p ? i - PrimeiroDaPersonalidade : i) * 34;
                string c = Ocultos[i, 0];
                int bruto = Valor(c), valor = p ? bruto : Memoria.Exibido(bruto);
                GUI.color = atual.Novos.ContainsKey(c) ? Color.yellow : Color.white;
                GUI.Label(new Rect(x, y, 240, 24), Ocultos[i, 1]);
                GUI.Label(new Rect(x + 284, y, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
                GUI.color = Color.white;
                if (!podeEditar) continue;
                if (Botao(x + 250, y, 26, "-") && valor > 1) MudarOculto(c, valor - 1, p);
                if (Botao(x + 314, y, 26, "+") && valor < 20) MudarOculto(c, valor + 1, p);
            }
            GUI.Label(new Rect(340, 500, 820, 40), "O jogo não mostra estes números em nenhuma tela. Depois que você passar o dia, parte deles muda o texto de personalidade e o relatório do treinador.");
        }

        private void DesenharGoleiro(bool podeEditar)
        {
            if (!atual.NaMemoria.ContainsKey("Reflexes")) { GUI.Label(new Rect(340, 180, 700, 24), "Falta o mapa dos atributos de goleiro para esta versão do FM."); return; }
            podeEditar &= atual.BloqueioGoleiro == null;
            GUI.Label(new Rect(340, 176, 300, 24), "GOLEIRO");
            GUI.Label(new Rect(760, 176, 300, 24), "ESTILO");
            for (int i = 0; i < DoGoleiro.GetLength(0); i++)
            {
                bool estilo = i >= PrimeiroDoEstilo;
                float x = estilo ? 760 : 340, y = 208 + (estilo ? i - PrimeiroDoEstilo : i) * 34;
                string c = DoGoleiro[i, 0];
                int valor = Memoria.Exibido(Valor(c));
                GUI.color = atual.Novos.ContainsKey(c) ? Color.yellow : Color.white;
                GUI.Label(new Rect(x, y, 240, 24), DoGoleiro[i, 1]);
                GUI.Label(new Rect(x + 284, y, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
                GUI.color = Color.white;
                if (!podeEditar) continue;
                if (Botao(x + 250, y, 26, "-") && valor > 1) Mudar(c, valor - 1);
                if (Botao(x + 314, y, 26, "+") && valor < 20) Mudar(c, valor + 1);
            }
            GUI.Label(new Rect(760, 320, 400, 60), "Estilo não é qualidade: mais alto quer dizer que ele faz isso com mais frequência.");
            GUI.Label(new Rect(340, 500, 820, 40), atual.BloqueioGoleiro ?? "Agilidade, posicionamento, concentração e os outros atributos do goleiro ficam na tela Atributos.");
        }

        private void DesenharFisico(bool podeEditar)
        {
            if (!atual.NaMemoria.ContainsKey("Altura")) { GUI.Label(new Rect(340, 180, 700, 24), "Falta o mapa dos dados físicos para esta versão do FM."); return; }
            podeEditar &= atual.BloqueioFisico == null;
            for (int i = 0; i < Fisico.GetLength(0); i++)
            {
                string c = Fisico[i, 0];
                float y = 190 + i * 44;
                int valor = Valor(c);
                GUI.color = atual.Novos.ContainsKey(c) ? Color.yellow : Color.white;
                GUI.Label(new Rect(340, y, 180, 24), Fisico[i, 1]);
                bool lesionado = c == "Condicao" && atual.SemCondicao;
                GUI.Label(new Rect(530, y, 170, 24), lesionado ? "lesionado" : NaTela(c, valor));
                GUI.color = Color.white;
                if (!podeEditar || lesionado) continue;
                if (c == "Cansaco")
                {
                    if (Botao(710, y, 150, "Descansado")) MudarMedida(c, Descansado);
                    continue;
                }
                int[] passos = c == "Altura" ? PassosDaAltura : PassosDaForma;
                for (int k = 0; k < passos.Length; k++)
                {
                    int passo = c == "Altura" ? passos[k] : passos[k] / 100;
                    if (Botao(710 + k * 56, y, 50, (passo > 0 ? "+" : "") + passo.ToString(CultureInfo.InvariantCulture))) MudarMedida(c, valor + passos[k]);
                }
            }
            if (atual.NaMemoria.ContainsKey("Moral"))
            {
                int moral = Valor("Moral");
                GUI.color = atual.Novos.ContainsKey("Moral") ? Color.yellow : Color.white;
                GUI.Label(new Rect(340, 366, 180, 24), "Moral");
                GUI.Label(new Rect(530, 366, 170, 24), moral.ToString(CultureInfo.InvariantCulture) + " de 20");
                GUI.color = Color.white;
                if (podeEditar && Botao(710, 366, 50, "-1") && moral > 1) Guardar("Moral", moral - 1);
                if (podeEditar && Botao(766, 366, 50, "+1") && moral < 20) Guardar("Moral", moral + 1);
                if (podeEditar && Botao(822, 366, 90, "Máxima")) Guardar("Moral", 20);
            }
            DesenharIdade(502, podeEditar);
            DesenharLesao(410, podeEditar);
            if (podeEditar && Botao(340, 458, 260, "Deixar pronto para jogar"))
            {
                if (!atual.SemCondicao) MudarMedida("Condicao", 10000);
                MudarMedida("Ritmo", 10000);
                MudarMedida("Cansaco", Math.Min(Valor("Cansaco"), Descansado));
            }
            GUI.Label(new Rect(340, 546, 820, 60), atual.BloqueioFisico ??
                "A altura vai de 1,50 m a 2,10 m. O resto muda sozinho com treino, jogos, descanso e acontecimentos do clube.");
        }

        private void DesenharIdade(float y, bool podeEditar)
        {
            int hojeAno, hojeDia;
            if (!atual.NaMemoria.ContainsKey("NascAno") || !DataDoJogo(Ligacao.Texto(dados, caminhoDoJogo, DataDeHoje), out hojeAno, out hojeDia)) return;
            System.DateTime hoje = new System.DateTime(hojeAno, 1, 1).AddDays(hojeDia - 1);
            int ano = Valor("NascAno"), dia = Valor("NascDia");
            if (ano < 1900 || ano > hojeAno || dia < 1 || dia > 366) return;
            int idade = Memoria.Idade(ano, dia, hoje);
            GUI.color = atual.Novos.ContainsKey("NascAno") ? Color.yellow : Color.white;
            GUI.Label(new Rect(340, y, 180, 24), "Idade");
            GUI.Label(new Rect(530, y, 175, 24), idade + " anos (" + new System.DateTime(ano, 1, 1).AddDays(dia - 1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + ")");
            GUI.color = Color.white;
            for (int k = 0; podeEditar && k < PassosDaIdade.Length; k++)
                if (Botao(710 + k * 56, y, 50, (PassosDaIdade[k] > 0 ? "+" : "") + PassosDaIdade[k].ToString(CultureInfo.InvariantCulture)))
                {
                    int nova = Math.Max(IdadeMinima, Math.Min(IdadeMaxima, idade + PassosDaIdade[k]));
                    if ((PassosDaIdade[k] > 0) != (nova > idade) || nova == idade) return; // quem ja esta fora da faixa nao e puxado
                    int outro = ano - (nova - idade);
                    Guardar("NascDia", outro == atual.NaMemoria["NascAno"] ? atual.NaMemoria["NascDia"] : Memoria.DiaEmOutroAno(dia, ano, outro));
                    Guardar("NascAno", outro);
                }
        }

        private static string NaTela(string campo, int valor)
        {
            if (campo == "Altura") return (valor / 100.0).ToString("0.00", CultureInfo.InvariantCulture).Replace(".", ",") + " m";
            if (campo == "Cansaco") return valor < -100 ? "descansado" : valor <= Cansado ? "normal" : "cansado";
            return MedidaExibida(campo, valor).ToString(CultureInfo.InvariantCulture) + "%";
        }

        // Quem ja esta alem do limite nao e puxado para ele.
        private void MudarMedida(string campo, int valor)
        {
            int agora = Valor(campo), novo = Math.Max(memoria.Mapa.Piso(campo), Math.Min(memoria.Mapa.Teto(campo), valor));
            if ((valor > agora && novo < agora) || (valor < agora && novo > agora)) return;
            Guardar(campo, novo);
        }

        private void MudarOculto(string campo, int valor, bool direto)
        {
            if (direto) Guardar(campo, valor); else Mudar(campo, valor);
        }

        private void DesenharPosicoes(bool podeEditar)
        {
            if (!atual.NaMemoria.ContainsKey("PosST")) { GUI.Label(new Rect(340, 180, 700, 24), "Falta o mapa das posições para esta versão do FM."); return; }
            podeEditar &= atual.BloqueioPosicoes == null;
            for (int i = 0; i < Posicoes.GetLength(0); i++)
            {
                string c = (string)Posicoes[i, 0];
                float x = 340 + (int)Posicoes[i, 4] * 280, y = 180 + (int)Posicoes[i, 3] * 74;
                int valor = Valor(c);
                GUI.color = atual.Novos.ContainsKey(c) ? Color.yellow : valor >= Natural ? Color.green : valor >= Lista ? Color.white : new Color(0.72f, 0.72f, 0.72f);
                GUI.Label(new Rect(x, y, 250, 24), (string)Posicoes[i, 1] + (valor >= Natural ? "  (natural)" : valor >= Lista ? "  (joga bem)" : ""));
                GUI.Label(new Rect(x + 40, y + 28, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
                GUI.color = Color.white;
                if (!podeEditar) continue;
                if (Botao(x, y + 26, 30, "-") && valor > 1) Guardar(c, valor - 1);
                if (Botao(x + 70, y + 26, 30, "+") && valor < 20) Guardar(c, valor + 1);
                if (Botao(x + 108, y + 26, 54, "Tirar")) Guardar(c, 1);
                if (Botao(x + 168, y + 26, 66, "Natural")) Guardar(c, 20);
            }
            GUI.Label(new Rect(340, 560, 820, 24), atual.BloqueioPosicoes ?? "De 1 a 20. A partir de 15 a posição aparece na ficha do jogador; a partir de 18 ela é natural.");
        }
    }
}
