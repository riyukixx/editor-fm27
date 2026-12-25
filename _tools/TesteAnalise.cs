// Testa as contas de mod\Analise.cs fora do jogo.
using System;
using System.Collections.Generic;

namespace EditorInGame
{
    internal static class TesteAnalise
    {
        private static int falhas;

        private static void Ok(bool certo, string nome)
        {
            Console.WriteLine((certo ? "ok " : "FALHOU ") + nome);
            if (!certo) falhas++;
        }

        private static bool Perto(double a, double b) { return Math.Abs(a - b) < 0.005; }

        private static Ficha Novo(string nome, int grupo, params object[] pares)
        {
            var f = new Ficha { Nome = nome, Grupo = grupo };
            for (int i = 0; i < pares.Length; i += 2) f.N[(string)pares[i]] = Convert.ToDouble(pares[i + 1]);
            return f;
        }

        private static Dictionary<string, int> Pos(params object[] pares)
        {
            var d = new Dictionary<string, int>();
            foreach (string p in "PosGK PosDR PosDL PosDC PosWBR PosWBL PosDM PosMR PosML PosMC PosAMR PosAML PosAMC PosST".Split(' ')) d[p] = 1;
            for (int i = 0; i < pares.Length; i += 2) d[(string)pares[i]] = (int)pares[i + 1];
            return d;
        }

        private static bool Tem(List<string> l, string parte) { return l.Exists(delegate(string s) { return s.Contains(parte); }); }

