// Testa as travas da edicao pelo app (mod\Conferencia.cs) com um jogo de mentira, sem o FM.
using System;
using System.Collections.Generic;

namespace EditorInGame
{
    internal static class TesteConferencia
    {
        private static int falhas;
        private static Dictionary<string, int> v;
        private static Dictionary<string, string> jogo;
        private static readonly int[] bits = { 0, 1, 2, 8, 9 };

        private static void Ok(bool certo, string nome)
        {
            Console.WriteLine((certo ? "ok " : "FALHOU ") + nome);
            if (!certo) falhas++;
        }

        private static string Jogo(string s)
        {
            string t;
            return jogo.TryGetValue(s, out t) ? t : null;
        }

        private static string Data(int ano, int dia) { return "Data1 = " + (((uint)ano << 17) | ((uint)dia << 8)) + ", Data2 = 0"; }

        // Um jogador inteiro, com o jogo mostrando o mesmo que a memoria.
        private static void Montar()
        {
            v = new Dictionary<string, int>();
            jogo = new Dictionary<string, string>();
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) { v[Rotulos.Campos[i, 0]] = 60; jogo["Attribute" + Rotulos.Campos[i, 0]] = "12"; }
            for (int i = 0; i < Rotulos.DoGoleiro.GetLength(0); i++) { v[Rotulos.DoGoleiro[i, 0]] = 10; jogo["Attribute" + Rotulos.DoGoleiro[i, 0] + "/PropertyValue"] = "2"; }
            for (int i = 0; i < Rotulos.Posicoes.GetLength(0); i++) v[(string)Rotulos.Posicoes[i, 0]] = 1;
            v["PosST"] = 20;
            v["PosAMC"] = 15;
            jogo["Position"] = ((1 << 14) | (1 << 13)).ToString();
            jogo["NaturalPositionMask"] = (1 << 14).ToString();
            v["PeEsquerdo"] = 100;
            v["PeDireito"] = 40;
            jogo[Conferencia.Pe] = Memoria.PePreferido(100, 40).ToString();
            v["Altura"] = 180; v["Condicao"] = 9500; v["Ritmo"] = 8000; v["Cansaco"] = 50; v["NascAno"] = 2005; v["NascDia"] = 100;
            jogo["Height"] = "180"; jogo["Condition"] = "95"; jogo["Sharpness"] = "80"; jogo["Fatigue"] = "50"; jogo["DateOfBirth"] = Data(2005, 100);
            for (int i = 0; i < 8; i++) v["Carac" + i] = 0;
            v["Carac0"] = 3;
            jogo["PlayerTraitsVisible"] = "True";
            jogo["PlayerTraitsCount"] = "2";
        }

        private static readonly Dictionary<string, int> antes = new Dictionary<string, int>();
        private static readonly Func<string, int, List<int>> igual = delegate(string c, int agora) { return new List<int> { agora }; };

        /// O campo ja valeu "velho" antes de uma edicao nossa.
        private static Func<string, int, List<int>> Ja(string campo, int velho) { return delegate(string c, int agora) { return c == campo ? new List<int> { agora, velho } : new List<int> { agora }; }; }

        private static Dictionary<string, string> Conferir(bool doElenco)
        {
            bool sem;
            return Conferencia.Jogador(v, doElenco, Jogo, delegate(string c, int agora) { int x; return antes.TryGetValue(c, out x) ? new List<int> { agora, x } : new List<int> { agora }; }, bits, delegate(int n) { return n == 5; }, out sem);
        }

        private static string So(Dictionary<string, string> r)
        {
            var k = new List<string>(r.Keys);
            k.Sort();
            return string.Join(" ", k.ToArray());
        }

