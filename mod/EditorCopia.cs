// Antes da primeira gravacao em cada versao do save, copia o arquivo. A regra da copia esta em Copia.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Il2CppInterop.Runtime.Attributes;

namespace EditorInGame
{
    /// A copia rodando em outra thread. So toca arquivos, nunca objetos do jogo.
    internal class CopiaEmAndamento
    {
        public string Arquivo, Pasta;
        public Action Depois;
        public volatile string Erro;
        public volatile bool Terminou;

        public void Fazer()
        {
            Erro = Copia.Fazer(Arquivo, Pasta);
            Terminou = true;
        }
    }

    public partial class Editor
    {
        private const string NomeDoSave = "GameName";
        private CopiaEmAndamento copia;
        private readonly HashSet<string> semCopia = new HashSet<string>(); // o usuario mandou gravar sem copia
        private string avisado;

        /// True se ja pode gravar. Se ainda falta a copia, comeca a fazer e chama 'depois' quando ela terminar.
        [HideFromIl2Cpp]
        private bool TemCopia(Action depois)
        {
            if (copia != null) { mensagem = "Ainda estou copiando o save. Espere um instante."; return false; }
            string nome = Copia.NomeDoSave(Ligacao.Texto(dados, caminhoDoJogo, NomeDoSave));
            string pastaDoFM = Copia.PastaDoFM(), pasta = Path.Combine(pastaDoFM, "backups do editor");
            string arquivo = Copia.ArquivoDoSave(pastaDoFM, nome);
            if (arquivo == null) return JaAvisado(nome, nome == "" ? "o jogo não disse o nome do save" : "não achei o arquivo deste save");
            try { if (semCopia.Contains(nome) || Copia.JaExiste(arquivo, pasta)) return true; }
            catch (IOException e) { return JaAvisado(nome, e.Message.TrimEnd('.')); }
            copia = new CopiaEmAndamento { Arquivo = arquivo, Pasta = pasta, Depois = depois };
            mensagem = "Copiando o save antes de gravar...";
            var t = new Thread(copia.Fazer);
            t.IsBackground = true;
            t.Name = "EditorInGame copia";
            t.Start();
            return false;
        }

        // Sem copia, a primeira tentativa so avisa. Clicar de novo em Gravar e a confirmacao.
        private bool JaAvisado(string nome, string motivo)
        {
            Plugin.Registro.LogWarning("Sem copia do save \"" + nome + "\": " + motivo);
            if (avisado == nome) return true;
            avisado = nome;
            mensagem = "Não gravei, falta a cópia do save: " + motivo + ". Clique de novo para gravar sem cópia.";
            return false;
        }

        private void PassoCopia()
        {
            if (copia == null || !copia.Terminou) return;
            CopiaEmAndamento c = copia;
            copia = null;
            string nome = Path.GetFileNameWithoutExtension(c.Arquivo);
            if (c.Erro == null) Plugin.Registro.LogInfo("Save copiado: " + Copia.Destino(c.Arquivo, c.Pasta));
            else if (JaAvisado(nome, c.Erro)) semCopia.Add(nome);
            else return;
            if (c.Depois != null) c.Depois();
        }
    }
}