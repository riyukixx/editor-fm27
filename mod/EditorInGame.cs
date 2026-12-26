// O mod do Editor FM27: carrega a ponte que conversa com o app.
// Escrito em C# 5 para compilar com o csc.exe do Windows (ver _shared/regras.md).
using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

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
            AddComponent<Perguntas>();
            AddComponent<Ponte>();
            Log.LogInfo("Editor in-game " + Versao + ". Abra o app Editor FM27.");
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
}
