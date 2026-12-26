// Tira-duvidas para mapear campos novos sem reiniciar o FM. So le.
// Com o jogo aberto, crie BepInEx\editoringame\perguntas.txt com uma pergunta por linha:
//   clube:182/OverallBalance   pessoa:10/Name   time:5/Club/UniqueId   jogo/GameProcessing
//   estadio:12/Name
//   lista:clube  (tambem pessoa, time, jogo, estadio, relatorio, proscontras, procontra): nomes das propriedades
//   contexto:1847605553  o que o jogo procura nos vizinhos para responder uma propriedade do clube, do time ou da pessoa
//   pessoa:10/LoanReportComments|Name,Text   quando a resposta e uma lista, pede estas propriedades de cada item
// As respostas saem em respostas.txt depois de alguns segundos.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using FM.UI;
using Il2CppInterop.Runtime.Attributes;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;

namespace EditorInGame
{
    public class Perguntas : MonoBehaviour
    {
        public Perguntas(IntPtr p) : base(p) { }

        private const float Espera = 4f;
        private const int Maximo = 300;

        private class Pergunta
        {
            public string Linha, Caminho, Sub, Erro, Itens;
            public Bindings.Key Raiz;
        }

        private static string pasta;
        private float proxima, inicio;
        private int rodada;
        private Bindings dados;
        private List<Pergunta> lista;
        private readonly StringBuilder saida = new StringBuilder();

        private void Update()
        {
            if (Time.realtimeSinceStartup < proxima) return;
            proxima = Time.realtimeSinceStartup + 1f;
            try
            {
                if (pasta == null) pasta = Path.Combine(Paths.BepInExRootPath, "editoringame");
                if (lista == null) Perguntar(); else if (Time.realtimeSinceStartup - inicio > Espera) Responder();
            }
            catch (Exception e)
            {
                lista = null;
                Plugin.Registro.LogError(e);
            }
        }

        private void Perguntar()
        {
            string entrada = Path.Combine(pasta, "perguntas.txt");
            if (!File.Exists(entrada)) return;
            string[] linhas = File.ReadAllLines(entrada);
            File.Delete(entrada);
            dados = GameSubsystems.GetOptional<BindingSubsystem>();
            if (dados == null) return;
            saida.Length = 0;
            rodada++;
            var novas = new List<Pergunta>();
            foreach (string bruta in linhas)
            {
                string linha = bruta.Trim();
                if (linha.Length == 0 || novas.Count >= Maximo) continue;
                if (linha.StartsWith("lista:", StringComparison.Ordinal)) { Listar(linha.Substring(6)); continue; }
                if (linha.StartsWith("contexto:", StringComparison.Ordinal)) { Contexto(uint.Parse(linha.Substring(9), CultureInfo.InvariantCulture)); continue; }
                var p = new Pergunta { Linha = linha };
                novas.Add(p);
                try
                {
                    int barra = linha.IndexOf('/'), risco = linha.IndexOf('|');
                    if (risco > 0) { p.Itens = linha.Substring(risco + 1); linha = linha.Substring(0, risco); }
                    p.Sub = linha.Substring(barra + 1).Replace("/", Bindings.Separator.ToString());
                    p.Caminho = "editoringame_q" + rodada.ToString(CultureInfo.InvariantCulture) + "_" + novas.Count.ToString(CultureInfo.InvariantCulture);
                    p.Raiz = Ligacao.Pendurar(dados, p.Caminho, Objeto(linha.Substring(0, barra)));
                    Ligacao.Ligar(dados, this, p.Caminho, p.Sub);
                }
                catch (Exception e) { p.Erro = e.Message; }
            }
            lista = novas;
            inicio = Time.realtimeSinceStartup;
        }

        internal static Il2CppSystem.Object Objeto(string nome)
        {
            string[] s = nome.Split(':');
            int i = s.Length > 1 ? int.Parse(s[1], CultureInfo.InvariantCulture) : 0;
            if (s[0] == "clube") return new ClubReference(i);
            if (s[0] == "pessoa") return new PersonReference(i);
            if (s[0] == "time") return new TeamReference(i);
            if (s[0] == "estadio") return new StadiumReference(i);
            if (s[0] == "jogo") return GameReference.GetInstance();
            throw new ArgumentException("objeto desconhecido: " + s[0]);
        }

        private void Contexto(uint id)
        {
            var c = new Il2CppSystem.Collections.Generic.List<ContextID>();
            new ClubReference(0).GetContexts(id, c);
            new TeamReference(0).GetContexts(id, c);
            new PersonReference(0).GetContexts(id, c);
            saida.AppendLine("# contexto " + id + ": " + c.Count);
            for (int i = 0; i < c.Count; i++) saida.AppendLine(c[i].ToString());
        }

        private void Listar(string nome)
        {
            var ids = new Il2CppSystem.Collections.Generic.List<PropertyID>();
            if (nome == "clube") new ClubReference(0).GetProperties(ids);
            else if (nome == "pessoa") new PersonReference(0).GetProperties(ids);
            else if (nome == "time") new TeamReference(0).GetProperties(ids);
            else if (nome == "estadio") new StadiumReference(0).GetProperties(ids);
            else if (nome == "jogo") GameReference.GetInstance().GetProperties(ids);
            else if (nome == "relatorio") PlayerReportReference.GetInstance().GetProperties(ids);
            else if (nome == "proscontras") ProsConListsReference.GetInstance().GetProperties(ids);
            else if (nome == "procontra") ProConReference.GetInstance().GetProperties(ids);
            saida.AppendLine("# " + nome + ": " + ids.Count);
            for (int i = 0; i < ids.Count; i++) saida.AppendLine(ids[i].ToString());
        }

        // Pendura cada item da lista e pede as propriedades dele, para responder na volta seguinte.
        private void Abrir(Pergunta p, List<Pergunta> novas)
        {
            var itens = Ligacao.Itens(dados, p.Caminho, p.Sub);
            if (itens == null) return;
            for (int i = 0; i < itens.Count && novas.Count < Maximo; i++)
            {
                string nome = p.Linha + "#" + i.ToString(CultureInfo.InvariantCulture);
                saida.AppendLine(nome + " = " + Ligacao.Descrever(itens[i]));
                if (p.Itens == null || itens[i] == null || itens[i].IsNull) continue;
                foreach (string s in p.Itens.Split(','))
                {
                    var n = new Pergunta { Linha = nome + "/" + s, Sub = s.Replace("/", Bindings.Separator.ToString()) };
                    n.Caminho = p.Caminho + "_i" + novas.Count.ToString(CultureInfo.InvariantCulture);
                    n.Raiz = Ligacao.Pendurar(dados, n.Caminho, itens[i].Get());
                    Ligacao.Ligar(dados, this, n.Caminho, n.Sub);
                    novas.Add(n);
                }
            }
        }

        private void Responder()
        {
            var novas = new List<Pergunta>();
            foreach (Pergunta p in lista)
            {
                string r = p.Erro;
                if (r == null)
                {
                    r = Ligacao.Descrever(dados, p.Caminho, p.Sub);
                    Abrir(p, novas);
                    Ligacao.Desligar(dados, p.Caminho, p.Sub);
                    dados.Remove(ref p.Raiz);
                }
                saida.AppendLine(p.Linha + " = " + r);
            }
            lista = null;
            if (novas.Count > 0)
            {
                lista = novas;
                inicio = Time.realtimeSinceStartup;
                return;
            }
            File.WriteAllText(Path.Combine(pasta, "respostas.txt"), saida.ToString(), new UTF8Encoding(false));
        }
    }
}