        private static void Jogador()
        {
            Montar();
            Ok(So(Conferir(true)) == "", "tudo igual: libera tudo");
            v["Passing"] = 90;
            Ok(So(Conferir(true)) == "geral", "um atributo diferente: bloqueia o jogador");
            antes["Passing"] = 60;
            Ok(So(Conferir(true)) == "", "o jogo ainda mostra o de antes da nossa edicao: libera");
            antes.Clear();

            Montar();
            for (int i = 0; i < 20; i++) jogo.Remove("Attribute" + Rotulos.Campos[i, 0]);
            Ok(So(Conferir(true)) == "geral", "poucos atributos mostrados no elenco: bloqueia");
            Ok(So(Conferir(false)) == "", "de fora, valem a altura e as posicoes");
            jogo["AttributeMarking"] = "11-16";
            Ok(So(Conferir(false)) == "", "de fora, faixa que contem o valor");
            jogo["AttributeMarking"] = "14-16";
            Ok(Conferir(false).ContainsKey("geral"), "de fora, faixa que nao contem");
            Montar();
            jogo["Height"] = "181";
            Ok(So(Conferir(false)) == "fisico geral", "de fora, altura diferente: bloqueia tudo");
            Ok(So(Conferir(true)) == "fisico", "do elenco, altura diferente: so o fisico");
            Montar();
            jogo.Remove("DateOfBirth");
            Ok(So(Conferir(false)) == "fisico geral", "de fora, sem a data de nascimento: bloqueia");

            Montar();
            jogo["Position"] = (1 << 14).ToString();
            Ok(So(Conferir(true)) == "posicoes" && So(Conferir(false)) == "geral posicoes", "posicao diferente");
            Montar();
            jogo[Conferencia.Pe] = "2";
            Ok(So(Conferir(true)) == "pes", "pe diferente");
            jogo[Conferencia.Pe] = "5";
            Ok(So(Conferir(true)) == "", "pe desconhecido: vale a conferencia do jogador");
            Montar();
            jogo["AttributeReflexes/PropertyValue"] = "9";
            Ok(So(Conferir(true)) == "goleiro", "atributo de goleiro diferente");
            jogo.Remove("AttributeReflexes/PropertyValue");
            Ok(So(Conferir(true)) == "goleiro" && So(Conferir(false)) == "", "atributo de goleiro sem resposta: so bloqueia no elenco");
            Montar();
            jogo["PlayerTraitsCount"] = "3";
            Ok(So(Conferir(true)) == "caracteristicas", "quantidade de caracteristicas diferente");
            jogo["PlayerTraitsCount"] = "5";
            Ok(So(Conferir(true)) == "", "a quantidade de antes da nossa edicao vale");
            Montar();
            jogo["Condition"] = "-1";
            bool sem;
            Ok(Conferencia.Jogador(v, true, Jogo, igual, bits, delegate { return false; }, out sem).Count == 0 && sem, "lesionado: condicao sem conferencia");
            v = new Dictionary<string, int> { { "PA", 100 } };
            for (int i = 0; i < Rotulos.Campos.GetLength(0); i++) v[Rotulos.Campos[i, 0]] = 60;
            Ok(So(Conferir(true)) == "caracteristicas fisico goleiro pes posicoes" && Conferir(false).ContainsKey("geral"), "sem os mapas extras");

            Montar();
            var contrato = new Dictionary<string, int> { { "Salario", 1000 }, { "FimAno", 2030 }, { "FimDia", 181 }, { "InicioAno", 2026 } };
            Ok(Conferencia.Contrato(contrato, Jogo, igual).Contains("não informou"), "contrato sem resposta");
            jogo[Conferencia.Salario] = "1000";
            jogo[Conferencia.Fim] = Data(2030, 181);
            Ok(Conferencia.Contrato(contrato, Jogo, igual) == null && Conferencia.Contrato(null, Jogo, igual) != null, "contrato igual");
            jogo[Conferencia.Salario] = "1100";
            Ok(Conferencia.Contrato(contrato, Jogo, igual).Contains("por alto"), "salario estimado");
            jogo[Conferencia.Fim] = Data(2031, 181);
            Ok(Conferencia.Contrato(contrato, Jogo, igual).Contains("não bate"), "fim diferente");
            Ok(Conferencia.Clube(7, Jogo, null).Contains("não informou"), "clube sem resposta");
            jogo[Conferencia.ClubeDoContrato] = "7";
            Ok(Conferencia.Clube(7, Jogo, null) == null && Conferencia.Clube(8, Jogo, null) != null && Conferencia.Clube(8, Jogo, 7) == null, "clube igual, diferente e recem transferido");
            var lesao = new Dictionary<string, int> { { "Lesao0", 5 } };
            Ok(Conferencia.DaLesao(lesao, Jogo) != null, "lesao sem resposta");
            jogo["IsInjured"] = "True";
            Ok(Conferencia.DaLesao(lesao, Jogo) == null && Conferencia.DaLesao(new Dictionary<string, int>(), Jogo) != null, "lesao igual e diferente");
        }

