// Testa mod\ContaCA.cs fora do FM. Uso: TesteCA.exe mapa-ca.json [AMOSTRA.txt]
// A amostra, opcional, compara com a conta do medir_ca.py: a primeira linha tem os nomes; as outras, os valores e o resultado.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using EditorInGame;

internal static class TesteCA
{
    private static int falhas;
    private static readonly string[] Posicoes = "PosGK PosDR PosDL PosDC PosWBR PosWBL PosDM PosMR PosML PosMC PosAMR PosAML PosAMC PosST".Split(' ');

    private static void Ver(string o, bool certo)
    {
        Console.WriteLine((certo ? "ok " : "FALHOU ") + o);
        if (!certo) falhas++;
    }

    // Um mapa inventado: cada ponto de Finishing custa 1 no atacante; Reflexes, 1 no goleiro.
    private static ContaCA Inventado()
    {
        string t = "{\n \"build\": \"x\",\n \"erro\": 4.0,\n \"desconto\": {";
        for (int i = 0; i <= 20; i++) t += (i > 0 ? ", " : "") + "\"Nota" + i + "\": " + (20 - i) * 10 + ".0";
        t += "},\n \"outras\": {\"De8\": 0.0, \"De10\": 0.0, \"De12\": 0.5, \"De15\": 1.0, \"De18\": 2.0},\n \"pesos\": {";
        foreach (string p in Posicoes)
            t += (p == "PosGK" ? "" : ", ") + "\"" + p + "\": {" + (p == "PosST" ? "\"Finishing\": 1.0, " : p == "PosGK" ? "\"Reflexes\": 1.0, " : "") + "\"Base\": 10.0}";
        string arquivo = Path.GetTempFileName();
        File.WriteAllText(arquivo, t + "}\n}\n");
        try { return ContaCA.Carregar(arquivo); } finally { File.Delete(arquivo); }
    }

    private static Dictionary<string, int> Atacante(int ca)
    {
        var v = new Dictionary<string, int> { { "Finishing", 70 }, { "Reflexes", 10 }, { "CA", ca }, { "PA", 150 } };
        foreach (string p in Posicoes) v[p] = p == "PosST" ? 20 : 1;
        return v;
    }

    private static int Pede(ContaCA c, Dictionary<string, int> antes, string campo, int novo)
    {
        return c.Pedido(delegate(string s) { return s == campo ? novo : antes[s]; }, c.Desvio(antes));
    }

    private static int Main(string[] args)
    {
        ContaCA c = Inventado();
        Dictionary<string, int> a = Atacante(80);
        Ver("conta do atacante: base mais finalizacao", c.Calcular(delegate(string s) { return a[s]; }) == 80);
        Ver("sem mudanca, pede o CA que tem", Pede(c, a, "", 0) == 80);
        Ver("finalizacao mais 10 pede 10 de CA", Pede(c, a, "Finishing", 80) == 90);
        Ver("baixar finalizacao pede menos", Pede(c, a, "Finishing", 60) == 70);
        Ver("reflexos de atacante nao custam", Pede(c, a, "Reflexes", 60) == 80);
        Ver("outra posicao natural custa 2", Pede(c, a, "PosAMC", 20) == 82);
        Ver("erro da conta nao vira aviso", Pede(c, Atacante(77), "", 0) == 77);
        Ver("folga antiga alem do erro entra", Pede(c, Atacante(60), "", 0) == 76);
        Ver("CA acima do pedido nao desce", Pede(c, Atacante(95), "Finishing", 72) == 97);
        Dictionary<string, int> semCA = Atacante(77);
        double desvio = c.Desvio(semCA);
        semCA["Finishing"] = 80;
        Ver("gravar so o atributo mantem o aviso", c.Pedido(delegate(string s) { return semCA[s]; }, desvio) == 87);
        semCA["Finishing"] = 70;
        Ver("quando o jogo tira os pontos, o aviso some", c.Pedido(delegate(string s) { return semCA[s]; }, desvio) == 77);
        Ver("so serve com todos os valores", c.Serve(a) && !c.Serve(new Dictionary<string, int> { { "CA", 1 }, { "PA", 1 } }));

        // Encaixar: um segundo atributo que pesa no atacante, para ter o que baixar.
        string mapa = File.ReadAllText(args[0]);
        ContaCA real = ContaCA.Carregar(args[0]);
        var j9 = new Dictionary<string, int> { { "CA", 0 }, { "PA", 200 } };
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(mapa.Substring(mapa.IndexOf("\"pesos\"")), "\"(\\w+)\": -?[\\d.]+")) if (m.Groups[1].Value != "Base") j9[m.Groups[1].Value] = 55;
        foreach (string p in Posicoes) j9[p] = p == "PosST" ? 20 : 1;
        j9["CA"] = (int)Math.Round(real.Calcular(delegate(string s) { return j9[s]; }));
        double d9 = real.Desvio(j9);
        var alvos = new Dictionary<string, int> { { "Pace", 85 }, { "Acceleration", 85 }, { "Finishing", 85 } };
        var podem = new List<string>(j9.Keys);
        podem.RemoveAll(delegate(string s) { return s == "CA" || s == "PA" || s.StartsWith("Pos"); });
        foreach (int limite in new[] { j9["CA"], j9["CA"] + 15, 200 })
        {
            Dictionary<string, int> r = real.Encaixar(j9, alvos, d9, limite, podem);
            Func<string, int> agora = delegate(string s) { int x; return r.TryGetValue(s, out x) ? x : j9[s]; };
            bool perda = true, sobe = true;
            int descem = 0;
            foreach (KeyValuePair<string, int> x in r) if (!alvos.ContainsKey(x.Key)) { descem++; perda &= x.Value >= j9[x.Key] - ContaCA.MaiorPerda && x.Value < j9[x.Key]; }
            foreach (string s in alvos.Keys) sobe &= agora(s) > j9[s] && agora(s) <= alvos[s];
            Ver("encaixar em " + limite + ": cabe, sobe o pedido e ninguem perde demais (" + agora("Pace") + ", descem " + descem + ")", real.Pedido(agora, d9) <= limite && perda && sobe && !r.ContainsKey("PosST") && (limite < 200 || (descem == 0 && agora("Pace") == 85)));
        }
        Ver("encaixar nao baixa o que nao pesa", !real.Encaixar(j9, alvos, d9, j9["CA"], podem).ContainsKey("Reflexes"));

        Ver("mapa-ca.json carrega", real.Build.Length > 0 && real.Erro > 0 && real.Erro < 5);
        if (args.Length > 1)
        {
            string[] linhas = File.ReadAllLines(args[1]), nomes = linhas[0].Split(' ');
            double pior = 0;
            for (int i = 1; i < linhas.Length; i++)
            {
                string[] v = linhas[i].Split(' ');
                var j = new Dictionary<string, int>();
                for (int k = 0; k < nomes.Length; k++) j[nomes[k]] = int.Parse(v[k], CultureInfo.InvariantCulture);
                pior = Math.Max(pior, Math.Abs(real.Calcular(delegate(string s) { return j[s]; }) - double.Parse(v[nomes.Length], CultureInfo.InvariantCulture)));
            }
            Ver("igual ao medir_ca.py em " + (linhas.Length - 1) + " jogadores, diferenca " + pior.ToString("0.000", CultureInfo.InvariantCulture), pior < 0.01);
        }
        Console.WriteLine(falhas == 0 ? "tudo certo" : falhas + " falhas");
        return falhas == 0 ? 0 : 1;
    }
}