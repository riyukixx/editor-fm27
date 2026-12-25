// Testa mod\Reforcos.cs fora do FM.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using EditorInGame;

internal static class TesteReforcos
{
    private static int falhas;
    private static readonly DateTime Hoje = new DateTime(2027, 6, 13);
    private static readonly HashSet<int> Ninguem = new HashSet<int>();

    private static void Ver(string o, bool certo)
    {
        Console.WriteLine((certo ? "ok " : "FALHOU ") + o);
        if (!certo) falhas++;
    }

    private static int Bit(string sigla)
    {
        for (int i = 0; i < Busca.Posicoes.GetLength(0); i++) if (Busca.Posicoes[i, 1] == sigla) return 1 << i;
        throw new ArgumentException(sigla);
    }

    private static Nomeado N(uint uid, int ca, int pa, DateTime nasceu, int posicoes, DateTime? fim)
    {
        return new Nomeado { Uid = uid, Indice = (int)uid, Nome = "J" + uid, CA = ca, PA = pa, NascAno = nasceu.Year, NascDia = nasceu.DayOfYear, Posicoes = posicoes, Naturais = posicoes,
            FimAno = fim.HasValue ? fim.Value.Year : Reforcos.SemContrato, FimDia = fim.HasValue ? fim.Value.DayOfYear : 0 };
    }

    private static string Quem(List<Nomeado> todos, FiltroDeReforcos f, HashSet<int> menos, int maximo)
    {
        int total;
        var s = new List<string>();
        foreach (Nomeado n in Reforcos.Procurar(todos, f, Hoje, menos, maximo, out total)) s.Add(n.Uid.ToString());
        return string.Join(",", s.ToArray()) + "/" + total;
    }

    private static string Quem(List<Nomeado> todos, FiltroDeReforcos f) { return Quem(todos, f, Ninguem, 100); }