        private static MapaContrato MapaDoContrato()
        {
            string arquivo = System.IO.Path.GetTempFileName();
            System.IO.File.WriteAllText(arquivo, "{ \"build\": \"b\", \"campos\": { \"Lealdade\": 56, \"EntrouDia\": 76, \"EntrouAno\": 78, \"Tempo\": 84, \"TempoAntes\": 85, \"Felicidade\": 90, \"Satisfacao\": 92, \"Camisa\": 93, \"TempoFuturo\": 184, \"AnoDoFuturo\": 188 }, \"lista\": 104, \"vaga\": true, \"itens\": [ \"0|dinheiro|MinimumFeeReleaseClauseValue||Rescisão\", \"3|porcento|YearlyWageIncrease||Aumento\", \"13|valor+jogos|WeeklyWageAfterLeagueGames|N|Salário após jogos\", \"30|fixo|||Lesão\", \"32|dinheiro|AppearanceBonus||Presença\" ], \"tempos\": [ \"1|24|Estrela\", \"3|22|Titular\", \"14|4|Time B\", \"15|21|Goleiro Titular\", \"22|3|Excedentário\" ] }");
            MapaContrato m = MapaContrato.Carregar(arquivo);
            System.IO.File.Delete(arquivo);
            return m;
        }

        private static void Item(Dictionary<string, int> d, int i, int tipo, int valor, int extra) { d["Item" + i + "Tipo"] = tipo; d["Item" + i + "Valor"] = valor; d["Item" + i + "Extra"] = extra; }

