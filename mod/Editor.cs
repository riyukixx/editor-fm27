// A janela do editor (F9). Desenha com Box e Label e trata o clique por conta propria, porque o
// jogo usa o Input System novo e os botoes do IMGUI podem nao receber o mouse.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FM.UI;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace EditorInGame
{
    /// Um jogador do elenco do usuario, ou achado pela busca. Sem nada digitado, a busca mostra quem o jogo tem na tela.
    internal class Jogador
    {
        public string Caminho, Nome, Detalhe, Clube;
        public int Indice;
        public Bindings.Key Raiz;
        public uint Uid;
        public ulong Onde;
        public bool Pedido, DoElenco;
        public float PedidoEm;
        public string Bloqueio = "Conferindo com o jogo...", BloqueioPosicoes = "Conferindo com o jogo...", BloqueioPes = "Conferindo com o jogo...", BloqueioGoleiro = "Conferindo com o jogo...", BloqueioFisico = "Conferindo com o jogo...", BloqueioContrato = "Conferindo com o jogo...", BloqueioCaracteristicas = "Conferindo com o jogo...";
        /// Null ate o jogo confirmar que ha contrato.
        public Dictionary<string, int> Contrato;
        /// O jogo nao mostra a condicao de quem esta lesionado.
        public bool SemCondicao;
        public string BloqueioLesao;
        /// As lesoes em aberto, ou null se a lista nao pode ser lida.
        public Dictionary<string, int> Lesoes;
        public readonly Dictionary<string, int> DiasDeLesao = new Dictionary<string, int>();
        public readonly Dictionary<string, int> NovosDoContrato = new Dictionary<string, int>();
        /// Atributos que o jogo mostrou, e se a memoria bate com eles.
        public readonly Dictionary<string, bool> NoJogo = new Dictionary<string, bool>();
        public Dictionary<string, int> NaMemoria;
        public readonly Dictionary<string, int> Novos = new Dictionary<string, int>();
    }

    /// Depois de gravar: pergunta de novo ao jogo, por um caminho novo, se ele ja mostra o valor.
    internal class Verificacao
    {
        public Jogador Quem;
        public string Campo, Caminho;
        public Bindings.Key Raiz;
        public int Antigo, Novo, Etapa;
        public float Inicio;
    }

    /// A aba Clube fica em EditorClube.cs e EditorEstadio.cs; a Analise, em EditorAnalise.cs e EditorLiga.cs; a busca, em EditorBusca.cs; a copia do save, em EditorCopia.cs; as telas Ocultos, Posicoes, Goleiro e Fisico, em EditorExtras.cs; a tela Contrato, em EditorContrato.cs; curar lesao, em EditorLesao.cs; o aviso de CA, em EditorCA.cs; as caracteristicas, em EditorCaracteristicas.cs; a aba Comissao, em EditorComissao.cs; reputacao e instalacoes, em EditorInstalacoes.cs; escolher outro clube, em EditorOutroClube.cs; transferir jogador, em EditorTransferencia.cs; o buscador de reforcos, em EditorReforcos.cs; comparar dois jogadores, em EditorComparacao.cs.
    public partial class Editor : MonoBehaviour
    {
        public Editor(IntPtr p) : base(p) { }

        private const int MaxDeFora = 80;
        // O time principal que o usuario treina, dito pelo proprio jogo.
        private static readonly string Elenco = "GameCurrentManagerClubTeam" + Bindings.Separator + "Players";
        private const float EsperaDoElenco = 6f;
        private const int PorPagina = 16;
        private const int MinConferidos = 20;

        // Nome no jogo, nome na tela.
        private static readonly string[,] Campos = Rotulos.Campos;
        private static readonly string[] Detalhes = { "Age", "PositionCombinedString" };
        private static readonly int[] Grupos = Rotulos.Grupos;
        private static readonly string[] Titulos = Rotulos.Titulos;
        private static readonly string[] Ocupado = Rotulos.Ocupado;
        private static readonly string[] Motivos = Rotulos.Motivos;

        private bool aberto;
        private int sessao, pagina, cursor, deFora;
        private bool verTodos, elencoLido;
        private float aberturaEm;
        private string mensagem = "";
        private string caminhoDoJogo;
        private Bindings.Key raizDoJogo;
        private Bindings dados;
        private Memoria memoria;
        private bool enderecosPostos;
        private readonly List<Jogador> todos = new List<Jogador>();
        private readonly List<Jogador> achados = new List<Jogador>(); // com o lugar na memoria
        private readonly List<Jogador> lista = new List<Jogador>(); // os achados que aparecem na janela
        private readonly HashSet<int> indices = new HashSet<int>();
        private readonly List<VisualElement> barreiras = new List<VisualElement>();
        private Jogador atual;
        private Verificacao verificacao;
        private int verificacoes;
        private static readonly float[] Etapas = { 1f, 3f };
        // Por atributo editado desde que o jogo abriu: o original (Antes) e o ultimo gravado (Depois).
        private readonly Dictionary<uint, Dictionary<string, Mudanca>> originais = Guardado.Jogador;
        private bool clicou;
        private Vector2 clique;

        private void Update()
        {
            try
            {
                Keyboard teclado = Keyboard.current;
                if (teclado != null && teclado.f9Key.wasPressedThisFrame)
                {
                    if (aberto) Fechar(); else Abrir();
                }
                if (!aberto) return;
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 p = mouse.position.ReadValue();
                    float escala = Escala();
                    clique = new Vector2(p.x / escala, (Screen.height - p.y) / escala);
                    clicou = true;
                }
                Juntar();
                PassoCopia();
                PassoBusca();
                PassoClubes();
                PassoReforcos();
                PassoComparacao();
                PassoAnalise();
                if (Time.frameCount % 15 == 0) Atualizar();
            }
            catch (Exception e)
            {
                Plugin.Registro.LogError(e);
                Fechar();
            }
        }

        private static float Escala() { return Mathf.Max(0.5f, Screen.height / 1080f); }

        // ---------- abrir e fechar ----------

        private void Abrir()
        {
            aberto = true;
            clicou = false;
            enderecosPostos = false;
            pagina = 0;
            cursor = 0;
            deFora = 0;
            verTodos = elencoLido = false;
            aberturaEm = Time.realtimeSinceStartup;
            meuClube = 0;
            sessao++;
            mensagem = "Procurando jogadores...";
            dados = GameSubsystems.GetOptional<BindingSubsystem>();
            if (dados == null) { mensagem = "O jogo ainda não terminou de carregar."; return; }
            try
            {
                string build = Plugin.VersaoDoJogo();
                Mapas mapas = Mapas.Carregar(Path.GetDirectoryName(typeof(Editor).Assembly.Location), build);
                if (!mapas.Serve)
                {
                    mensagem = "O FM foi atualizado. A edição fica bloqueada até um mapa novo.";
                    Plugin.Registro.LogWarning("Mapa " + mapas.Build + ", jogo " + build);
                    return;
                }
                foreach (string m in mapas.DeOutraVersao) Plugin.Registro.LogWarning(m + " e de outra versao do FM.");
                contaCA = mapas.CA;
                memoria = mapas.Abrir(Memoria.BaseDoJogo(), System.Diagnostics.Process.GetCurrentProcess().Id, false);
                memoria.Iniciar();
            }
            catch (Exception e)
            {
                mensagem = "Não consegui preparar a edição: " + e.Message;
                Plugin.Registro.LogError(e);
                return;
            }
            caminhoDoJogo = "editoringame_jogo" + sessao.ToString(CultureInfo.InvariantCulture);
            raizDoJogo = Ligacao.Pendurar(dados, caminhoDoJogo, GameReference.GetInstance());
            foreach (string s in Ocupado) Ligacao.Ligar(dados, this, caminhoDoJogo, s);
            Ligacao.Ligar(dados, this, caminhoDoJogo, NomeDoSave);
            Ligacao.Ligar(dados, this, caminhoDoJogo, DataDeHoje);
            Ligacao.Ligar(dados, this, caminhoDoJogo, Elenco);
            LigarClube();
            LigarEstadio();
            PorBarreiras();
            if (naComissao) AbrirComissao();
        }

        private void Fechar()
        {
            aberto = false;
            if (copia != null) copia.Depois = null; // a copia termina sozinha; a gravacao, nao
            try
            {
                PararVerificacao();
                if (dados != null && caminhoDoJogo != null) { SoltarAnalise(); SoltarLiga(); FecharFicha(); SoltarClubes(); SoltarComissao(); SoltarComparacao(); }
                foreach (VisualElement v in barreiras) v.RemoveFromHierarchy();
                if (dados != null)
                {
                    foreach (Jogador j in todos)
                    {
                        foreach (string s in Ligacao.Nomes) Ligacao.Desligar(dados, j.Caminho, s);
                        foreach (string s in Detalhes) Ligacao.Desligar(dados, j.Caminho, s);
                        Ligacao.Desligar(dados, j.Caminho, "UniqueId");
                        if (!j.DoElenco) Ligacao.Desligar(dados, j.Caminho, ClubeDele);
                        if (j.Pedido) foreach (string s in PedidosDe()) Ligacao.Desligar(dados, j.Caminho, s);
                        dados.Remove(ref j.Raiz);
                    }
                    if (caminhoDoJogo != null)
                    {
                        foreach (string s in Ocupado) Ligacao.Desligar(dados, caminhoDoJogo, s);
                        Ligacao.Desligar(dados, caminhoDoJogo, NomeDoSave);
                        Ligacao.Desligar(dados, caminhoDoJogo, DataDeHoje);
                        Ligacao.Desligar(dados, caminhoDoJogo, Elenco);
                        DesligarEstadio();
                        DesligarClube();
                        dados.Remove(ref raizDoJogo);
                    }
                }
            }
            catch (Exception e) { Plugin.Registro.LogWarning("Ao fechar: " + e.Message); }
            // A procura usa a memoria em outra thread: so solta quando ela terminou.
            if (memoria != null && memoria.Parada) memoria.Fechar();
            memoria = null;
            caminhoDoJogo = null;
            barreiras.Clear();
            todos.Clear();
            achados.Clear();
            lista.Clear();
            indices.Clear();
            ZerarAnalise();
            ZerarComissao();
            ZerarClubes();
            ZerarBusca();
            ZerarReforcos();
            ZerarComparacao();
            atual = null;
        }

        // Camada invisivel sobre a interface do jogo, para o clique no editor nao acertar o que esta atras.
        private void PorBarreiras()
        {
            var paineis = new HashSet<IntPtr>();
            foreach (UIDocument d in Resources.FindObjectsOfTypeAll<UIDocument>())
            {
                VisualElement raiz = d == null ? null : d.rootVisualElement;
                if (raiz == null || raiz.panel == null || !paineis.Add(raiz.panel.Pointer)) continue;
                var v = new VisualElement();
                v.name = "editoringame-barreira";
                v.style.position = Position.Absolute;
                v.style.left = 0f;
                v.style.top = 0f;
                v.style.right = 0f;
                v.style.bottom = 0f;
                raiz.panel.visualTree.Add(v);
                v.BringToFront();
                barreiras.Add(v);
            }
            if (barreiras.Count == 0) Plugin.Registro.LogWarning("Sem barreira: cliques no editor tambem atingem o jogo.");
        }

        // ---------- dados ----------

        // Os itens que o jogo tem carregados incluem gente de outras telas, por isso o elenco vem do time.
        private void LerElenco()
        {
            if (elencoLido) return;
            var itens = Ligacao.Itens(dados, caminhoDoJogo, Elenco);
            if (itens != null && itens.Count > 0)
            {
                elencoLido = true;
                for (int i = 0; i < itens.Count; i++)
                {
                    PersonReference pessoa = Ligacao.Pessoa(itens[i]);
                    if (pessoa == null) continue;
                    if (indices.Add(pessoa.Index)) Adicionar(pessoa.Index, true);
                    else foreach (Jogador j in todos)
                        if (j.Indice == pessoa.Index && !j.DoElenco)
                        {
                            Ligacao.Desligar(dados, j.Caminho, ClubeDele);
                            j.DoElenco = true;
                        }
                }
                Filtrar();
            }
            else if (!verTodos && Time.realtimeSinceStartup - aberturaEm > EsperaDoElenco)
            {
                verTodos = true; // sem clube, ou o jogo nao respondeu
                Plugin.Registro.LogWarning("O jogo nao respondeu o elenco. Mostrando todos.");
            }
        }

        private void Adicionar(int indice, bool doElenco)
        {
            var j = new Jogador();
            j.Indice = indice;
            j.DoElenco = doElenco;
            j.Caminho = "editoringame_s" + sessao.ToString(CultureInfo.InvariantCulture) + "_" + todos.Count.ToString(CultureInfo.InvariantCulture);
            j.Raiz = Ligacao.Pendurar(dados, j.Caminho, new PersonReference(indice));
            foreach (string s in Ligacao.Nomes) Ligacao.Ligar(dados, this, j.Caminho, s);
            foreach (string s in Detalhes) Ligacao.Ligar(dados, this, j.Caminho, s);
            Ligacao.Ligar(dados, this, j.Caminho, "UniqueId");
            if (!doElenco) Ligacao.Ligar(dados, this, j.Caminho, ClubeDele);
            todos.Add(j);
        }

        private void Filtrar()
        {
            lista.Clear();
            if (verTodos && achadosNaBusca != null) { FiltrarBusca(); return; }
            foreach (Jogador j in achados) if (verTodos || j.DoElenco) lista.Add(j);
            lista.Sort(PorNome);
        }

        private void Juntar()
        {
            if (memoria == null || !verTodos || cursor < 0) return;
            var itens = dados.m_data;
            int fim = Math.Min(itens.Count, cursor + 1500);
            for (; cursor < fim && deFora < MaxDeFora; cursor++)
            {
                PersonReference pessoa = Ligacao.Pessoa(itens[cursor]);
                if (pessoa == null || !indices.Add(pessoa.Index)) continue;
                Adicionar(pessoa.Index, false);
                deFora++;
            }
            if (cursor >= itens.Count || deFora >= MaxDeFora) cursor = -1;
        }

        private static IEnumerable<string> PedidosDe()
        {
            for (int i = 0; i < Campos.GetLength(0); i++)
            {
                yield return "Attribute" + Campos[i, 0];
                yield return "Attribute" + Campos[i, 0] + Bindings.Separator + "PropertyValue";
            }
            for (int i = 0; i < DoGoleiro.GetLength(0); i++)
                foreach (string s in Formas(DoGoleiro[i, 0])) yield return s;
            foreach (string s in Mascaras) yield return s;
            yield return PeNoJogo;
            yield return SalarioNoJogo;
            yield return FimNoJogo;
            yield return ClubeDoContrato;
            yield return LesionadoNoJogo;
            yield return LesaoNoJogo;
            foreach (string s in PedidosDasCaracteristicas) yield return s;
            for (int i = 0; i < Fisico.GetLength(0); i++) yield return Fisico[i, 2];
            yield return NascimentoNoJogo;
        }

        private void Atualizar()
        {
            if (memoria == null) return;
            LerElenco();
            bool ordenar = false;
            foreach (Jogador j in todos)
            {
                long n;
                if (j.Nome == null)
                {
                    j.Nome = Ligacao.Nome(dados, j.Caminho);
                    ordenar |= j.Nome != null;
                }
                if (j.Detalhe == null)
                {
                    string idade = Ligacao.Texto(dados, j.Caminho, Detalhes[0]), posicao = Ligacao.Texto(dados, j.Caminho, Detalhes[1]);
                    if (!string.IsNullOrEmpty(idade) && !string.IsNullOrEmpty(posicao)) j.Detalhe = idade + " anos, " + Ligacao.Limpar(posicao);
                }
                if (j.Clube == null && !j.DoElenco)
                {
                    string clube = Ligacao.Texto(dados, j.Caminho, ClubeDele);
                    if (!string.IsNullOrEmpty(clube)) j.Clube = Ligacao.Limpar(clube);
                }
                if (j.Uid == 0 && Ligacao.Numero(dados, j.Caminho, "UniqueId", out n) && n > 0 && n <= uint.MaxValue) j.Uid = (uint)n;
            }
            if (!memoria.Terminou) return;
            if (memoria.Erro != null) { mensagem = "Falha ao procurar na memória: " + memoria.Erro; return; }
            foreach (Jogador j in todos)
            {
                if (j.Onde != 0 || j.Uid == 0) continue;
                j.Onde = memoria.Onde(j.Uid);
                if (j.Onde == 0) continue;
                achados.Add(j);
                ordenar = true;
            }
            if (ordenar) Filtrar();
            ConferirClube();
            ConferirInstalacoes();
            ConferirEstadio();
            AtualizarComissao();
            Verificar();
            if (!enderecosPostos && lista.Count > 0)
            {
                enderecosPostos = true;
                mensagem = Dica();
                Plugin.Registro.LogInfo("Jogadores na memoria: " + memoria.Quantos + " (repetidos: " + memoria.QuantosRepetidos + "), na lista: " + lista.Count + ", clubes: " + memoria.QuantosClubes + ", comissao: " + memoria.QuantosNaComissao);
            }
            else if (lista.Count == 0 && verTodos && !nosReforcos && cursor < 0 && achadosNaBusca == null) mensagem = noClube ? "" : "Digite o nome do jogador.";
            if (atual == null) return;
            ConferirPosicoes(atual);
            ConferirPes(atual);
            ConferirGoleiro(atual);
            ConferirFisico(atual);
            ConferirContrato(atual);
            ConferirCaracteristicas(atual);
            ConferirLesao(atual);
            if (atual.Bloqueio != null) Conferir(atual);
        }

        [HideFromIl2Cpp]
        private static int PorNome(Jogador a, Jogador b)
        {
            return string.Compare(a.Nome ?? "\uFFFF", b.Nome ?? "\uFFFF", StringComparison.CurrentCultureIgnoreCase);
        }

        [HideFromIl2Cpp]
        private void Escolher(Jogador j)
        {
            atual = j;
            ZerarTransferencia();
            j.Novos.Clear();
            j.NovosDoContrato.Clear();
            j.Contrato = null;
            j.SemCondicao = false;
            j.Lesoes = null;
            j.BloqueioLesao = "Conferindo com o jogo...";
            j.NoJogo.Clear();
            j.Bloqueio = j.BloqueioPosicoes = j.BloqueioPes = j.BloqueioGoleiro = j.BloqueioFisico = j.BloqueioContrato = j.BloqueioCaracteristicas = "Conferindo com o jogo...";
            j.PedidoEm = Time.realtimeSinceStartup;
            j.NaMemoria = memoria.AindaEh(j.Uid, j.Onde) ? memoria.LerAtributos(j.Onde) : null;
            if (!j.Pedido)
            {
                j.Pedido = true;
                foreach (string s in PedidosDe()) Ligacao.Ligar(dados, this, j.Caminho, s);
            }
        }

        // So libera a edicao se o que esta na memoria for o que o jogo mostra.
        [HideFromIl2Cpp]
        private void Conferir(Jogador j)
        {
            if (j.NaMemoria == null) { j.Bloqueio = "Jogador não encontrado na memória. Feche e abra o editor."; return; }
            for (int i = 0; i < Campos.GetLength(0); i++)
            {
                string c = Campos[i, 0];
                int menor, maior;
                if (!j.NoJogo.ContainsKey(c) && FaixaNoJogo(j.Caminho, c, out menor, out maior)) j.NoJogo[c] = Bate(j, c, menor, maior);
            }
            bool tempo = Time.realtimeSinceStartup - j.PedidoEm > 5f;
            if (j.NoJogo.Count < Campos.GetLength(0) && !tempo) return;
            int diferentes = 0;
            foreach (bool bate in j.NoJogo.Values) if (!bate) diferentes++;
            if (!j.DoElenco && diferentes == 0) j.Bloqueio = ConferirDeFora(j);
            else if (j.NoJogo.Count < MinConferidos && diferentes == 0)
                j.Bloqueio = "O jogo só mostra " + j.NoJogo.Count + " atributos deste jogador. Sem conferência, não edito.";
            else if (diferentes > 0)
                j.Bloqueio = diferentes + " atributos não batem com o jogo. Edição bloqueada.";
            else j.Bloqueio = null;
        }

        // De quem nao foi bem observado o jogo mostra faixas, ou nada. O UID ja foi conferido; alem dele, a altura e as
        // posicoes o jogo diz de todos, e tem de bater. Null se pode editar.
        [HideFromIl2Cpp]
        private static string ConferirDeFora(Jogador j)
        {
            if (!j.NaMemoria.ContainsKey("Altura") || !j.NaMemoria.ContainsKey("PosST")) return "Sem o mapa extra, só edito jogadores do seu elenco.";
            if (j.BloqueioFisico != null) return j.BloqueioFisico;
            return j.BloqueioPosicoes;
        }

        // Um numero, ou a faixa que o jogo mostra de quem nao foi bem observado.
        private bool FaixaNoJogo(string caminho, string campo, out int menor, out int maior)
        {
            foreach (string s in Formas(campo))
                if (Busca.Faixa(Ligacao.Texto(dados, caminho, s), out menor, out maior)) return true;
            menor = maior = 0;
            return false;
        }

        // O valor da memoria esta no que o jogo mostra. Vale tambem o de antes da nossa edicao: o jogo so a mostra depois que o dia passa.
        [HideFromIl2Cpp]
        private bool Bate(Jogador j, string campo, int menor, int maior)
        {
            int agora = Memoria.Exibido(j.NaMemoria[campo]), antes = Memoria.Exibido(AntesDaEdicao(j, campo, j.NaMemoria[campo]));
            return (agora >= menor && agora <= maior) || (antes >= menor && antes <= maior);
        }

        [HideFromIl2Cpp]
        private void ComecarVerificacao(Jogador j, Mudanca m)
        {
            PararVerificacao();
            var v = new Verificacao { Quem = j, Campo = m.Atributo, Antigo = Memoria.Exibido(m.Antes), Novo = Memoria.Exibido(m.Depois) };
            v.Caminho = "editoringame_v" + (++verificacoes).ToString(CultureInfo.InvariantCulture);
            v.Inicio = Time.realtimeSinceStartup;
            v.Raiz = Ligacao.Pendurar(dados, v.Caminho, new PersonReference(j.Indice));
            foreach (string s in Formas(v.Campo)) Ligacao.Ligar(dados, this, v.Caminho, s);
            verificacao = v;
        }

        private static string[] Formas(string campo)
        {
            return new[] { "Attribute" + campo, "Attribute" + campo + Bindings.Separator + "PropertyValue" };
        }

        // 0 = ainda sem resposta.
        private int Mostrado(string caminho, string campo)
        {
            long n;
            foreach (string s in Formas(campo))
                if (Ligacao.Numero(dados, caminho, s, out n) && n >= 1 && n <= 20) return (int)n;
            return 0;
        }

        private void Verificar()
        {
            Verificacao v = verificacao;
            if (v == null || Time.realtimeSinceStartup - v.Inicio < Etapas[v.Etapa]) return;
            int novo = Mostrado(v.Caminho, v.Campo), velho = Mostrado(v.Quem.Caminho, v.Campo);
            Dictionary<string, int> agora = memoria.AindaEh(v.Quem.Uid, v.Quem.Onde) ? memoria.LerAtributos(v.Quem.Onde) : null;
            Plugin.Registro.LogInfo("Verificacao " + Etapas[v.Etapa] + "s UID " + v.Quem.Uid + " " + v.Campo + ": memoria=" +
                (agora == null ? "?" : agora[v.Campo].ToString(CultureInfo.InvariantCulture)) + " pergunta nova=" + novo + " pergunta antiga=" + velho + " esperado=" + v.Novo);
            if (agora != null && Memoria.Exibido(agora[v.Campo]) != v.Novo)
                mensagem = "O jogo desfez a mudança.";
            else if (novo == v.Novo)
                mensagem = "Gravado, e o jogo já mostra " + novo + ". Salve o jogo para manter.";
            else if (++v.Etapa < Etapas.Length) { mensagem = "Gravado. Conferindo se o jogo mostra..."; return; }
            else mensagem = "Gravado. O valor novo aparece no jogo depois que você passar o dia.";
            PararVerificacao();
        }

        private void PararVerificacao()
        {
            Verificacao v = verificacao;
            verificacao = null;
            if (v == null || dados == null) return;
            foreach (string s in Formas(v.Campo)) Ligacao.Desligar(dados, v.Caminho, s);
            dados.Remove(ref v.Raiz);
        }

        private string JogoOcupado()
        {
            for (int i = 0; i < Ocupado.Length; i++)
            {
                string v = Ligacao.Texto(dados, caminhoDoJogo, Ocupado[i]);
                v = v == null ? "" : v.ToLowerInvariant();
                if (v == "false" || v == "0") continue;
                return v == "true" || v == "1" ? Motivos[i] : "não consegui confirmar que o jogo está parado (" + Ocupado[i] + ")";
            }
            return null;
        }

        [HideFromIl2Cpp]
        private void Aplicar(Jogador j, Dictionary<string, int> alvo)
        {
            if (j.Bloqueio != null) return;
            string ocupado = JogoOcupado();
            if (ocupado != null) { mensagem = "Não gravei: " + ocupado + "."; return; }
            List<Mudanca> mudancas = Diferencas(j.NaMemoria, alvo);
            if (mudancas.Count == 0) { mensagem = "Nada para gravar."; return; }
            if (!TemCopia(delegate { Aplicar(j, alvo); })) return;
            GuardarDesvio(j);
            GuardarQuantidade(j);
            string erro = memoria.Gravar(j.Uid, j.Onde, mudancas);
            if (erro != null)
            {
                mensagem = "Não gravei: " + erro + ".";
                Plugin.Registro.LogWarning("UID " + j.Uid + ": " + erro);
                return;
            }
            Registrar(originais, j.Uid, j.Nome ?? "?", mudancas);
            j.NaMemoria = memoria.LerAtributos(j.Onde);
            j.Novos.Clear();
            PararVerificacao();
            mensagem = "Gravado. Confira no jogo depois que você passar o dia.";
            foreach (Mudanca m in mudancas)
                if ((memoria.Mapa.Atributos.ContainsKey(m.Atributo) || EhDoGoleiro(m.Atributo)) && Memoria.Exibido(m.Antes) != Memoria.Exibido(m.Depois))
                {
                    ComecarVerificacao(j, m);
                    mensagem = "Gravado. Conferindo se o jogo mostra...";
                    break;
                }
        }

        [HideFromIl2Cpp]
        private static List<Mudanca> Diferencas(Dictionary<string, int> atual, Dictionary<string, int> alvo)
        {
            var mudancas = new List<Mudanca>();
            foreach (KeyValuePair<string, int> v in alvo)
                if (atual[v.Key] != v.Value) mudancas.Add(new Mudanca { Atributo = v.Key, Antes = atual[v.Key], Depois = v.Value });
            return mudancas;
        }

        // Guarda os valores originais para o desfazer e anota a edicao no log e em edicoes.log.
        [HideFromIl2Cpp]
        private static void Registrar(Dictionary<uint, Dictionary<string, Mudanca>> guardados, uint uid, string nome, List<Mudanca> mudancas)
        {
            Guardado.Registrar(guardados, uid, mudancas);
            Gravador.Anotar(nome, uid, mudancas);
        }

        // ---------- desenho ----------

        private void OnGUI()
        {
            if (!aberto) return;
            bool pintando = Event.current.type == EventType.Repaint;
            Matrix4x4 antes = GUI.matrix;
            try
            {
                float e = Escala();
                GUI.matrix = Matrix4x4.Scale(new Vector3(e, e, 1f));
                Desenhar();
            }
            catch (Exception ex)
            {
                Plugin.Registro.LogError(ex);
                Fechar();
            }
            GUI.matrix = antes;
            if (pintando) clicou = false;
        }

        private bool Botao(float x, float y, float largura, string texto)
        {
            var r = new Rect(x, y, largura, 24);
            GUI.Box(r, texto);
            if (!clicou || Event.current.type != EventType.Repaint || !r.Contains(clique)) return false;
            clicou = false;
            return true;
        }

        // Com nome repetido na lista, idade e posicao dizem quem e quem.
        [HideFromIl2Cpp]
        private string Rotulo(Jogador j)
        {
            if (j.Nome == null) return j.Uid.ToString(CultureInfo.InvariantCulture);
            if (j.Detalhe != null)
                foreach (Jogador o in lista)
                    if (o != j && o.Nome == j.Nome) return j.Nome + ", " + j.Detalhe;
            return j.Nome;
        }

        private string Dica()
        {
            if (naAnalise) return "Desempenho nesta temporada. Esta aba só mostra, não muda nada.";
            if (naComissao) return "Quem trabalha no " + QueClube() + ". Escolha uma pessoa e mude os valores.";
            if (nosReforcos && !noClube) return "Buscador de reforços: escolha os filtros.";
            if (comparando && !noClube) return par[0] == null ? "Escolha na lista o primeiro jogador." : par[1] == null ? "Escolha na lista o segundo jogador." : "Comparação de dois jogadores. Só mostra, não muda nada.";
            return noClube ? "Mude os valores e clique em Gravar mudanças." : verTodos ? "Digite pelo menos 3 letras do nome. Vale qualquer jogador do save." : "Escolha um jogador. Antes de gravar, o editor copia o seu save.";
        }

        private void Desenhar()
        {
            var janela = new Rect(60, 60, 1130, 680);
            for (int i = 0; i < 5; i++) GUI.Box(janela, ""); // varias camadas para escurecer o fundo
            GUI.Label(new Rect(80, 70, 540, 40), "EDITOR IN-GAME " + Plugin.Versao.Substring(0, 4) + "  -  " + mensagem);
            if (Botao(1080, 70, 90, "Fechar (F9)")) { Fechar(); return; }
            GUI.color = naAnalise ? Color.yellow : Color.white;
            if (Botao(630, 70, 100, "Análise")) { naAnalise = true; noClube = naComissao = false; mensagem = Dica(); }
            GUI.color = noClube || naAnalise || naComissao ? Color.white : Color.yellow;
            if (Botao(740, 70, 100, "Jogadores")) { noClube = naAnalise = naComissao = false; mensagem = Dica(); }
            GUI.color = naComissao ? Color.yellow : Color.white;
            if (Botao(850, 70, 100, "Comissão")) AbrirComissao();
            GUI.color = noClube ? Color.yellow : Color.white;
            if (Botao(960, 70, 100, "Clube")) { noClube = true; naAnalise = naComissao = false; mensagem = Dica(); }
            GUI.color = Color.white;
            if (naAnalise) { DesenharAnalise(); return; }
            if (naComissao) { DesenharComissao(); return; }
            if (noClube)
            {
                if (DesenharEscolhaDeClube()) return;
                DesenharTelasDoClube();
                if (nasInstalacoes) { if (caminhoDoClube != null) DesenharInstalacoes(); return; }
                if (caminhoDoClube != null) DesenharClube();
                if (caminhoDoEstadio != null) DesenharEstadio();
                return;
            }

            if (EscolhendoDestino()) { DesenharDestino(); return; }
            DesenharModos();
            DesenharBotaoComparar();
            if (nosReforcos) { DesenharReforcos(); return; }

            // Na busca, a primeira linha e o campo de texto.
            int porPagina = verTodos ? PorPagina - 1 : PorPagina;
            float topo = verTodos ? 144 : 110;
            if (verTodos) DesenharBusca();
            int paginas = Math.Max(1, (lista.Count + porPagina - 1) / porPagina);
            pagina = Math.Min(pagina, paginas - 1);
            for (int i = pagina * porPagina; i < Math.Min(lista.Count, (pagina + 1) * porPagina); i++)
            {
                Jogador j = lista[i];
                GUI.color = (comparando ? NoPar(j) : j == atual) ? Color.yellow : Color.white;
                if (Botao(80, topo + (i % porPagina) * 30, 230, verTodos ? ComClube(j) : Rotulo(j))) Clicar(j);
            }
            GUI.color = Color.white;
            if (paginas > 1)
            {
                if (Botao(80, 600, 60, "<") && pagina > 0) pagina--;
                GUI.Label(new Rect(165, 600, 80, 24), (pagina + 1) + " de " + paginas);
                if (Botao(250, 600, 60, ">") && pagina < paginas - 1) pagina++;
            }

            if (comparando) { DesenharComparacao(); return; }
            if (atual == null) return;
            GUI.Label(new Rect(340, 104, 280, 24), (atual.Nome ?? "") + "   UID " + atual.Uid);
            if (atual.NaMemoria != null && atual.NaMemoria.ContainsKey("CA"))
            {
                DesenharHabilidade("CA", 630, atual.Bloqueio == null);
                DesenharHabilidade("PA", 900, atual.Bloqueio == null);
            }
            DesenharTelas();
            if (tela == 5) { DesenharContrato(); return; }
            if (atual.NaMemoria != null)
            {
                if (tela == 0)
                {
                    DesenharAtributos(atual.Bloqueio == null);
                    DesenharPes(atual.Bloqueio == null);
                }
                else if (tela == 1) DesenharOcultos(atual.Bloqueio == null);
                else if (tela == 2) DesenharPosicoes(atual.Bloqueio == null);
                else if (tela == 3) DesenharGoleiro(atual.Bloqueio == null);
                else if (tela == 6) DesenharCaracteristicas(atual.Bloqueio == null);
                else DesenharFisico(atual.Bloqueio == null);
            }
            if (atual.Bloqueio != null) { GUI.Label(new Rect(340, 650, 800, 40), atual.Bloqueio); return; }
            DesenharAvisoCA();
            if (Botao(340, 655, 180, "Gravar mudanças")) Aplicar(atual, new Dictionary<string, int>(atual.Novos));
            if (Botao(530, 655, 180, "Descartar mudanças")) atual.Novos.Clear();
            Dictionary<string, int> volta = Originais(originais, atual.Uid, atual.NaMemoria);
            if (volta.Count > 0 && Botao(720, 655, 220, "Voltar aos originais")) Aplicar(atual, volta);
        }

        // So desfaz o que ainda esta como o editor deixou: em outro save, ou depois de o jogo mexer
        // no atributo, o original guardado nao vale mais.
        [HideFromIl2Cpp]
        private static Dictionary<string, int> Originais(Dictionary<uint, Dictionary<string, Mudanca>> guardados, uint uid, Dictionary<string, int> naMemoria)
        {
            return Guardado.Originais(guardados, uid, naMemoria);
        }

        private void DesenharAtributos(bool podeEditar)
        {
            for (int g = 0; g < 3; g++)
            {
                float x = 340 + g * 280;
                GUI.Label(new Rect(x, 172, 200, 24), Titulos[g]);
                for (int i = Grupos[g]; i < Grupos[g + 1]; i++)
                {
                    string c = Campos[i, 0];
                    float y = 200 + (i - Grupos[g]) * 32;
                    int bruto;
                    bool mudou = atual.Novos.TryGetValue(c, out bruto);
                    if (!mudou) bruto = atual.NaMemoria[c];
                    int valor = Memoria.Exibido(bruto);
                    GUI.color = mudou ? Color.yellow : Color.white;
                    GUI.Label(new Rect(x, y, 140, 24), Campos[i, 1]);
                    GUI.Label(new Rect(x + 178, y, 30, 24), valor.ToString(CultureInfo.InvariantCulture));
                    GUI.color = Color.white;
                    if (!podeEditar) continue;
                    if (Botao(x + 144, y, 26, "-") && valor > 1) Mudar(c, valor - 1);
                    if (Botao(x + 208, y, 26, "+") && valor < 20) Mudar(c, valor + 1);
                }
            }
        }

        private int Valor(string campo)
        {
            int v;
            return atual.Novos.TryGetValue(campo, out v) ? v : atual.NaMemoria[campo];
        }

        private void DesenharHabilidade(string campo, float x, bool podeEditar)
        {
            int valor = Valor(campo);
            GUI.color = atual.Novos.ContainsKey(campo) ? Color.yellow : Color.white;
            GUI.Label(new Rect(x, 104, 30, 24), campo);
            GUI.Label(new Rect(x + 104, 104, 36, 24), valor.ToString(CultureInfo.InvariantCulture));
            GUI.color = Color.white;
            if (!podeEditar) return;
            if (Botao(x + 30, 104, 36, "-10")) MudarHabilidade(campo, valor - 10);
            if (Botao(x + 70, 104, 28, "-1")) MudarHabilidade(campo, valor - 1);
            if (Botao(x + 142, 104, 28, "+1")) MudarHabilidade(campo, valor + 1);
            if (Botao(x + 174, 104, 36, "+10")) MudarHabilidade(campo, valor + 10);
        }

        // Entre 1 e 200, e o PA nunca abaixo do CA: subir o CA leva o PA junto; o PA para no CA.
        private void MudarHabilidade(string campo, int valor)
        {
            valor = Math.Max(1, Math.Min(200, valor));
            if (campo == "PA") valor = Math.Max(valor, Valor("CA"));
            else if (valor > Valor("PA")) Guardar("PA", valor);
            Guardar(campo, valor);
        }

        private void Guardar(string campo, int valor)
        {
            if (valor == atual.NaMemoria[campo]) atual.Novos.Remove(campo);
            else atual.Novos[campo] = valor;
        }

        private void Mudar(string campo, int valor)
        {
            // Voltou ao valor de antes: mantem o numero exato 1-100 em vez de arredondar.
            if (valor == Memoria.Exibido(atual.NaMemoria[campo])) atual.Novos.Remove(campo);
            else atual.Novos[campo] = Memoria.Bruto(valor);
        }
    }
}
