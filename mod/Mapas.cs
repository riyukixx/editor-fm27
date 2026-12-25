// Carrega os mapas instalados junto do mod e abre a memoria com eles. Usado pelo F9, pela ponte e pelo app.
// Cada mapa so vale para a versao do FM em que foi aprovado; os outros ficam de fora.
using System.Collections.Generic;
using System.IO;

namespace EditorInGame
{
    internal class Mapas
    {
        public Mapa Jogador;
        public MapaClube Clube;
        public MapaEstadio Estadio;
        public MapaComissao Comissao;
        public MapaInstalacoes Instalacoes;
        public MapaTransferencia Transferencia;
        public ContaCA CA;
        public MapaContrato Contrato;
        public MapaMercado Mercado;
        public MapaFornada Fornada;
        /// A versao do FM do mapa principal. Se nao for a do jogo, nada mais foi carregado.
        public string Build;
        public readonly List<string> DeOutraVersao = new List<string>();

        public bool Serve { get { return Jogador != null; } }

        public static Mapas Carregar(string pasta, string build)
        {
            var r = new Mapas();
            Mapa mapa = Mapa.Carregar(Path.Combine(pasta, "mapa.json"));
            r.Build = mapa.Build;
            if (mapa.Build != build) return r;
            r.Jogador = mapa;
            string a = r.Achar(pasta, "mapa-extra.json");
            if (a != null && !mapa.JuntarExtras(a)) r.DeOutraVersao.Add("mapa-extra.json");
            a = r.Achar(pasta, "mapa-caracteristicas.json");
            if (a != null && !mapa.JuntarCaracteristicas(a)) r.DeOutraVersao.Add("mapa-caracteristicas.json");
            a = r.Achar(pasta, "mapa-veteranos.json");
            if (a != null && !mapa.JuntarVeteranos(a)) r.DeOutraVersao.Add("mapa-veteranos.json");
            a = r.Achar(pasta, "mapa-ca.json");
            if (a != null) { ContaCA m = ContaCA.Carregar(a); if (r.Da(m.Build, a)) r.CA = m; }
            a = r.Achar(pasta, "mapa-clube.json");
            if (a != null) { MapaClube m = MapaClube.Carregar(a); if (r.Da(m.Build, a)) r.Clube = m; }
            a = r.Achar(pasta, "mapa-estadio.json");
            if (a != null) { MapaEstadio m = MapaEstadio.Carregar(a); if (r.Da(m.Build, a)) r.Estadio = m; }
            a = r.Achar(pasta, "mapa-comissao.json");
            if (a != null) { MapaComissao m = MapaComissao.Carregar(a); if (r.Da(m.Build, a)) r.Comissao = m; }
            a = r.Achar(pasta, "mapa-instalacoes.json");
            if (a != null) { MapaInstalacoes m = MapaInstalacoes.Carregar(a); if (r.Da(m.Build, a)) r.Instalacoes = m; }
            a = r.Achar(pasta, "mapa-transferencia.json");
            if (a != null) { MapaTransferencia m = MapaTransferencia.Carregar(a); if (r.Da(m.Build, a)) r.Transferencia = m; }
            a = r.Achar(pasta, "mapa-contrato.json");
            if (a != null) { MapaContrato m = MapaContrato.Carregar(a); if (r.Da(m.Build, a)) r.Contrato = m; }
            a = r.Achar(pasta, "mapa-mercado.json");
            if (a != null) { MapaMercado m = MapaMercado.Carregar(a); if (r.Da(m.Build, a)) r.Mercado = m; }
            a = r.Achar(pasta, "mapa-fornada.json");
            if (a != null) { MapaFornada m = MapaFornada.Carregar(a); if (r.Da(m.Build, a)) r.Fornada = m; }
            return r;
        }

        private string Achar(string pasta, string nome)
        {
            string a = Path.Combine(pasta, nome);
            return File.Exists(a) ? a : null;
        }

        private bool Da(string build, string arquivo)
        {
            if (build == Build) return true;
            DeOutraVersao.Add(Path.GetFileName(arquivo));
            return false;
        }

        /// A memoria pronta para procurar. Quem chama decide se procura ja ou em outra thread.
        public Memoria Abrir(ulong moduloBase, int processo, bool soLeitura)
        {
            var m = new Memoria(Jogador, Clube, moduloBase, processo, soLeitura, Estadio, Comissao, Instalacoes);
            if (Transferencia != null) m.ComTransferencia(Transferencia, moduloBase);
            m.Detalhes = Contrato;
            m.Mercado = Mercado;
            return m;
        }
    }
}