        private static void Detalhes()
        {
            MapaContrato m = MapaDoContrato();
            var d = new Dictionary<string, int> { { "Lealdade", 2735 }, { "Tempo", 3 }, { "Camisa", 47 }, { "Felicidade", 80 }, { "Satisfacao", 60 }, { "Futuro0", 0 }, { "Itens", 3 }, { "Lugares", 4 } };
            Item(d, 0, 32, 5898, 65535); Item(d, 1, 3, -1, 15); Item(d, 2, 0, 395641536, 65535); Item(d, 3, 0, 0, 0);
            Action doJogo = delegate
            {
                jogo = new Dictionary<string, string> { { Conferencia.Lealdade, "623580" }, { Conferencia.Tempo, "22" }, { Conferencia.Camisa, "47" }, { Conferencia.Felicidade, "80" }, { "FullContract/AppearanceBonus/SortValue", "5898" }, { "FullContract/YearlyWageIncrease/SortValue", "15" },
                    { "FullContract/MinimumFeeReleaseClauseValue/SortValue", "395641536" }, { "FullContract/WeeklyWageAfterLeagueGames/SortValue", "0" } };
            };
            var velhos = new HashSet<string>();
            Func<bool, string> so = delegate(bool doElenco) { return So(Conferencia.Detalhes(m, d, doElenco, Jogo, igual, delegate(int t, int n) { return velhos.Contains(t + " " + n); })); };
            doJogo();
            Ok(so(true) == "", "detalhes do contrato iguais: libera tudo");
            Ok(so(false) == "camisa felicidade", "de fora do elenco, nem camisa nem felicidade");
            foreach (string s in Conferencia.PerguntasDosDetalhes(m)) Ok(jogo.ContainsKey(s), "pergunta " + s);
            jogo[Conferencia.Lealdade] = "623581";
            Ok(so(true) == "acordo", "lealdade diferente");
            doJogo();
            jogo["FullContract/AppearanceBonus/SortValue"] = "5000";
            Ok(so(true) == "acordo", "bonus diferente");
            velhos.Add("32 5000");
            Ok(so(true) == "", "o jogo ainda mostra o bonus de antes da nossa edicao");
            doJogo();
            jogo["FullContract/WeeklyWageAfterLeagueGames/SortValue"] = "900";
            Ok(so(true) == "acordo", "o jogo mostra uma clausula que a memoria nao tem");
            doJogo();
            jogo[Conferencia.Tempo] = "2";
            Ok(so(true) == "camisa felicidade tempo", "emprestado");
            jogo[Conferencia.Tempo] = "1";
            Ok(so(true) == "tempo", "tempo de jogo nao observado");
            jogo[Conferencia.Tempo] = "24"; jogo[Conferencia.Camisa] = "46"; jogo[Conferencia.Felicidade] = "79";
            Ok(so(true) == "camisa felicidade tempo", "tempo, camisa e felicidade diferentes");
            jogo.Clear();
            Ok(so(true) == "acordo camisa felicidade tempo", "sem resposta, nada");

            var nada = new Dictionary<string, int>();
            Func<Dictionary<string, int>, string> pode = delegate(Dictionary<string, int> novos) { return Regras.Detalhes(m, d, novos, nada, false, delegate(int n) { return n == 10 ? "Fulano" : null; }); };
            Func<string, int, string> um = delegate(string c, int x) { return pode(new Dictionary<string, int> { { c, x } }); };
            Ok(um("Camisa", 9) == null && um("Camisa", 0) != null && um("Camisa", 100) != null && um("Camisa", 10).Contains("Fulano"), "camisa livre, fora da faixa e com dono");
            Ok(um("Felicidade", 100) == null && um("Satisfacao", 101) != null && um("Lealdade", 0) == null && um("Lealdade", -1) != null, "felicidade e lealdade");
            Ok(um("Tempo", 1) == null && um("Tempo", 15) != null && um("Tempo", 14) != null && um("Tempo", 2) != null && um("Tempo", 0) != null && um("Futuro0", 0) == null && um("Futuro0", 22) == null, "tempo de jogo que serve para ele");
            Ok(Regras.Detalhes(m, d, new Dictionary<string, int> { { "Tempo", 15 } }, nada, true, null) == null && Regras.Detalhes(m, d, new Dictionary<string, int> { { "Tempo", 3 } }, nada, true, null) != null && Regras.Detalhes(m, d, new Dictionary<string, int> { { "Tempo", 22 } }, nada, true, null) == null, "tempo de jogo de goleiro");
            Ok(um("Item0Valor", 6000) == null && um("Item0Valor", 0) != null && um("Item1Extra", 100) == null && um("Item1Extra", 101) != null && um("Item2Extra", 700) == null && um("Item0Extra", 700) != null, "valores de cada tipo");
            var x4 = new Dictionary<string, int> { { "Itens", 4 } };
            Ok(pode(x4) != null, "item novo sem valor");
            Item(x4, 3, 13, 9000, 20);
            Ok(pode(x4) == null, "item novo no lugar vago");
            Item(x4, 3, 3, -1, 20);
            Ok(pode(x4).Contains("já está"), "tipo repetido");
            Item(x4, 3, 30, -1, 65535);
            Ok(pode(x4) != null, "tipo que so da para ver");
            Item(x4, 3, 13, 9000, 20);
            x4["Itens"] = 5;
            Ok(pode(x4) != null, "sem lugar");
            var tira = new Dictionary<string, int> { { "Itens", 2 } };
            Item(tira, 0, 3, -1, 15); Item(tira, 1, 0, 395641536, 65535);
            Ok(pode(tira) == null, "tirar o primeiro: os outros descem");
            Ok(um("Item3Valor", 5) != null && um("Itens", 0) != null, "mexer no que nao existe e tirar tudo");
            Item(d, 0, 28, -1, 65535);
            Ok(pode(tira) != null, "nao tira o que nao conhece");
            Ok(um("Item1Extra", 20) == null, "mas mexe nos outros");
            Ok(Regras.Detalhes(m, d, new Dictionary<string, int> { { "Camisa", 255 } }, new Dictionary<string, int> { { "Camisa", 255 } }, false, null) == null, "voltar ao que era pode sempre");
            Ok(Regras.Grupo("jogador", "Item0Valor") == "acordo" && Regras.Grupo("jogador", "Futuro1") == "tempo" && Regras.Grupo("jogador", "Lugares") == null && Regras.Grupo("jogador", "AnoDoFuturo") == null, "os campos novos na ficha");
        }