    private static int Main()
    {
        var l = new List<Nomeado> {
            N(1, 100, 150, new DateTime(2007, 6, 13), Bit("LD"), new DateTime(2027, 12, 13)),              // faz 20 hoje; contrato acaba em 6 meses exatos
            N(2, 120, 150, new DateTime(2007, 6, 14), Bit("LE") | Bit("ZAG"), new DateTime(2027, 12, 14)), // 19 anos; passa um dia dos 6 meses
            N(3, 150, 160, new DateTime(1997, 1, 1), Bit("ATA"), new DateTime(2028, 6, 13)),               // 30 anos; um ano exato
            N(4, 90, 90, new DateTime(1990, 1, 1), Bit("GOL"), null),                                      // 37 anos, sem clube
            N(5, 130, 140, new DateTime(2000, 2, 29), Bit("ZAG"), new DateTime(2031, 6, 30)) };            // 27 anos
        Ver("sem filtro: todos, pelo PA e depois pelo CA", Quem(l, new FiltroDeReforcos()) == "3,2,1,5,4/5");
        Ver("uma posicao", Quem(l, new FiltroDeReforcos { Posicoes = Bit("ZAG") }) == "2,5/2");
        Ver("duas posicoes: serve qualquer uma", Quem(l, new FiltroDeReforcos { Posicoes = Bit("LD") | Bit("LE") }) == "2,1/2");
        Ver("idade ate 19: quem faz 20 hoje fica fora", Quem(l, new FiltroDeReforcos { IdadeAte = 19 }) == "2/1");
        Ver("idade de 20 a 27", Quem(l, new FiltroDeReforcos { IdadeDe = 20, IdadeAte = 27 }) == "1,5/2");
        Ver("CA e PA minimos contam o proprio valor", Quem(l, new FiltroDeReforcos { CA = 120, PA = 150 }) == "3,2/2");
        Ver("contrato ate 6 meses", Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.SeisMeses }) == "1/1");
        Ver("contrato ate 1 ano", Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.UmAno }) == "3,2,1/3");
        Ver("sem clube", Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.SemClube }) == "4/1");
        Ver("ordem por CA", Quem(l, new FiltroDeReforcos { Ordem = OrdemDosReforcos.CA }) == "3,5,2,1,4/5");
        Ver("ordem por idade: mais novo primeiro", Quem(l, new FiltroDeReforcos { Ordem = OrdemDosReforcos.Idade }) == "2,1,5,3,4/5");
        for (int i = 0; i < 4; i++) l[i == 3 ? 4 : i].Salario = new[] { 900, 0, 5000, -1 }[i];
        Ver("ordem por salario: sem clube, o mais barato, e no fim quem nao se sabe", Quem(l, new FiltroDeReforcos { Ordem = OrdemDosReforcos.Salario }) == "4,2,1,3,5/5");
        Ver("ordem por contrato: sem clube e quem acaba antes", Quem(l, new FiltroDeReforcos { Ordem = OrdemDosReforcos.Contrato }) == "4,1,2,3,5/5");
        Ver("o elenco do usuario nao entra", Quem(l, new FiltroDeReforcos(), new HashSet<int> { 3, 4 }, 100) == "2,1,5/3");
        Ver("corta a lista, mas conta todos", Quem(l, new FiltroDeReforcos(), Ninguem, 2) == "3,2/5");
        l[4].FimAno = Reforcos.ContratoDesconhecido;
        Ver("contrato que nao li nao passa por sem clube nem por prazo", Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.SemClube }) == "4/1" && Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.UmAno }) == "3,2,1/3" && Reforcos.Contrato(l[4]) == "sem data");
        l[4].FimAno = 2026;
        l[4].FimDia = 365;
        Ver("contrato ja vencido nao conta como prestes a acabar", Quem(l, new FiltroDeReforcos { Prazo = PrazoDoContrato.UmAno }) == "3,2,1/3");
        l[4].NascAno = 0;
        Ver("nascimento absurdo fica fora", Reforcos.Idade(l[4], Hoje) == -1 && Quem(l, new FiltroDeReforcos()) == "3,2,1,4/4");
        Ver("mes e ano do contrato", Reforcos.Contrato(l[0]) == "12/2027" && Reforcos.Contrato(l[3]) == "sem clube");
        var p = N(9, 1, 1, Hoje, Bit("ZAG") | Bit("LD") | Bit("VOL") | Bit("ATA"), null);
        p.Naturais = Bit("ATA");
        Ver("posicoes: a natural primeiro, e corta", Reforcos.Posicoes(p, 3) == "ATA, ZAG, LD\u2026" && Reforcos.Posicoes(p, 4) == "ATA, ZAG, LD, VOL");
        p.Posicoes = p.Naturais = 0;
        Ver("sem posicao", Reforcos.Posicoes(p, 3) == "-");
        var f = new FiltroDeReforcos();
        f.MudarIdade(true, 20);
        f.MudarIdade(false, 23);
        Ver("idade minima empurra a maxima", f.IdadeDe == 23 && f.IdadeAte == 23);
        f.MudarIdade(true, 5);
        Ver("idade para no limite", f.IdadeDe == FiltroDeReforcos.IdadeMinima && f.IdadeAte == FiltroDeReforcos.IdadeMinima);
        var muitos = new List<Nomeado>();
        for (uint i = 1; i <= 220000; i++) muitos.Add(N(i, (int)(i % 180), (int)(i % 200), new DateTime(1988 + (int)(i % 22), 5, 5), 1 << (int)(i % 14), new DateTime(2028, 6, 30)));
        Stopwatch t = Stopwatch.StartNew();
        string todos = Quem(muitos, new FiltroDeReforcos(), Ninguem, 300);
        Ver("220 mil jogadores sem filtro em " + t.ElapsedMilliseconds + " ms", todos.EndsWith("/220000") && t.ElapsedMilliseconds < 1000);
        Console.WriteLine(falhas == 0 ? "Reforcos certos" : falhas + " falhas nos reforcos");
        return falhas == 0 ? 0 : 1;
    }
}
