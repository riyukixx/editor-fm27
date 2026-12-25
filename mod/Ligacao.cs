// Conversa com o sistema de dados do jogo (Bindings). So na thread principal.
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.Translation;

namespace EditorInGame
{
    internal static class Ligacao
    {
        private static Bindings.ValueChangedCallback aviso;

        private static void Ignorar(Bindings.Key chave, TypedValue valor) { }

        private static BindingPath Junta(string caminho, string sub)
        {
            return new BindingPath(caminho + Bindings.Separator + sub);
        }

        /// A pessoa guardada num item do jogo, ou null.
        public static PersonReference Pessoa(Bindings.Data item)
        {
            return item == null ? null : Pessoa(item.m_value);
        }

        public static PersonReference Pessoa(TypedValue valor)
        {
            if (valor == null || valor.IsNull) return null;
            var tipo = valor.DataType;
            if (tipo == null || tipo.Name != "PersonReference") return null;
            var bruto = valor.Get();
            var pessoa = bruto == null ? null : bruto.TryCast<PersonReference>();
            return pessoa == null || pessoa.Index < 0 ? null : pessoa;
        }

        /// "clube:12", "time:12", "estadio:12" ou "pessoa:12", se o valor for um deles; senao null. Serve para a pergunta seguinte.
        public static string Referencia(TypedValue valor)
        {
            var tipo = valor == null || valor.IsNull ? null : valor.DataType;
            string nome = tipo == null ? "" : tipo.Name;
            if (nome != "PersonReference" && nome != "ClubReference" && nome != "TeamReference" && nome != "StadiumReference") return null;
            var bruto = valor.Get();
            int i = -1;
            if (bruto == null) return null;
            if (nome == "PersonReference") { var x = bruto.TryCast<PersonReference>(); if (x != null) i = x.Index; nome = "pessoa:"; }
            else if (nome == "ClubReference") { var x = bruto.TryCast<ClubReference>(); if (x != null) i = x.Index; nome = "clube:"; }
            else if (nome == "TeamReference") { var x = bruto.TryCast<TeamReference>(); if (x != null) i = x.Index; nome = "time:"; }
            else { var x = bruto.TryCast<StadiumReference>(); if (x != null) i = x.Index; nome = "estadio:"; }
            return i < 0 ? null : nome + i.ToString(CultureInfo.InvariantCulture);
        }

        /// O valor de um caminho, como veio do jogo.
        public static TypedValue Valor(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            TypedValue valor = dados.Get(trecho);
            GC.KeepAlive(c);
            return valor;
        }

        /// O valor de um caminho, como referencia se for uma.
        public static string Referencia(Bindings dados, string caminho, string sub) { return Referencia(Valor(dados, caminho, sub)); }

        /// O indice do estadio guardado num caminho, ou -1.
        public static int IndiceDoEstadio(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            TypedValue valor = dados.Get(trecho);
            GC.KeepAlive(c);
            var bruto = valor == null || valor.IsNull ? null : valor.Get();
            var estadio = bruto == null ? null : bruto.TryCast<StadiumReference>();
            return estadio == null ? -1 : estadio.Index;
        }

        public static Bindings.Key Pendurar(Bindings dados, string caminho, Il2CppSystem.Object objeto)
        {
            var c = new BindingPath(caminho);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            var chave = dados.Set(ref trecho, TypedValue.CreateFromBoxed(objeto), Bindings.NodeFlags.Default, Bindings.SetFlags.Default);
            GC.KeepAlive(c);
            return chave;
        }

        public static void Ligar(Bindings dados, Il2CppSystem.Object dono, string caminho, string sub)
        {
            if (aviso == null) aviso = (Bindings.ValueChangedCallback)new Action<Bindings.Key, TypedValue>(Ignorar);
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            dados.Bind(ref trecho, dono, aviso);
            GC.KeepAlive(c);
        }

        public static void Desligar(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            dados.Unbind(ref trecho, aviso);
            GC.KeepAlive(c);
        }

        public static string Texto(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            TypedValue valor = dados.Get(trecho);
            GC.KeepAlive(c);
            return valor == null || valor.IsNull ? null : valor.AsString();
        }

        /// Tipo e texto de um valor, para o tira-duvidas.
        public static string Descrever(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            TypedValue valor = dados.Get(trecho);
            GC.KeepAlive(c);
            return Descrever(valor);
        }

        /// Os itens, se o valor for uma lista; senao null.
        public static Il2CppSystem.Collections.Generic.List<TypedValue> Itens(Bindings dados, string caminho, string sub)
        {
            var c = Junta(caminho, sub);
            Il2CppSystem.ReadOnlySpan<char> trecho = c;
            TypedValue valor = dados.Get(trecho);
            GC.KeepAlive(c);
            var bruto = valor == null || valor.IsNull ? null : valor.Get();
            return bruto == null ? null : bruto.TryCast<Il2CppSystem.Collections.Generic.List<TypedValue>>();
        }

        public static string Descrever(TypedValue valor)
        {
            if (valor == null) return "(sem resposta)";
            var tipo = valor.DataType;
            return "[" + (tipo == null ? "?" : tipo.Name) + "] " + (valor.IsNull ? "(nulo)" : Visivel(valor.AsString() ?? "(vazio)"));
        }

        /// O jogo embute codigos de link e formatacao no texto; isto tira os dois.
        public static string Limpar(string t)
        {
            string limpo = EmbeddedDataUtilities.RemoveEmbeddedData(t) ?? "";
            return Regex.Replace(limpo, "<[^>]*>|[\\p{Cc}\\p{Cf}\\p{Co}\\p{Cn}]", "").Trim();
        }

        /// Nome legivel.
        public static string Nome(Bindings dados, string caminho)
        {
            foreach (string sub in Nomes)
            {
                string t = Texto(dados, caminho, sub);
                if (string.IsNullOrEmpty(t)) continue;
                string limpo = Limpar(t);
                if (!exemplo)
                {
                    exemplo = true;
                    Plugin.Registro.LogInfo("Exemplo de nome (" + sub + "): " + Regex.Escape(Visivel(t)) + " => " + limpo);
                }
                if (limpo.Length > 0) return limpo;
            }
            return null;
        }

        public static readonly string[] Nomes = { "Name", "InitialSurname", "Surname" };

        private static bool exemplo;

        private static string Visivel(string t)
        {
            return Regex.Replace(t, "[^\\u0020-\\u024F]", delegate(Match m) { return "{" + ((int)m.Value[0]).ToString("x4") + "}"; });
        }

        public static bool Decimal(Bindings dados, string caminho, string sub, out double numero)
        {
            numero = 0;
            string t = Texto(dados, caminho, sub);
            return t != null && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out numero);
        }

        public static bool Numero(Bindings dados, string caminho, string sub, out long numero)
        {
            numero = 0;
            string t = Texto(dados, caminho, sub);
            return t != null && long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out numero);
        }
    }
}