        private static string Dinheiro(double x)
        {
            Func<double, string> n = delegate(double y) { return y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace("." , ","); };
            return x >= 1e6 ? n(x / 1e6) + "M €" : x >= 1000 ? n(x / 1000) + "m €" : n(x) + " €";
        }

        private static void Mercado()
        {
            Ok(Conferencia.MesmoDinheiro("825m €", 814000, Dinheiro) && Conferencia.MesmoDinheiro("1M €", 1040000, Dinheiro) && Conferencia.MesmoDinheiro("1M €", 996000, Dinheiro) && Conferencia.MesmoDinheiro("2,8M €", 2750000, Dinheiro) && Conferencia.MesmoDinheiro("58 €", 58, Dinheiro), "o arredondamento da lista de premios");
            Ok(!Conferencia.MesmoDinheiro("825m €", 750000, Dinheiro) && !Conferencia.MesmoDinheiro("1M €", 1000, Dinheiro) && !Conferencia.MesmoDinheiro("825m €", 825000000, Dinheiro) && !Conferencia.MesmoDinheiro("", 5, Dinheiro) && !Conferencia.MesmoDinheiro(null, 0, Dinheiro), "valores diferentes");

            MapaContrato mc = MapaDoContrato();
            var d = new Dictionary<string, int> { { "Lealdade", 2735 }, { "Itens", 2 } };
            Item(d, 0, 32, 5898, 65535); Item(d, 1, 3, -1, 15);
            Ok(Conferencia.BonusFixos(mc, d) == 2, "a lealdade e o bonus por presenca vem antes dos premios");
            var m = new Dictionary<string, int> { { "Situacao", 128 }, { "Lista", MapaMercado.SemData }, { "MotivoLista", 0 }, { "MotivoEmprestimo", 0 }, { "DataInicio", MapaMercado.Data(12 | 0x4000, 2025) }, { "Preco", -1 }, { "Premio0", 900000 }, { "Premio1", 140824 } };
            Action doJogo = delegate
            {
                jogo = new Dictionary<string, string> { { Conferencia.Venda, "2" }, { Conferencia.Emprestimo, "2" }, { Conferencia.Preco, "-1" }, { Conferencia.Comeco, Data(2025, 12) }, { Conferencia.Premios, "4" }, { Conferencia.Premios + "#2/AddOnValueString", "900m €" }, { Conferencia.Premios + "#3/AddOnValueString", "140m €" } };
            };
            Func<bool, Func<string, int, List<int>>, string> so = delegate(bool daqui, Func<string, int, List<int>> podem) { return So(Conferencia.Mercado(m, 5000000, daqui, 2, Jogo, podem, Dinheiro)); };
            doJogo();
            Ok(so(true, igual) == "", "mercado igual: libera tudo");
            Ok(so(false, igual) == "preco", "de outro clube, o preco nao");
            jogo[Conferencia.Preco] = "5000000";
            Ok(so(true, igual) == "", "sem preco pedido, o jogo pode responder o valor de mercado");
            jogo[Conferencia.Preco] = "7000000";
            Ok(so(true, igual) == "preco" && so(true, Ja("Preco", 7000000)) == "", "preco diferente e recem editado");
            doJogo();
            jogo[Conferencia.Venda] = "0";
            Ok(so(true, igual) == "situacao" && so(true, Ja("Situacao", 129)) == "" && so(true, Ja("Situacao", 136)) == "" && so(true, Ja("Situacao", 131)) == "situacao", "situacao diferente e recem editada");
            m["Situacao"] = 129 | 64;
            jogo[Conferencia.Emprestimo] = "1";
            Ok(so(true, igual) == "", "a venda e fora de emprestimo");
            m["Situacao"] = 2;
            jogo[Conferencia.Venda] = "2"; jogo[Conferencia.Emprestimo] = "0";
            Ok(so(true, igual) == "", "para emprestimo");
            m["Situacao"] = 128;
            doJogo();
            jogo[Conferencia.Comeco] = Data(2024, 12);
            Ok(so(true, igual) == "inicio" && so(true, Ja("DataInicio", MapaMercado.Data(12, 2024))) == "", "comeco do contrato diferente e recem editado");
            doJogo();
            jogo[Conferencia.Premios] = "5";
            Ok(so(true, igual) == "premios", "o jogo lista outra quantidade");
            jogo.Remove(Conferencia.Premios);
            Ok(so(true, igual) == "premios", "premios que o jogo nao mostra");
            doJogo();
            jogo[Conferencia.Premios + "#3/AddOnValueString"] = "200m €";
            Ok(so(true, igual) == "premios" && so(true, Ja("Premio1", 200000)) == "", "premio diferente e recem editado");
            jogo.Clear();
            Ok(so(true, igual) == "inicio preco premios situacao", "mercado sem resposta, nada");

            var hoje = new DateTime(2027, 6, 13);
            var fim = new DateTime(2030, 6, 30);
            var nada = new Dictionary<string, int>();
            Func<int, int, int, string> situacao = delegate(int f, int lista, int motivo) { return Regras.Mercado(m, new Dictionary<string, int> { { "Situacao", f }, { "Lista", lista }, { "MotivoLista", motivo } }, nada, hoje, fim); };
            int agora = MapaMercado.Data(164, 2027);
            Ok(situacao(129, agora, 2) == null && situacao(136, agora, 2) == null && situacao(130, MapaMercado.SemData, 0) == null && situacao(192, MapaMercado.SemData, 0) == null, "situacoes que existem");
            Ok(situacao(1, agora, 2) != null && situacao(128 | 66, MapaMercado.SemData, 0) != null && situacao(132, MapaMercado.SemData, 0) != null, "nao apaga o que nao conhece, nem junta o que se contradiz");
            Ok(situacao(129, MapaMercado.SemData, 2) != null && situacao(128, agora, 0) != null && situacao(129, MapaMercado.Data(165, 2027), 2) != null && situacao(129, agora, 77) != null, "a data de venda acompanha a situacao");
            Func<string, int, string> um = delegate(string c, int x) { return Regras.Mercado(m, new Dictionary<string, int> { { c, x } }, nada, hoje, fim); };
            Ok(um("Preco", 90000000) == null && um("Preco", -1) == null && um("Preco", 0) != null && um("Preco", 500000001) != null && um("Premio0", 700000) == null && um("Premio0", 0) != null && um("Premio0", 50000001) != null, "preco e premio dentro do limite");
            Ok(um("DataInicio", MapaMercado.Data(200, 2026)) == null && um("DataInicio", MapaMercado.Data(200, 2027)) != null && um("DataInicio", MapaMercado.Data(200, 2010)) != null && um("DataInicio", MapaMercado.Data(366, 2026)) != null, "comeco do contrato");
            Ok(Regras.Mercado(m, new Dictionary<string, int> { { "Preco", 0 } }, new Dictionary<string, int> { { "Preco", 0 } }, hoje, fim) == null, "voltar ao preco de antes pode sempre");
            Ok(Regras.Grupo("jogador", "Premio3") == "premios" && Regras.Grupo("jogador", "Lista") == "situacao" && Regras.Grupo("jogador", "Valor") == null, "o valor de mercado nao se edita");
        }

