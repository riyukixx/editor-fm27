// O botao que refaz os mapas quando o FM atualiza. Quem mede e _tools\refazer_mapas.py; aqui se chama e se acompanha.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace EditorInGame
{
    internal class Refazer
    {
        // O arquivo, o nome na tela e o que dizer quando ele falta e nao depende so de rodar de novo. A ordem e a de fazer.
        private static readonly string[][] Lista =
        {
            new[] { "mapa.json", "Atributos, CA e PA", "" }, new[] { "mapa-clube.json", "Dinheiro do clube", "" },
            new[] { "mapa-extra.json", "Ocultos, posições, físico e contrato", "" }, new[] { "mapa-estadio.json", "Estádio", "" },
            new[] { "mapa-caracteristicas.json", "Características", "" }, new[] { "mapa-comissao.json", "Comissão técnica", "" },
            new[] { "mapa-instalacoes.json", "Reputação e instalações", "" }, new[] { "mapa-transferencia.json", "Transferência", "" },
            new[] { "mapa-fornada.json", "Base", "Só dá para refazer num save a umas três semanas da fornada da base, com o relatório da base já pronto." },
            new[] { "mapa-veteranos.json", "Jogadores de 30 anos ou mais", "Precisa de um save que já passou de uma temporada para outra." },
            new[] { "mapa-contrato.json", "Bônus e cláusulas", "" }, new[] { "mapa-mercado.json", "Mercado, valor e prêmios", "" },
            new[] { "mapa-ca.json", "Aviso de CA", "Precisa de dois saves diferentes: depois deste, carregue outro e refaça o que falta." },
            new[] { Treino, "Treino", "O botão não refaz este. Ele precisa ser refeito à mão." }
        };
        private const string Treino = "mapa-treino.json", Comando = @"_tools\refazer_mapas.py", Python = @"python\python.exe";
        // Um mapa aprovado pode ter uma parte de fora, por falta de prova no save em que foi feito.
        private static readonly Regex SemParte = new Regex("\"habilidade\"\\s*:\\s*null|\"sem_prova\"\\s*:\\s*\\[\\s*\"");
        private const string DicaDaParte = "Num save de um clube maior o botão completa o que falta.";
        private static readonly Regex Versao = new Regex("\"build\"\\s*:\\s*\"([^\"]+)\"");

        private readonly Canal canal;
        private readonly Func<string> pastaDoMod;
        private readonly Func<ProcessStartInfo> comando;
        private readonly object trava = new object();
        private readonly Dictionary<string, string[]> passos = new Dictionary<string, string[]>(); // mapa -> estado e motivo
        private Process rodando;
        private DateTime inicio;
        private bool cancelado;
        private string build = "", fim = "", erro = "", sobra = "";

        /// comando: como chamar o que mede, ou null se o projeto nao esta neste PC.
        public Refazer(Canal canal, Func<string> pastaDoMod, Func<ProcessStartInfo> comando)
        {
            this.canal = canal;
            this.pastaDoMod = pastaDoMod;
            this.comando = comando;
        }

        /// Onde o mod esta instalado, pelo FM que esta aberto. Null se nao der para saber.
        public static string PastaDoMod()
        {
            try
            {
                Process[] fm = Process.GetProcessesByName("fm");
                return fm.Length == 1 ? Path.Combine(Path.GetDirectoryName(fm[0].MainModule.FileName), @"BepInEx\plugins\EditorInGame") : null;
            }
            catch (Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        /// No pacote, o comando e o Python dele ficam na pasta medidor, ao lado do app. No projeto, sobe pelas pastas ate achar.
        public static ProcessStartInfo DoProjeto(string daqui)
        {
            string medidor = Path.Combine(daqui, "medidor"), python = Path.Combine(medidor, Python), dele = Path.Combine(medidor, Comando);
            if (File.Exists(python) && File.Exists(dele)) return new ProcessStartInfo(python, "-u \"" + dele + "\" --app") { WorkingDirectory = medidor };
            for (var p = new DirectoryInfo(daqui); p != null; p = p.Parent)
            {
                string a = Path.Combine(p.FullName, Comando);
                if (File.Exists(a)) return new ProcessStartInfo("py.exe", "-3.12 -u \"" + a + "\" --app") { WorkingDirectory = p.FullName };
            }
            return null;
        }

        public object Estado()
        {
            lock (trava)
            {
                bool vivo = rodando != null;
                if (!vivo) build = canal.Perguntar(new[] { "ola" })["build"];
                string pasta = pastaDoMod();
                var linhas = new List<object>();
                int faltam = 0, daParaFazer = 0;
                foreach (string[] l in Lista)
                {
                    string estado = pasta == null ? "" : DaVersao(Path.Combine(pasta, l[0]));
                    if (estado != "ok") { faltam++; if (l[0] != Treino) daParaFazer++; }
                    string[] passo;
                    passos.TryGetValue(l[0], out passo);
                    linhas.Add(Paineis.D("nome", l[1], "estado", estado, "dica", estado == "ok" ? "" : estado == "parte" ? DicaDaParte : l[2], "passo", passo == null ? "" : passo[0], "motivo", passo == null ? "" : passo[1]));
                }
                return Paineis.D("linhas", linhas, "faltam", faltam, "pode", !vivo && pasta != null && daParaFazer > 0 && comando() != null, "temComando", comando() != null,
                    "rodando", vivo, "segundos", vivo ? (int)(DateTime.UtcNow - inicio).TotalSeconds : 0, "fim", fim, "erro", erro);
            }
        }

        private string DaVersao(string arquivo)
        {
            if (!File.Exists(arquivo)) return "falta";
            string t = File.ReadAllText(arquivo);
            Match m = Versao.Match(t);
            return !m.Success || m.Groups[1].Value != build ? "velho" : SemParte.IsMatch(t) ? "parte" : "ok";
        }

        /// Solta a ligacao com o mod, porque duas das medidas falam com ele pelo mesmo caminho, e comeca.
        public object Comecar()
        {
            lock (trava)
            {
                if (rodando != null) return Estado();
                ProcessStartInfo c = comando();
                if (c == null) throw new Recusa("não achei a pasta medidor, que vem junto com o app");
                build = canal.Perguntar(new[] { "ola" })["build"];
                string mod = pastaDoMod();
                if (mod == null) throw new Recusa("não achei a pasta do FM");
                c.EnvironmentVariables["EDITOR_FM_PASTA"] = Path.GetFullPath(Path.Combine(mod, @"..\..\.."));
                c.UseShellExecute = false;
                c.CreateNoWindow = c.RedirectStandardInput = c.RedirectStandardOutput = c.RedirectStandardError = true;
                c.StandardOutputEncoding = c.StandardErrorEncoding = Encoding.UTF8;
                passos.Clear();
                fim = erro = sobra = "";
                cancelado = false;
                inicio = DateTime.UtcNow;
                canal.Emprestar("os mapas estão sendo refeitos. Espere terminar");
                Process p;
                try { p = Process.Start(c); }
                catch (Win32Exception) { canal.Devolver(); throw new Recusa("falta o Python 3.12 neste PC"); }
                rodando = p;
                p.ErrorDataReceived += delegate(object de, DataReceivedEventArgs l) { Linha(l.Data); };
                p.OutputDataReceived += delegate(object de, DataReceivedEventArgs l) { Linha(l.Data); };
                p.BeginErrorReadLine();
                p.BeginOutputReadLine();
                var t = new Thread(delegate() { Esperar(p); });
                t.IsBackground = true;
                t.Start();
                return Estado();
            }
        }

        // O andamento vem em linhas "@ TAB mapa TAB estado TAB motivo". O resto so interessa se ele quebrar.
        private void Linha(string linha)
        {
            if (string.IsNullOrEmpty(linha)) return;
            string[] p = linha.Split('\t');
            lock (trava)
                if (p[0] != "@" || p.Length != 4) sobra = linha;
                else if (p[2] == "erro") erro = p[3];
                else passos[p[1]] = new[] { p[2], p[3] };
        }

        private void Esperar(Process p)
        {
            p.WaitForExit();
            lock (trava)
            {
                int passou = 0, resto = 0;
                foreach (string[] x in passos.Values) if (x[0] == "passou") passou++; else resto++;
                if (cancelado)
                {
                    fim = "Cancelado. O que já tinha passado fica guardado: da próxima vez ele continua dali.";
                    passos.Clear();
                }
                else if (erro.Length == 0 && p.ExitCode != 0 && passos.Count == 0) erro = "O comando parou: " + sobra;
                else if (erro.Length == 0)
                    fim = passou == 0 && resto > 0 ? "Nenhum mapa passou na conferência. Nada mudou." : (resto == 0 ? "Pronto. " : "Pronto, menos o que está marcado abaixo. ") + "Feche e abra o FM para a edição usar os mapas novos.";
                p.Dispose();
                rodando = null;
                canal.Devolver();
            }
        }

        /// O comando para quando a entrada dele fecha.
        public object Parar()
        {
            lock (trava)
                if (rodando != null)
                {
                    cancelado = true;
                    try { rodando.StandardInput.Close(); } catch (IOException) { }
                }
            return Paineis.D("parou", true);
        }
    }
}
