// Testa mod\Duelo.cs fora do FM.
using System;
using System.Collections.Generic;
using EditorInGame;

internal static class TesteDuelo
{
    private static int falhas;

    private static void Ver(string o, bool certo)
    {
        Console.WriteLine((certo ? "ok " : "FALHOU ") + o);
        if (!certo) falhas++;
    }

    private static Ficha F(int grupo, double min, double gols, double nota)
    {
        var f = new Ficha { Grupo = grupo };
        f.N["Min"] = min;
        f.N["J"] = 10;
        f.N["Gols"] = gols;
        f.N["Nota"] = nota;
        return f;
    }

    private static LinhaDoDuelo Acha(List<LinhaDoDuelo> l, string nome) { return l.Find(delegate(LinhaDoDuelo x) { return x.Nome == nome; }); }

    private static string Nomes(List<LinhaDoDuelo> l) { return string.Join(",", l.ConvertAll(delegate(LinhaDoDuelo x) { return x.Nome; }).ToArray()); }

    private static string Curtos(string a, string b, int x, int y) { return string.Join("|", Duelo.Curtos(a, b, x, y)); }

    private static int Main()
    {
        Ver("maior vence", Duelo.Linha("x", 15, 11, Melhor.Maior).Vence == 0 && Duelo.Linha("x", 11, 15, Melhor.Maior).Vence == 1);
        Ver("menor vence", Duelo.Linha("x", 15, 11, Melhor.Menor).Vence == 1 && Duelo.Linha("x", 11, 15, Melhor.Menor).Vence == 0);
        Ver("empate", Duelo.Linha("x", 11, 11, Melhor.Maior).Vence == -1);
        Ver("so informa: ninguem vence", Duelo.Linha("x", 15, 11, Melhor.Nenhum).Vence == -1);
        Ver("igual na tela empata", Duelo.Linha("x", 0.501, 0.499, Melhor.Maior, 2, "").Vence == -1);
        LinhaDoDuelo l = Duelo.Linha("x", null, 82.4, Melhor.Maior, 0, "%");
        Ver("sem numero: traco e ninguem vence", l.Vence == -1 && l.Textos[0] == "-" && l.Textos[1] == "82%");

        Ver("nome curto: o primeiro", Curtos("Kylian Mbappé", "Erling Haaland", 28, 26) == "Kylian|Erling");
        Ver("primeiro igual: o ultimo", Curtos("Breno Bidon", "breno Lopes", 22, 27) == "Bidon|Lopes");
        Ver("tudo igual: a idade", Curtos("Max Dowman", "Max Dowman", 17, 19) == "Dowman 17|Dowman 19");
        Ver("tudo igual, ate a idade", Curtos("Max Dowman", "Max Dowman", 17, 17) == "Dowman (1)|Dowman (2)");
        Ver("um nome so", Curtos("Memphis", "Memphis Depay", 30, 30) == "Memphis|Depay");
        Ver("sem nome", Curtos("", "Ana", 1, 1) == "1|2");

        var linhas = new List<LinhaDoDuelo> {
            Duelo.Linha("a", 12, 10, Melhor.Maior), Duelo.Linha("b", 18, 10, Melhor.Maior), Duelo.Linha("c", 9, 7, Melhor.Maior),
            Duelo.Linha("d", 5, 6, Melhor.Maior), Duelo.Linha("e", 5, 5, Melhor.Maior) };
        Ver("onde leva: maior vantagem primeiro, empate na ordem", Nomes(Duelo.Leva(linhas, 0)) == "b,a,c" && Nomes(Duelo.Leva(linhas, 1)) == "d");
        Ver("frase", Duelo.Frase(linhas, "Ana", "Bia") == "Ana é melhor em 3 atributos e Bia em 1. Em 1 empatam.");

        Ficha a = F(3, 900, 5, 7.129), b = F(3, 1800, 8, 7.121), pouco = F(3, 60, 1, 0), gol = F(0, 900, 0, 6.8);
        List<LinhaDoDuelo> t = Duelo.Totais(a, b), x90 = Duelo.Taxas(a, b);
        Ver("totais: gols do segundo; minutos so informam", Acha(t, "Gols").Vence == 1 && Acha(t, "Minutos").Vence == -1 && Acha(t, "Minutos").Textos[1] == "1800");
        Ver("nota cortada como no jogo", Acha(t, "Nota média").Textos[0] == "7,12" && Acha(t, "Nota média").Vence == -1);
        Ver("por 90 minutos: gols do primeiro", Acha(x90, "Gols").Vence == 0 && Acha(x90, "Gols").Textos[0] == "0,50" && Acha(x90, "Gols").Textos[1] == "0,40");
        Ver("porcentagem sem tentativa: traco", Acha(x90, "Passes certos").Textos[0] == "-");
        Ver("menos de 90 minutos: sem taxa e sem nota", Acha(Duelo.Taxas(a, pouco), "Gols").Textos[1] == "-" && Acha(Duelo.Totais(a, pouco), "Nota média").Textos[1] == "-");
        Ver("goleiro contra jogador de linha: sem taxas", Duelo.Taxas(a, gol).Count == 0 && !Duelo.DaParaComparar(a, gol));
        Ver("dois goleiros: medidas de goleiro, sem gols nos totais", Acha(Duelo.Taxas(gol, gol), "Defesas") != null && Acha(Duelo.Totais(gol, gol), "Gols") == null);
        a.N["Perdas"] = 100;
        b.N["Perdas"] = 100;
        Ver("bolas perdidas: menos e melhor", Acha(Duelo.Taxas(a, b), "Bolas perdidas").Vence == 1);
        Console.WriteLine(falhas == 0 ? "Comparacao certa" : falhas + " falhas na comparacao");
        return falhas == 0 ? 0 : 1;
    }
}