        private static void Ocupado()
        {
            jogo = new Dictionary<string, string>();
            Ok(Conferencia.Ocupado(Jogo) != null, "sem resposta: nao grava");
            foreach (string s in Rotulos.Ocupado) jogo[s] = "False";
            Ok(Conferencia.Ocupado(Jogo) == null, "parado");
            jogo["IsDuringMatch"] = "True";
            Ok(Conferencia.Ocupado(Jogo).Contains("partida"), "em partida: nao grava");
            jogo["IsDuringMatch"] = "talvez";
            Ok(Conferencia.Ocupado(Jogo) != null, "resposta estranha: nao grava");
        }

        private static void Limites()
        {
            Montar();
            var hoje = new DateTime(2026, 6, 1);
            var nada = new Dictionary<string, int>();
            Func<string, int, string> um = delegate(string c, int x) { return Regras.Jogador(v, new Dictionary<string, int> { { c, x } }, nada, false, hoje); };
            Ok(um("Passing", 100) == null, "atributo comum passa");
            Ok(um("PeEsquerdo", 60) != null && um("PeDireito", 20) == null, "um pe tem de ficar em 20");
            Ok(um("NascAno", 2015) != null && um("NascAno", 1980) != null && um("NascAno", 2000) == null, "idade entre 15 e 42");
            v["NascAno"] = 1980;
            Ok(um("NascAno", 1982) == null && um("NascAno", 1979) != null, "quem esta fora da faixa so se aproxima");
            Ok(Regras.Jogador(v, new Dictionary<string, int> { { "NascAno", 1979 } }, new Dictionary<string, int> { { "NascAno", 1979 } }, false, null) == null, "voltar ao original pode sempre");
            Ok(Regras.Jogador(v, new Dictionary<string, int> { { "Condicao", 10000 } }, nada, true, hoje) != null, "lesionado: condicao bloqueada");

            var c1 = new Dictionary<string, int> { { "Salario", 1000 }, { "FimAno", 2030 }, { "FimDia", 181 } };
            Func<int, int, string> fim = delegate(int ano, int dia) { return Regras.Contrato(c1, new Dictionary<string, int> { { "FimAno", ano }, { "FimDia", dia } }, nada, hoje); };
            Ok(fim(2031, 181) == null && fim(2027, 181) == null && fim(2026, 160) != null && fim(2025, 181) != null && fim(2027, 400) != null, "fim do contrato");
            Ok(Regras.Contrato(c1, new Dictionary<string, int> { { "Salario", 5 } }, nada, null) == null, "so o salario");
            Ok(Regras.Contrato(c1, new Dictionary<string, int> { { "FimAno", 2029 } }, nada, null) != null, "encurtar sem saber a data");
            var cura = new Dictionary<string, int> { { "Lesao0", 3 } };
            Ok(Regras.Lesao(cura, cura, nada) == null && Regras.Lesao(new Dictionary<string, int> { { "Lesao0", 99 } }, cura, nada) != null, "lesao so vai para a cura");
            Ok(Regras.Grupo("jogador", "Passing") == "geral" && Regras.Grupo("jogador", "PosGK") == null && Regras.Grupo("jogador", "Saldo") == null && Regras.Grupo("clube", "Alvo") == null && Regras.Grupo("clube", "Saldo") == "dinheiro" &&
               Regras.Grupo("clube", "Capacidade") == "estadio" && Regras.Grupo("comissao", "CA") == "geral" && Regras.Grupo("jogador", "InicioAno") == null, "campos que cada ficha pode editar");
        }

