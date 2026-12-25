// Muda um jogador de clube direto na memoria: o time atual dele, os dois ponteiros do contrato e as duas listas de elenco.
// O jogo tem um alocador proprio, entao nada aqui pede nem solta memoria. Se a lista do clube de destino esta cheia, ela
// troca de lugar com a de um time que tem folga: as duas sao do mesmo tipo e continuam sendo do jogo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EditorInGame
{
    /// O mapa-transferencia.json. As distancias do jogador sao a partir do ponteiro de tipo dele.
    internal class MapaTransferencia
    {
        public string Build;
        public ulong TipoTime;
        /// O marcador no comeco de cada especie de item das listas: jogador, jogador-treinador e os sem nome.
        public readonly List<ulong> Itens = new List<ulong>();
        public int Objeto, Time, Contrato, Emprestimo, JogadorNoContrato, TimeNoContrato, OutroTimeNoContrato, ClubeDoTime, Lista, Times;

        public static MapaTransferencia Carregar(string arquivo)
        {
            string t = File.ReadAllText(arquivo);
            var m = new MapaTransferencia();
            m.Build = Regex.Match(t, "\"build\": \"([^\"]+)\"").Groups[1].Value;
            m.TipoTime = ulong.Parse(Regex.Match(t, "\"tipo_time\": \"0x([0-9a-f]+)\"").Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            foreach (Match x in Regex.Matches(Regex.Match(t, "\"itens\": \\[([^\\]]*)\\]").Groups[1].Value, "0x([0-9a-f]+)"))
                m.Itens.Add(ulong.Parse(x.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            if (m.Itens.Count == 0) throw new InvalidDataException("mapa da transferencia sem itens");
            m.Objeto = Inteiro(t, "objeto");
            m.Time = Inteiro(t, "time");
            m.Contrato = Inteiro(t, "contrato");
            m.Emprestimo = Inteiro(t, "emprestimo");
            m.JogadorNoContrato = Inteiro(t, "jogador_no_contrato");
            m.TimeNoContrato = Inteiro(t, "time_no_contrato");
            m.OutroTimeNoContrato = Inteiro(t, "outro_time_no_contrato");
            m.ClubeDoTime = Inteiro(t, "clube_do_time");
            m.Lista = Inteiro(t, "lista");
            m.Times = Inteiro(t, "times");
            return m;
        }

        private static int Inteiro(string t, string campo)
        {
            Match m = Regex.Match(t, "\"" + campo + "\": (-?\\d+)");
            if (!m.Success) throw new InvalidDataException("mapa da transferencia sem " + campo);
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }

    internal unsafe partial class Memoria
    {
        /// Abaixo do minimo o clube de origem nao teria time para jogar. O maximo fica dentro do que o jogo faz sozinho: ha times
        /// principais com 96 jogadores.
        public const int MinimoNoElenco = 16, MaximoNoElenco = 80;
        private const int MaximoNaLista = 400;

        private MapaTransferencia transf;
        private ulong tipoDoTime, tipoDoContrato;
        // Todos os contratos vistos na varredura, e de quem e cada um. Alem do atual, um jogador pode ter propostas e uma renovacao.
        private readonly List<ulong> contratos = new List<ulong>(), donosDosContratos = new List<ulong>();
        private readonly HashSet<ulong> marcadores = new HashSet<ulong>();
        // Times com lugar sobrando na lista, vistos na varredura. So valem depois de lidos de novo.
        private readonly List<ulong> comFolga = new List<ulong>();

        /// Uma lista de elenco: onde fica o cabecalho, onde ficam os itens, quem esta nela e quantos cabem.
        private class Elenco
        {
            public ulong Cabecalho, Inicio;
            public int Cabe;
            public List<ulong> Itens;
        }

        private struct Passo { public ulong Onde, Antes, Depois; }

        /// Antes de Procurar. Sem isto, nada de transferencia.
        public void ComTransferencia(MapaTransferencia m, ulong moduloBase)
        {
            transf = m;
            tipoDoTime = moduloBase + m.TipoTime;
            tipoDoContrato = Mapa.TipoContrato == 0 ? 0 : moduloBase + (ulong)Mapa.TipoContrato;
            foreach (ulong x in m.Itens) marcadores.Add(moduloBase + x);
        }

        public bool TemTransferencia { get { return transf != null; } }

        public int QuantosComFolga { get { return comFolga.Count; } }

        private void AnotarTime(byte* b, int resta, ulong onde)
        {
            if (transf.Lista + 24 > resta) return;
            ulong ini = *(ulong*)(b + transf.Lista), fim = *(ulong*)(b + transf.Lista + 8), cabe = *(ulong*)(b + transf.Lista + 16);
            if (ini > 0x10000 && fim > ini && cabe > fim && cabe - ini <= MaximoNaLista * 8) comFolga.Add(onde);
        }

        private void AnotarContrato(ulong onde)
        {
            ulong dono = Ponteiro(onde + (ulong)transf.JogadorNoContrato);
            if (dono == 0) return;
            contratos.Add(onde);
            donosDosContratos.Add(dono);
        }

        // Uma renovacao com o clube atual fica num contrato avulso ate a data de comecar. Nesse dia ela vira o contrato dele, e com
        // ela volta o clube de antes. Aconteceu nos testes: o jogador ficou no elenco dos dois clubes.
        private bool Renovando(ulong objeto, ulong contrato, ulong clube)
        {
            for (int i = 0; i < contratos.Count; i++)
                if (donosDosContratos[i] == objeto && contratos[i] != contrato && Ponteiro(contratos[i]) == tipoDoContrato &&
                    Ponteiro(contratos[i] + (ulong)transf.JogadorNoContrato) == objeto && ClubeDoTime(Ponteiro(contratos[i] + (ulong)transf.TimeNoContrato)) == clube) return true;
            return false;
        }

        // Null se o time nao existe mais ou se a lista tem qualquer coisa que nao seja jogador.
        private Elenco LerElenco(ulong time)
        {
            if (time == 0 || Ponteiro(time) != tipoDoTime) return null;
            var e = new Elenco { Cabecalho = time + (ulong)transf.Lista, Itens = new List<ulong>() };
            e.Inicio = Ponteiro(e.Cabecalho);
            ulong fim = Ponteiro(e.Cabecalho + 8), cabe = Ponteiro(e.Cabecalho + 16);
            if (e.Inicio < 0x10000 || fim < e.Inicio || cabe < fim || cabe - e.Inicio > MaximoNaLista * 8 || (fim - e.Inicio) % 8 != 0 || (cabe - e.Inicio) % 8 != 0) return null;
            e.Cabe = (int)((cabe - e.Inicio) / 8);
            var b = new byte[(int)(fim - e.Inicio)];
            if (b.Length > 0 && Ler(e.Inicio, b, b.Length) < b.Length) return null;
            for (int i = 0; i < b.Length; i += 8)
            {
                ulong p = BitConverter.ToUInt64(b, i);
                if (!marcadores.Contains(Ponteiro(p))) return null;
                e.Itens.Add(p);
            }
            return e;
        }

        private ulong ClubeDoTime(ulong time)
        {
            if (time == 0 || Ponteiro(time) != tipoDoTime) return 0;
            ulong c = Ponteiro(time + (ulong)transf.ClubeDoTime);
            return c != 0 && Ponteiro(c) == tipoClube ? c : 0;
        }

        // Os dois ficam antes do ponteiro de tipo, entao recuam no veterano.
        private ulong OndeTime(ulong onde) { return Somar(onde, transf.Time - Mapa.DistanciaDoTipo - RecuoDe(onde)); }

        private ulong ItemDaLista(ulong onde) { return Somar(onde, -transf.Objeto - Mapa.DistanciaDoTipo - RecuoDe(onde)); }

        private ulong TimePrincipal(ulong clube) { return Ponteiro(Ponteiro(clube + (ulong)transf.Times)); }

        /// Null se da para transferir, e em clube o UID do clube dele; ou o motivo de nao dar.
        public string PodeTransferir(uint uid, ulong onde, out uint clube)
        {
            string motivo = Situacao(uid, onde, out clube);
            if (motivo != null) return motivo;
            ulong objeto = onde - (ulong)Mapa.DistanciaDoTipo;
            return Renovando(objeto, OndeContrato(uid, onde), ClubeDoTime(Ponteiro(OndeTime(onde)))) ?
                "ele tem uma renovação com o clube atual que ainda não começou a valer, e ela o traria de volta. Tente de novo depois que ela começar" : null;
        }

        // Sem olhar as renovacoes: o clube de destino pode ter feito uma proposta antes, e ela nao atrapalha.
        private string Situacao(uint uid, ulong onde, out uint clube)
        {
            clube = 0;
            if (transf == null || Clube == null) return "falta o mapa da transferência para esta versão do FM";
            if (!AindaEh(uid, onde)) return "o jogador mudou de lugar na memória; feche e abra o editor";
            ulong objeto = onde - (ulong)Mapa.DistanciaDoTipo, contrato = OndeContrato(uid, onde);
            if (contrato == 0) return "ele está sem clube, e o editor não cria contrato novo";
            if (Ponteiro(Somar(objeto, transf.Emprestimo)) != 0) return "ele está emprestado";
            ulong time = Ponteiro(OndeTime(onde)), c1 = Ponteiro(contrato + (ulong)transf.TimeNoContrato), c2 = Ponteiro(contrato + (ulong)transf.OutroTimeNoContrato);
            ulong dono = ClubeDoTime(time);
            Elenco lista = LerElenco(time);
            var b = new byte[4];
            if (Ponteiro(contrato + (ulong)transf.JogadorNoContrato) != objeto || c1 != c2 || dono == 0 || ClubeDoTime(c1) != dono ||
                lista == null || lista.Itens.FindAll(delegate(ulong p) { return p == ItemDaLista(onde); }).Count != 1 || Ler(dono + (ulong)Clube.Uid, b, 4) < 4)
                return "o clube, o contrato e o elenco dele não contam a mesma história";
            clube = BitConverter.ToUInt32(b, 0);
            return clube == 0 ? "não achei o clube dele" : null;
        }

        /// Leva o jogador para o time principal do clube. Grava tudo ou nada; null se deu certo.
        public string Transferir(uint uid, ulong onde, uint uidDoClube, ulong clube)
        {
            uint atual;
            string motivo = PodeTransferir(uid, onde, out atual);
            if (motivo != null) return motivo;
            if (atual == uidDoClube) return "ele já é desse clube";
            if (OndeFinancas(uidDoClube, clube) == 0) return "o clube mudou de lugar na memória; feche e abra o editor";
            ulong objeto = onde - (ulong)Mapa.DistanciaDoTipo, contrato = OndeContrato(uid, onde), ele = ItemDaLista(onde);
            ulong sai = Ponteiro(OndeTime(onde)), entra = TimePrincipal(clube), antigo = Ponteiro(contrato + (ulong)transf.TimeNoContrato);
            Elenco de = LerElenco(sai), para = LerElenco(entra);
            if (de == null || para == null || ClubeDoTime(entra) != clube) return "não li o elenco dos dois clubes";
            if (para.Itens.Contains(ele)) return "ele já está no elenco desse clube";
            if (sai == TimePrincipal(ClubeDoTime(sai)) && de.Itens.Count <= MinimoNoElenco) return "o clube dele ficaria com menos de " + MinimoNoElenco + " jogadores";
            if (para.Itens.Count >= MaximoNoElenco) return "o clube de destino já tem " + MaximoNoElenco + " jogadores";

            var passos = new List<Passo>();
            var menos = new List<ulong>(de.Itens);
            menos.Remove(ele);
            Por(passos, de.Inicio, menos);
            var mais = new List<ulong>(para.Itens);
            mais.Add(ele);
            if (para.Cabe >= mais.Count)
            {
                Por(passos, para.Inicio, mais);
                Mudar(passos, para.Cabecalho + 8, para.Inicio + (ulong)mais.Count * 8);
            }
            else
            {
                Elenco troca = AcharFolga(para, mais.Count, sai, entra);
                if (troca == null) return "a lista do clube de destino está cheia e não achei outra para trocar com ela";
                Por(passos, troca.Inicio, mais);
                Por(passos, para.Inicio, troca.Itens);
                Cabecalho(passos, para.Cabecalho, troca.Inicio, mais.Count, troca.Cabe);
                Cabecalho(passos, troca.Cabecalho, para.Inicio, troca.Itens.Count, para.Cabe);
            }
            Mudar(passos, de.Cabecalho + 8, de.Inicio + (ulong)menos.Count * 8);
            Mudar(passos, contrato + (ulong)transf.TimeNoContrato, entra);
            Mudar(passos, contrato + (ulong)transf.OutroTimeNoContrato, entra);
            Mudar(passos, OndeTime(onde), entra);
            if (antigo == entra) return "o contrato já é desse clube";

            for (int i = 0; i < passos.Count; i++)
                if (!processo.EscreverLongo(passos[i].Onde, passos[i].Depois))
                {
                    Desfazer(passos, i);
                    return "o Windows recusou a gravação";
                }
            uint agora;
            Elenco fim = LerElenco(entra);
            if (Situacao(uid, onde, out agora) == null && agora == uidDoClube && fim != null && fim.Itens.Count == mais.Count) return null;
            Desfazer(passos, passos.Count);
            return "a transferência não ficou como devia, e desfiz tudo";
        }

        // A folga mais justa que sirva para os dois lados, para nao gastar as listas grandes.
        private Elenco AcharFolga(Elenco para, int precisa, ulong sai, ulong entra)
        {
            Elenco melhor = null;
            foreach (ulong time in comFolga)
            {
                if (time == sai || time == entra) continue;
                Elenco e = LerElenco(time);
                if (e == null || e.Itens.Count == 0 || e.Cabe < precisa || e.Itens.Count > para.Cabe || e.Inicio == para.Inicio) continue;
                if (melhor == null || e.Cabe < melhor.Cabe) melhor = e;
            }
            return melhor;
        }

        private void Por(List<Passo> passos, ulong inicio, List<ulong> itens)
        {
            for (int i = 0; i < itens.Count; i++) Mudar(passos, inicio + (ulong)i * 8, itens[i]);
        }

        private void Cabecalho(List<Passo> passos, ulong onde, ulong inicio, int quantos, int cabe)
        {
            Mudar(passos, onde, inicio);
            Mudar(passos, onde + 8, inicio + (ulong)quantos * 8);
            Mudar(passos, onde + 16, inicio + (ulong)cabe * 8);
        }

        private void Mudar(List<Passo> passos, ulong onde, ulong valor)
        {
            ulong antes = Ponteiro(onde);
            if (antes != valor) passos.Add(new Passo { Onde = onde, Antes = antes, Depois = valor });
        }

        private void Desfazer(List<Passo> passos, int quantos)
        {
            for (int i = quantos - 1; i >= 0; i--) processo.EscreverLongo(passos[i].Onde, passos[i].Antes);
        }
    }
}
