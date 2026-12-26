// O dinheiro na moeda escolhida no FM. O jogo guarda tudo em libras.
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using FM.UI;

namespace EditorInGame
{
    internal static class NaMoeda
    {
        // O mesmo texto que o jogo mostra, na moeda escolhida no FM.
        internal static string EmDinheiro(double libras)
        {
            try { return ChartCurrencyVisualFunctionLibrary.TranslateCurrencyValue(libras); }
            catch (Exception) { return "£ " + libras.ToString("N0", CultureInfo.InvariantCulture); }
        }

        // Quantas unidades da moeda da tela valem uma libra. 1 se nao der para saber: os botoes andam em libras.
        internal static double Cambio()
        {
            string pouco = EmDinheiro(50), muito = EmDinheiro(100000000);
            double a, b, c = 1;
            // "58 €" sem abreviacao da a ordem de grandeza; "116M €" da tres algarismos.
            if (!Regex.IsMatch(pouco, "\\d\\s*[A-Za-z]") && Quantia(pouco, out a) && a > 0 && Quantia(muito, out b) && b > 0)
            {
                c = b / 100000000;
                while (c < a / 50 / 30) c *= 1000;
                if (Math.Abs(c / (a / 50) - 1) > 0.05) c = 1;
                else c = Refinar(c, b);
            }
            Plugin.Registro.LogInfo("Moeda: 50 = " + pouco + ", 100000000 = " + muito + ", cambio " + c.ToString("0.####", CultureInfo.InvariantCulture));
            return c;
        }

        // O jogo corta os algarismos que sobram: o ponto em que "116M" vira "117M" da o cambio com precisao.
        private static double Refinar(double c, double mostrado)
        {
            double baixo = 100000000, alto = 102000000, n = mostrado;
            for (int i = 0; i < 24; i++)
            {
                double meio = (baixo + alto) / 2, m;
                if (!Quantia(EmDinheiro(meio), out m)) return c;
                if (m > mostrado) { alto = meio; n = m; } else baixo = meio;
            }
            double fino = c * n / mostrado * 100000000 / alto;
            return n > mostrado && Math.Abs(fino / c - 1) < 0.02 ? fino : c;
        }

        private static bool Quantia(string texto, out double n)
        {
            Match m = Regex.Match(texto, "\\d+(?:[.,]\\d{1,2}(?!\\d))?");
            return double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out n);
        }
    }
}