        private static void Clube()
        {
            jogo = new Dictionary<string, string> { { "OverallBalance", "10" }, { "TransferBudget", "20" }, { "WageBudget", "30" } };
            var d = new Dictionary<string, int> { { "Saldo", 10 }, { "Verba", 20 }, { "Folha", 31 } };
            Ok(Conferencia.Dinheiro(d, Jogo, igual) != null, "dinheiro diferente");
            Ok(Conferencia.Dinheiro(d, Jogo, Ja("Folha", 30)) == null, "dinheiro de antes da edicao");
            jogo.Remove("OverallBalance");
            Ok(Conferencia.Dinheiro(d, Jogo, Ja("Folha", 30)) != null, "dinheiro sem resposta");

            var i1 = new Dictionary<string, int> { { "Reputacao", 5000 }, { "Alvo", 5100 }, { "Treino", 12 }, { "Base", 14 }, { "Jovens", 9 }, { "Recrutamento", 3 }, { "Comercial", 3 } };
            jogo["Reputation"] = "5000"; jogo["PotentialReputation"] = "5100"; jogo["TrainingFacilityRating/Rating"] = "16"; jogo["YouthFacilityRating/Rating"] = "17"; jogo["YouthCoachingLevel"] = "9";
            var nada = new Dictionary<string, int>();
            Ok(Conferencia.Instalacoes(i1, Jogo, igual) == null, "instalacoes iguais");
            i1["Treino"] = 20;
            Ok(Conferencia.Instalacoes(i1, Jogo, igual).Contains("treinamento") && Conferencia.Instalacoes(i1, Jogo, Ja("Treino", 12)) == null, "instalacoes diferentes e recem editadas");

            var e = new Dictionary<string, int> { { "Capacidade", 48000 }, { "Sentados", 48000 }, { "Limite", 48000 }, { "Expansao", 48000 }, { "Comprimento", 1055 }, { "Largura", 680 }, { "Gramado", 180 } };
            jogo["Name"] = "Arena"; jogo["TotalCapacity"] = "48.000"; jogo["PitchLength"] = "105"; jogo["PitchWidth"] = "68"; jogo["PitchCondition"] = "180";
            Ok(Conferencia.Estadio(e, "Arena ", Jogo, igual) == null, "estadio igual");
            Ok(Conferencia.Estadio(e, "Outro", Jogo, igual).Contains("nome"), "estadio com outro nome");
            e["Capacidade"] = e["Limite"] = 60000;
            Ok(Conferencia.Estadio(e, "Arena", Jogo, igual).Contains("capacidade") && Conferencia.Estadio(e, "Arena", Jogo, Ja("Limite", 48000)) == null, "capacidade diferente e recem editada");
            jogo.Remove("PitchWidth");
            Ok(Conferencia.Estadio(e, "Arena", Jogo, igual).Contains("não informou"), "estadio sem resposta");
        }

