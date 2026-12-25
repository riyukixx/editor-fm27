// A foto do jogador, dos pacotes de rostos que o usuario instalou no FM. So le.
// Os reais tem o arquivo com o proprio UID no nome. Os criados pelo jogo seguem a lista do NewGAN, a mesma que o FM usa.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace EditorInGame
{
    internal class Fotos
    {
        private const int Maximo = 1024 * 1024;

        private readonly string reais, criados;
        private readonly object trava = new object();
        private Dictionary<uint, string> lista;

        /// pasta: a "graphics" da pasta do FM em Documentos.
        public Fotos(string pasta)
        {
            reais = Path.Combine(pasta, "face", "faces");
            criados = Path.Combine(pasta, "face", "newgan", "NG_Regens");
        }

        public static string PastaDoFM()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Sports Interactive", "Football Manager 27", "graphics");
        }

        /// Adianta a leitura da lista, que leva uns segundos na primeira vez.
        public void Preparar() { System.Threading.ThreadPool.QueueUserWorkItem(delegate { Lista(); }); }

        /// O lado da foto pequena: nas listas ela aparece com 30 pontos, e a tela pode ter o dobro de pixels por ponto.
        private const int Lado = 64;

        /// A imagem pronta para a tela, ou null se ele nao tem foto. pequena: reduzida, para listas com muita gente.
        public string De(uint uid, bool pequena)
        {
            string arquivo;
            // Alguns UIDs estao nos dois pacotes. Quem esta na lista do NewGAN saiu do save do usuario: vale primeiro.
            if (!Lista().TryGetValue(uid, out arquivo)) arquivo = Path.Combine(reais, "face_" + uid.ToString(CultureInfo.InvariantCulture) + ".png");
            try
            {
                var a = new FileInfo(arquivo);
                return !a.Exists || a.Length > Maximo ? null : "data:image/png;base64," + Convert.ToBase64String(pequena ? Reduzir(arquivo) : File.ReadAllBytes(arquivo));
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; } // o arquivo nao e uma imagem
        }

        private static byte[] Reduzir(string arquivo)
        {
            using (var original = new Bitmap(new MemoryStream(File.ReadAllBytes(arquivo))))
            using (var nova = new Bitmap(Lado, Lado))
            using (var g = Graphics.FromImage(nova))
            using (var saida = new MemoryStream())
            {
                // Corta o que passar do quadrado, a partir do meio, como a tela faz com a foto grande.
                int menor = Math.Min(original.Width, original.Height);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(original, new Rectangle(0, 0, Lado, Lado), new Rectangle((original.Width - menor) / 2, (original.Height - menor) / 2, menor, menor), GraphicsUnit.Pixel);
                nova.Save(saida, ImageFormat.Png);
                return saida.ToArray();
            }
        }

        // Cada pasta do NewGAN tem um config.xml com linhas assim: <record from="PP13Italia1520" to="graphics/pictures/person/r-2002295364/portrait"/>
        private Dictionary<uint, string> Lista()
        {
            lock (trava)
            {
                if (lista != null) return lista;
                var nova = new Dictionary<uint, string>();
                try
                {
                    if (Directory.Exists(criados))
                        foreach (string pasta in Directory.GetDirectories(criados))
                        {
                            string config = Path.Combine(pasta, "config.xml");
                            if (!File.Exists(config)) continue;
                            foreach (string l in File.ReadLines(config))
                            {
                                uint uid;
                                string nome = Entre(l, "from=\"", "\"");
                                if (nome != null && nome.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && uint.TryParse(Entre(l, "/person/r-", "/portrait"), NumberStyles.None, CultureInfo.InvariantCulture, out uid))
                                    nova[uid] = Path.Combine(pasta, nome + ".png");
                            }
                        }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return lista = nova;
            }
        }

        private static string Entre(string l, string antes, string depois)
        {
            int a = l.IndexOf(antes, StringComparison.Ordinal);
            if (a < 0) return null;
            a += antes.Length;
            int b = l.IndexOf(depois, a, StringComparison.Ordinal);
            return b < 0 ? null : l.Substring(a, b - a);
        }
    }
}
