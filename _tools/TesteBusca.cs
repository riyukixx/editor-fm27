// Testa mod\Busca.cs fora do FM.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using EditorInGame;

internal static class TesteBusca
{
    private static int falhas;

    private static void Ver(string o, bool certo)
    {
        Console.WriteLine((certo ? "ok " : "FALHOU ") + o);
        if (!certo) falhas++;
    }

    private static Nomeado N(uint uid, string nome, string completo, int ca)
    {
        return new Nomeado { Uid = uid, Nome = nome, Chave = Busca.Chave(nome, completo), CA = ca };
    }

    private static string Nomes(List<Nomeado> l)
    {
        var s = new List<string>();
        foreach (Nomeado n in l) s.Add(n.Uid.ToString());
        return string.Join(",", s.ToArray());
    }

    private static bool F(string t, int a, int b)
    {
        int x, y;
        return Busca.Faixa(t, out x, out y) && x == a && y == b;
    }

    private static bool Nada(string t)
    {
        int x, y;
        return !Busca.Faixa(t, out x, out y);
    }

    private static int Main()
    {
        Ver("sem acento", Busca.Simples("  Héctor  HERNÁNDEZ ") == "hector hernandez");
        Ver("letras especiais", Busca.Simples("Ødegaard Łukasz Weiß") == "odegaard lukasz weiss");
        Ver("apostrofo e hifen", Busca.Simples("N'Golo Saint-Maximin Jr.") == "ngolo saint maximin jr");
        var l = new List<Nomeado> {
            N(1, "Hugo Souza", "Hugo de Souza Nogueira", 133), N(2, "Hugo", "Hugo Ferreira", 119), N(3, "Vinícius Júnior", "Vinícius José de Oliveira", 185),
            N(4, "Hugo Sousa", "Hugo Sousa", 90), N(5, "Souza", "Rodrigo Souza", 100), N(6, "Hugo Souza", "Hugo Souza Lima", 80) };
        Ver("nome exato primeiro, depois CA", Nomes(Busca.Procurar(l, "hugo souza", 10)) == "1,6");
        Ver("comeco de cada palavra", Nomes(Busca.Procurar(l, "sou hug", 10)) == "1,4,6");
        Ver("so uma palavra", Nomes(Busca.Procurar(l, "HUGO", 10)) == "1,2,4,6" || Nomes(Busca.Procurar(l, "HUGO", 10)).StartsWith("1,"));
        Ver("nome completo tambem vale", Nomes(Busca.Procurar(l, "vinicius oliveira", 10)) == "3");
        Ver("meio da palavra nao vale", Busca.Procurar(l, "uza", 10).Count == 0);
        Ver("duas letras: nao procura", Busca.Procurar(l, "hu", 10).Count == 0);
        Ver("limite", Busca.Procurar(l, "hugo", 2).Count == 2);
        Ver("numero e faixa", F("15", 15, 15) && F("11-16", 11, 16) && F(" 1-7 ", 1, 7));
        Ver("sem numero", Nada("-") && Nada("") && Nada(null) && Nada("0") && Nada("16-11") && Nada("5-25") && Nada("a-b"));
        var muitos = new List<Nomeado>();
        for (uint i = 0; i < 220000; i++) muitos.Add(N(i, "Jogador Numero" + i, "Jogador da Silva Numero" + i, (int)(i % 200)));
        Stopwatch t = Stopwatch.StartNew();
        int achou = Busca.Procurar(muitos, "numero2199", 45).Count;
        Ver("220 mil nomes em " + t.ElapsedMilliseconds + " ms", achou == 45 && t.ElapsedMilliseconds < 500);
        Console.WriteLine(falhas == 0 ? "Busca certa" : falhas + " falhas na busca");
        return falhas == 0 ? 0 : 1;
    }
}