        private static int Main()
        {
            Ficha a = Novo("A", 3, "Min", 450, "Gols", 5, "xG", 2.0, "PasseOk", 80, "PasseT", 100, "Perdas", 50, "Tit", 5, "Nota", 7.5);
            Ok(Perto(a.Por90("Gols"), 1) && Perto(a.Pct("PasseOk", "PasseT"), 80), "por 90 e porcentagem");
            Ok(Novo("Z", 3).Por90("Gols") == 0 && Novo("Z", 3).Pct("PasseOk", "PasseT") == 0, "sem minutos nao divide por zero");

            Ok(Analise.GrupoDe(Pos("PosGK", 20)) == 0 && Analise.GrupoDe(Pos("PosDC", 20)) == 1 && Analise.GrupoDe(Pos("PosST", 20, "PosAML", 18)) == 3, "funcao simples");
            Ok(Analise.GrupoDe(Pos("PosDC", 20, "PosDM", 18, "PosMC", 20, "PosAMR", 20)) == 2, "funcao com varias posicoes vai para a que tem mais");
            Ok(Analise.GrupoDe(Pos("PosDL", 14)) == 1 && Analise.GrupoDe(null) == -1, "funcao sem posicao natural e sem mapa");

            Func<Dictionary<string, int>, bool> frente = delegate(Dictionary<string, int> p) { var x = new Ficha(); Analise.Classificar(x, p); return x.Ofensivo; };
            Ok(frente(Pos("PosAMC", 20, "PosMC", 12)) && frente(Pos("PosMR", 20)) && !frente(Pos("PosDM", 20, "PosMC", 18)) && !frente(Pos("PosMC", 20, "PosAMC", 20)) && !frente(Pos("PosST", 20)) && !frente(null), "meia ofensivo separado do volante");
            Func<Dictionary<string, int>, bool> lado = delegate(Dictionary<string, int> p) { var x = new Ficha(); Analise.Classificar(x, p); return x.Lateral; };
            Ok(lado(Pos("PosDR", 20, "PosDC", 12)) && lado(Pos("PosWBL", 20)) && !lado(Pos("PosDC", 20, "PosDL", 15)) && !lado(Pos("PosDC", 20, "PosDR", 20)) && !lado(Pos("PosML", 20)) && !lado(null), "lateral separado do zagueiro");

            Ficha b = Novo("B", 3, "Min", 900, "Gols", 2, "PasseOk", 180, "PasseT", 200, "Perdas", 50, "Tit", 10, "Nota", 7.0);
            Ficha c = Novo("C", 3, "Min", 300, "Gols", 2, "PasseOk", 70, "PasseT", 100, "Perdas", 50, "Tit", 1, "Nota", 7.0, "Assist", 2);
            Ficha pouco = Novo("P", 3, "Min", 20, "Gols", 1);
            var todos = new List<Ficha> { a, b, c, pouco };
            List<Ficha> col = Analise.Colegas(a, 3, todos);
            Ok(col.Count == 2 && !col.Contains(a) && !col.Contains(pouco), "colegas: sem ele e sem amostra pequena");
            List<Comparacao> cs = Analise.Comparar(a, 3, todos);
            Comparacao gols = cs.Find(delegate(Comparacao x) { return x.M.Nome == "Gols"; });
            Ok(Perto(gols.Media, 4 * 90 / 1200.0) && gols.Juizo == 1, "media pesada pelos minutos");
            Comparacao passe = cs.Find(delegate(Comparacao x) { return x.M.Nome == "Passes certos"; });
            Ok(Perto(passe.Media, 250 / 3.0) && passe.Juizo == 0, "media da porcentagem pesada pelas tentativas");
            Comparacao perdas = cs.Find(delegate(Comparacao x) { return x.M.Nome == "Bolas perdidas"; });
            Ok(perdas.Valor > perdas.Media && perdas.Juizo == -1, "perder mais bolas e pior");
            Ok(Analise.Extremos(cs, 1, 3).Contains("gols") && Analise.Extremos(cs, -1, 3).Contains("bolas perdidas"), "pontos fortes e fracos");
            Ok(Analise.Comparar(Novo("G", 0, "Min", 900, "Sofridos", 9), 0, todos).TrueForAll(delegate(Comparacao x) { return x.Juizo == 0; }), "sem colegas nao julga");

            Ok(Analise.Melhor(todos, delegate(Ficha f) { return f.Por90("Gols"); }, true) == a, "melhor por 90 ignora amostra pequena");
            Ok(Analise.Melhor(todos, delegate(Ficha f) { return f.V("Defesas"); }, false) == null, "sem destaque quando todos tem zero");
            Ok(Analise.F(7.256, 2) == "7,26" && Analise.F(25, 0) == "25", "numero com virgula");

            Ok(Analise.F(Analise.Corta(7.28499984741211), 2) == "7,28" && Analise.F(Analise.Corta(7), 2) == "7,00", "nota cortada como no jogo");
            List<string> l = Analise.Leitura(todos, 10, 3, 5);
            Ok(Tem(l, "3º") && Tem(l, "aproveitando mais") && Tem(l, "dos 10 gols"), "leitura: posicao, finalizacao e dependencia");
            Ok(Tem(l, "C foi titular em só 1"), "leitura: reserva que rende mais");
            Ok(!Tem(l, "São só"), "leitura: dez jogos nao e amostra pequena");
            Ok(Analise.Leitura(new List<Ficha>(), 0, 0, 0).Count == 0, "leitura vazia nao quebra");
            List<string> g = Analise.Leitura(new List<Ficha> { Novo("G", 0, "Min", 900, "Evitados", -2.5, "Condicao", 80, "Tit", 10, "Nota", 6.5), a }, 9, 5, 5);
            Ok(Tem(g, "sofreu 2,5 gols a mais") && Tem(g, "G (80%)") && Tem(g, "São só 9") && !Tem(g, "imprensa"), "leitura: goleiro, cansaco e poucos jogos");
            Ok(!Tem(g, "nota mais baixa") && Tem(Analise.Leitura(new List<Ficha> { a, b, Novo("R", 1, "Min", 900, "Tit", 10, "Nota", 6.6) }, 10, 0, 0), "R tem a nota mais baixa"), "leitura: nota baixa so de linha");

            Medida mg = Array.Find(Analise.Medidas(3), delegate(Medida m) { return m.Nome == "Gols"; }), mp = Array.Find(Analise.Medidas(3), delegate(Medida m) { return m.Nome == "Bolas perdidas"; });
            Ok(Analise.Posicao(mg, a, new List<Ficha> { b, c }) == 1 && Analise.Posicao(mg, b, new List<Ficha> { a, c }) == 3 && Analise.Posicao(mp, b, new List<Ficha> { a, c }) == 1, "posicao na liga: mais e melhor, e menos e melhor nas bolas perdidas");
            Ok(Analise.MinimoDaLiga(4) == 180 && Analise.MinimoDaLiga(20) == 450 && Analise.Colegas(a, 3, todos, 450).Count == 1, "minimo de minutos na liga");
            Ok(Analise.Cartoes(1, 0) == "1 amarelo e 0 vermelhos" && Analise.Cartoes(3, 1) == "3 amarelos e 1 vermelho", "texto dos cartoes");
            Ok(Analise.Resultado(3) + Analise.Resultado(2) + Analise.Resultado(1) + Analise.Resultado(0) + Analise.Resultado(9) == "VEED?", "forma: os dois tipos de empate");
            Ficha fora = Novo("F", 3, "Min", 900, "Gols", 20); fora.EmprestadoAo = "Napoli";
            Ok(!Analise.Colegas(a, 3, new List<Ficha> { a, b, fora }).Contains(fora) && Analise.Colegas(fora, 3, new List<Ficha> { a, b, fora }).Count == 2, "emprestado nao entra na media, mas pode ser comparado");
            Ficha gk = Novo("GK", 0, "Min", 3240), resto = Novo("L", 1, "Min", 33492);
            List<string> cob = Analise.Cobertura(new List<Ficha> { gk, resto }, 38);
            Ok(cob.Count == 1 && cob[0].Contains("36 dos 38"), "cobertura: goleiro que ja saiu");
            Ok(Tem(Analise.Cobertura(new List<Ficha> { Novo("GK", 0, "Min", 900), Novo("L", 1, "Min", 7200) }, 10), "80%"), "cobertura: jogadores que ja sairam");
            Ok(Tem(Analise.Cobertura(new List<Ficha> { Novo("GK", 0, "Min", 900), Novo("L", 1, "Min", 12000) }, 10), "outro clube"), "cobertura: numeros a mais");
            Ok(Analise.Cobertura(new List<Ficha> { Novo("GK", 0, "Min", 900), Novo("L", 1, "Min", 8950) }, 10).Count == 0 && Analise.Cobertura(new List<Ficha>(), 0).Count == 0, "cobertura completa ou sem jogos nao avisa");

            Ficha corre = Novo("K", 1, "Min", 900, "Km", 110, "Piques", 14.5, "Cortes", 40, "Bloqueios", 10, "Chances", 5), para = Novo("L", 1, "Min", 900, "Km", 95, "Piques", 14, "Cortes", 20, "Bloqueios", 10, "Chances", 5);
            List<Comparacao> cn = Analise.Comparar(corre, 1, new List<Ficha> { corre, para });
            Func<string, Comparacao> da = delegate(string nome) { return cn.Find(delegate(Comparacao x) { return x.M.Nome == nome; }); };
            Ok(Perto(da("Km corridos").Valor, 11) && da("Km corridos").Juizo == 1 && Perto(da("Piques").Valor, 14.5) && da("Piques").Juizo == 0, "km por 90 minutos, e piques como o jogo da");
            Ok(Perto(da("Cortes").Valor, 4) && da("Cortes").Juizo == 1 && Perto(da("Bloqueios").Valor, 1) && Perto(da("Chances criadas").Valor, 0.5), "cortes, bloqueios e chances criadas por 90");
            Ok(Analise.Erros(0) == "" && Analise.Erros(1) == ", 1 erro que virou gol" && Analise.Erros(2) == ", 2 erros que viraram gol", "texto dos erros");

            Console.WriteLine(falhas == 0 ? "Analise certa" : falhas + " falhas na analise");
            return falhas == 0 ? 0 : 1;
        }
    }
}
