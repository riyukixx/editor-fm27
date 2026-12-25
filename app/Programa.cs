// O app: liga o servidor local e abre a tela numa janela propria, usando o Edge que ja vem no Windows.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Editor FM27")]
[assembly: System.Reflection.AssemblyProduct("Editor FM27")]
[assembly: System.Reflection.AssemblyVersion("0.9.4.0")]

namespace EditorInGame
{
    internal static class Programa
    {
        [STAThread]
        private static void Main()
        {
            bool primeiro;
            using (var vez = new Mutex(true, "EditorFM27-app", out primeiro))
            using (var abrir = new EventWaitHandle(false, EventResetMode.AutoReset, "EditorFM27-abrir"))
            {
                if (!primeiro)
                {
                    // Ja esta aberto: mostra a janela dele. Se ela nao existe, pede para ele abrir outra; se ele estava saindo, abre este.
                    if (MostrarJanela()) return;
                    abrir.Set();
                    try
                    {
                        for (int i = 0; !vez.WaitOne(300); i++) if (i == 50 || MostrarJanela()) return;
                    }
                    catch (AbandonedMutexException) { }
                    abrir.Reset();
                }
                try { Rodar(abrir); }
                catch (Exception e) { MessageBox.Show((Preferencias.Idioma(null) == "pt" ? "O app não conseguiu abrir: " : "The app couldn't open: ") + e.Message, "Editor FM27"); }
            }
        }

        private static void Rodar(EventWaitHandle abrir)
        {
            string daqui = Path.GetDirectoryName(Application.ExecutablePath);
            var fotos = new Fotos(Fotos.PastaDoFM());
            fotos.Preparar();
            var canal = new Canal("EditorInGameFM27");
            var servidor = new Servidor(canal, new MemoriaDoJogo(), daqui, fotos, new Copias(Copia.PastaDoFM(), delegate { return Process.GetProcessesByName("fm").Length > 0; }), new Refazer(canal, Refazer.PastaDoMod, delegate { return Refazer.DoProjeto(daqui); }));
            // A chave vai depois do #, que o navegador nunca manda para fora da janela.
            string url = servidor.Endereco + "#" + servidor.Chave, edge = Edge();
            if (edge == null)
            {
                Process.Start(url);
                Thread.Sleep(15000);
                EsperarSilencio(servidor);
                return;
            }
            // Pasta propria: a janela nao mistura com o Edge do usuario, e o processo dura o que a janela durar.
            string pasta = Path.Combine(daqui, "janela");
            // O processo que abre a janela pode passar ela para outro e sair. Quem diz se ela existe e o Edge desta pasta estar vivo.
            Action janela = delegate
            {
                // Um Edge que ainda esta fechando engoliria a janela nova.
                for (int i = 0; i < 50 && Viva(pasta); i++) Thread.Sleep(200);
                Process.Start(edge, "--app=\"" + url + "\" --user-data-dir=\"" + pasta + "\" --window-size=1320,860 --no-first-run --no-default-browser-check --disable-background-mode --disable-sync --disable-extensions").Dispose();
                for (int i = 0; i < 75 && !Viva(pasta); i++) Thread.Sleep(200);
            };
            janela();
            while (Viva(pasta)) if (abrir.WaitOne(300) && !MostrarJanela()) janela();
            servidor.Parar();
        }

        /// O Edge segura um arquivo na pasta dele enquanto esta aberto, e o apaga ao sair.
        private static bool Viva(string pasta)
        {
            string trava = Path.Combine(pasta, "lockfile");
            if (!File.Exists(trava)) return false;
            try { using (File.Open(trava, FileMode.Open, FileAccess.Read, FileShare.None)) return false; } // sobrou de uma queda
            catch (FileNotFoundException) { return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        private delegate bool Visita(IntPtr janela, IntPtr nada);
        [DllImport("user32.dll")] private static extern bool EnumWindows(Visita visita, IntPtr nada);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr janela, StringBuilder texto, int maximo);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr janela, out uint processo);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr janela);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr janela);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr janela, int como);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr janela);

        /// Traz a janela do app para a frente. Falso se ela nao existe.
        private static bool MostrarJanela()
        {
            IntPtr achada = IntPtr.Zero;
            EnumWindows(delegate(IntPtr j, IntPtr nada)
            {
                var t = new StringBuilder(64);
                uint dono;
                if (!IsWindowVisible(j) || GetWindowText(j, t, 64) == 0 || t.ToString() != "Editor FM27") return true;
                GetWindowThreadProcessId(j, out dono);
                try { using (Process p = Process.GetProcessById((int)dono)) if (p.ProcessName != "msedge") return true; }
                catch (ArgumentException) { return true; } // fechou agora
                achada = j;
                return false;
            }, IntPtr.Zero);
            if (achada == IntPtr.Zero) return false;
            if (IsIconic(achada)) ShowWindow(achada, 9);
            SetForegroundWindow(achada);
            return true;
        }

        private static void EsperarSilencio(Servidor s)
        {
            while ((DateTime.UtcNow - s.UltimoPedido).TotalSeconds < 90) Thread.Sleep(2000);
        }

        private static string Edge()
        {
            foreach (var p in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
            {
                string e = Path.Combine(Environment.GetFolderPath(p), @"Microsoft\Edge\Application\msedge.exe");
                if (File.Exists(e)) return e;
            }
            return null;
        }
    }
}