        private static void Guardados()
        {
            var g = new Dictionary<uint, Dictionary<string, Mudanca>>();
            Guardado.Registrar(g, 1, new List<Mudanca> { new Mudanca { Atributo = "A", Antes = 5, Depois = 8 } });
            Guardado.Registrar(g, 1, new List<Mudanca> { new Mudanca { Atributo = "A", Antes = 8, Depois = 10 } });
            var agora = new Dictionary<string, int> { { "A", 10 } };
            Ok(Guardado.Originais(g, 1, agora)["A"] == 5 && Guardado.Possiveis(g, 1, "A", 10).Contains(5), "duas edicoes seguidas: volta ao primeiro valor");
            Guardado.Registrar(g, 1, new List<Mudanca> { new Mudanca { Atributo = "A", Antes = 10, Depois = 5 } });
            agora["A"] = 5;
            Ok(Guardado.Originais(g, 1, agora).Count == 0 && Guardado.Possiveis(g, 1, "A", 5).Contains(10) && !Guardado.Possiveis(g, 1, "A", 5).Contains(9), "desfez depois de o dia passar: o jogo ainda mostra o editado");
            agora["A"] = 7;
            Ok(Guardado.Originais(g, 1, agora).Count == 0 && Guardado.Possiveis(g, 1, "A", 7).Count == 1, "o jogo mexeu depois: nao desfaz");
            Ok(Guardado.Originais(g, 2, agora).Count == 0 && Guardado.Originais(g, 1, null).Count == 0, "quem nunca foi editado");
        }

        private static int Main()
        {
            Jogador();
            Detalhes();
            Mercado();
            Ocupado();
            Limites();
            Clube();
            Guardados();
            Console.WriteLine(falhas == 0 ? "Travas certas" : falhas + " falhas nas travas");
            return falhas == 0 ? 0 : 1;
        }
    }
}
