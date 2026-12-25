// Editor in-game para o FM27. F9 abre o editor (Editor.cs).
// Este arquivo tem o plugin e a coleta (F10), usada para mapear a memoria. A coleta so le.
// Escrito em C# 5 para compilar com o csc.exe do Windows (ver _shared/regras.md).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditorInGame
{
    [BepInPlugin("local.editoringame", "Editor in-game", Plugin.Versao)]
    public class Plugin : BasePlugin
    {
        internal const string Versao = "0.27.0";
        internal static ManualLogSource Registro;

        public override void Load()
        {
            Registro = Log;
            AddComponent<Painel>();
            AddComponent<Editor>();
            AddComponent<Perguntas>();
            AddComponent<Ponte>();
            Log.LogInfo("Editor in-game " + Versao + ". F9 abre o editor, F10 colhe amostra.");
        }

        // Identifica a versao pelo cabecalho do game_plugin.dll: data de compilacao + tamanho.
        internal static string VersaoDoJogo()
        {
            string raiz = Path.Combine(Paths.GameRootPath, "fm_Data", "Plugins");
            foreach (string f in Directory.GetFiles(raiz, "game_plugin.dll", SearchOption.AllDirectories))
            {
                using (var r = new BinaryReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                {
                    r.BaseStream.Position = 0x3C;
                    int pe = r.ReadInt32();
                    r.BaseStream.Position = pe + 8;
                    return "gp-" + r.ReadUInt32().ToString("x8", CultureInfo.InvariantCulture) + "-" + r.BaseStream.Length;
                }
            }
            return "desconhecida";
        }
    }

    /// Uma pessoa vista na tela e os valores que o jogo informou sobre ela.
    internal class Pessoa
    {
        public int Indice;
        public uint Uid;
        public Bindings.Key Raiz;
        public string Caminho;
        public readonly Dictionary<string, int> Valores = new Dictionary<string, int>();
    }

    public class Painel : MonoBehaviour
    {
        public Painel(IntPtr p) : base(p) { }

        private enum Fase { Parado, Juntando, Pedindo, Esperando, Varrendo }

        private const int MaxPessoas = 30;
        private const int MinPessoas = 10;
        private const int ItensPorQuadro = 1500;
        private const float EsperaMaxima = 20f;

        private static readonly string[] Atributos =
        {
            "Corners", "Crossing", "Dribbling", "Finishing", "FirstTouch", "FreeKicks", "Heading",
            "LongShots", "LongThrows", "Marking", "Passing", "PenaltyTaking", "Tackling", "Technique",
            "Aggression", "Anticipation", "Bravery", "Composure", "Concentration", "Decisions",
            "Determination", "Flair", "Leadership", "Movement", "Positioning", "Teamwork", "Vision",
            "WorkRate", "Acceleration", "Agility", "Balance", "JumpingReach", "NaturalFitness",
            "Pace", "Stamina", "Strength"
        };

        private bool aberto;
        private Fase fase = Fase.Parado;
        private string mensagem = "Abra a tela do seu elenco e aperte F10.";
        private int cursor;
        private float inicioEspera;
        private readonly List<Pessoa> pessoas = new List<Pessoa>();
        private readonly HashSet<int> indices = new HashSet<int>();
        private Bindings dados;
        private Varredura varredura;

        private void Update()
        {
            try
            {
                Keyboard teclado = Keyboard.current;
                if (teclado != null)
                {
                    if (teclado.f10Key.wasPressedThisFrame && fase == Fase.Parado)
                    {
                        if (aberto) aberto = false; else Comecar();
                    }
                }
                Avancar();
            }
            catch (Exception e)
            {
                Falhar("Erro: " + e.Message);
                Plugin.Registro.LogError(e);
            }
        }

        private void OnGUI()
        {
            if (!aberto) return;
            GUI.Box(new Rect(20, 20, 460, 130), "Editor in-game - coleta de amostra");
            GUI.Label(new Rect(35, 50, 430, 50), mensagem);
            GUI.Label(new Rect(35, 110, 430, 25), "F10 fecha este aviso");
        }

        private void Comecar()
        {
            aberto = true;
            dados = GameSubsystems.GetOptional<BindingSubsystem>();
            if (dados == null) { Falhar("O jogo ainda nao terminou de carregar."); return; }
            pessoas.Clear();
            indices.Clear();
            cursor = 0;
            fase = Fase.Juntando;
            Dizer("Procurando jogadores na tela...");
        }

        private void Avancar()
        {
            switch (fase)
            {
                case Fase.Juntando: Juntar(); break;
                case Fase.Pedindo: Pedir(); break;
                case Fase.Esperando: Esperar(); break;
                case Fase.Varrendo:
                    if (varredura.Terminou)
                    {
                        fase = Fase.Parado;
                        if (varredura.Erro != null) Falhar("Falha na varredura: " + varredura.Erro);
                        else Dizer("Amostra pronta: " + varredura.Achados + " trechos em " + varredura.Pasta);
                    }
                    else mensagem = "Lendo a memoria... " + varredura.MegasLidos + " MB";
                    break;
            }
        }

        // 1. Junta as pessoas que a interface esta exibindo agora.
        private void Juntar()
        {
            var lista = dados.m_data;
            int fim = Math.Min(lista.Count, cursor + ItensPorQuadro);
            for (; cursor < fim && pessoas.Count < MaxPessoas; cursor++)
            {
                PersonReference pessoa = Ligacao.Pessoa(lista[cursor]);
                if (pessoa == null || !indices.Add(pessoa.Index)) continue;
                pessoas.Add(new Pessoa { Indice = pessoa.Index });
            }
            if (cursor < lista.Count && pessoas.Count < MaxPessoas) return;

            if (pessoas.Count < MinPessoas)
            {
                Falhar("So achei " + pessoas.Count + " pessoas. Abra a tela do elenco e tente de novo.");
                return;
            }
            cursor = 0;
            fase = Fase.Pedindo;
        }

        // 2. Pede ao jogo UID e atributos, duas pessoas por quadro.
        private void Pedir()
        {
            int fim = Math.Min(pessoas.Count, cursor + 2);
            for (; cursor < fim; cursor++)
            {
                Pessoa p = pessoas[cursor];
                p.Caminho = "editoringame_p" + cursor.ToString(CultureInfo.InvariantCulture);
                p.Raiz = Ligacao.Pendurar(dados, p.Caminho, new PersonReference(p.Indice));
                foreach (string sub in Pedidos()) Ligacao.Ligar(dados, this, p.Caminho, sub);
            }
            Dizer("Lendo atributos: " + cursor + " de " + pessoas.Count);
            if (cursor < pessoas.Count) return;
            inicioEspera = Time.realtimeSinceStartup;
            fase = Fase.Esperando;
        }

        // O atributo pode vir como numero ou dentro de um objeto com PropertyValue.
        private static IEnumerable<string> Pedidos()
        {
            yield return "UniqueId";
            foreach (string a in Atributos)
            {
                yield return "Attribute" + a;
                yield return "Attribute" + a + Bindings.Separator + "PropertyValue";
            }
        }

        // 3. Espera as respostas; segue quando todos chegaram ou o tempo acabou.
        private void Esperar()
        {
            if (Time.frameCount % 30 != 0) return;
            int completas = 0;
            foreach (Pessoa p in pessoas)
            {
                long n;
                if (p.Uid == 0 && Ligacao.Numero(dados, p.Caminho, "UniqueId", out n) && n > 0 && n <= uint.MaxValue) p.Uid = (uint)n;
                foreach (string a in Atributos)
                {
                    if (p.Valores.ContainsKey(a)) continue;
                    if ((Ligacao.Numero(dados, p.Caminho, "Attribute" + a, out n) && n >= 1 && n <= 20) ||
                        (Ligacao.Numero(dados, p.Caminho, "Attribute" + a + Bindings.Separator + "PropertyValue", out n) && n >= 1 && n <= 20))
                        p.Valores[a] = (int)n;
                }
                if (p.Uid != 0 && p.Valores.Count == Atributos.Length) completas++;
            }
            mensagem = "Respostas do jogo: " + completas + " de " + pessoas.Count;
            bool acabou = Time.realtimeSinceStartup - inicioEspera > EsperaMaxima;
            if (completas < pessoas.Count && !acabou) return;

            var boas = new List<Pessoa>();
            int comUid = 0;
            foreach (Pessoa p in pessoas)
            {
                if (p.Uid != 0) comUid++;
                if (p.Uid != 0 && p.Valores.Count >= 20) boas.Add(p);
            }
            Plugin.Registro.LogInfo("Pessoas: " + pessoas.Count + ", com UID: " + comUid + ", com atributos: " + boas.Count);
            Limpar();
            if (boas.Count < MinPessoas)
            {
                Falhar("O jogo respondeu " + comUid + " UIDs e " + boas.Count + " jogadores com atributos. Minimo: " + MinPessoas + ".");
                return;
            }
            string pasta = Path.Combine(Paths.BepInExRootPath, "editoringame",
                "amostra-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(pasta);
            File.WriteAllText(Path.Combine(pasta, "pessoas.json"), EmJson(boas), new UTF8Encoding(false));
            var uids = new List<uint>();
            foreach (Pessoa p in boas) uids.Add(p.Uid);
            varredura = new Varredura(pasta, uids, System.Diagnostics.Process.GetCurrentProcess().Id);
            varredura.Iniciar();
            fase = Fase.Varrendo;
        }

        private void Limpar()
        {
            if (dados == null) return;
            foreach (Pessoa p in pessoas)
            {
                if (p.Caminho == null) continue;
                try
                {
                    foreach (string sub in Pedidos()) Ligacao.Desligar(dados, p.Caminho, sub);
                    dados.Remove(ref p.Raiz);
                }
                catch (Exception e) { Plugin.Registro.LogWarning("Limpeza: " + e.Message); }
                p.Caminho = null;
            }
        }

        private static string EmJson(List<Pessoa> lista)
        {
            var s = new StringBuilder();
            s.Append("{\n  \"build\": \"").Append(Plugin.VersaoDoJogo()).Append("\",\n  \"pessoas\": [\n");
            for (int i = 0; i < lista.Count; i++)
            {
                s.Append("    {\"indice\": ").Append(lista[i].Indice).Append(", \"uid\": ").Append(lista[i].Uid).Append(", \"atributos\": {");
                bool primeiro = true;
                foreach (KeyValuePair<string, int> v in lista[i].Valores)
                {
                    if (!primeiro) s.Append(", ");
                    primeiro = false;
                    s.Append('"').Append(v.Key).Append("\": ").Append(v.Value);
                }
                s.Append("}}").Append(i + 1 < lista.Count ? ",\n" : "\n");
            }
            return s.Append("  ]\n}\n").ToString();
        }

        private void Dizer(string texto)
        {
            if (texto == mensagem) return;
            mensagem = texto;
            Plugin.Registro.LogInfo(texto);
        }

        private void Falhar(string texto)
        {
            Limpar();
            fase = Fase.Parado;
            mensagem = texto;
            Plugin.Registro.LogWarning(texto);
        }
    }
}
