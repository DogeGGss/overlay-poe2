using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using P = System.IO.Path;

namespace OverlayPoE2
{
    /// <summary>Fotos de ítems y gemas: todas en un archivo, con un índice. Cada una se abre recién cuando se muestra.</summary>
    public static class Fotos
    {
        static Dictionary<string, long[]> indice; static readonly Dictionary<string, ImageSource> listas = new Dictionary<string, ImageSource>(); static string archivo;
        static void Abrir()
        {
            var r = new Dictionary<string, long[]>(); archivo = P.Combine(Estado.Base, "arte", "fotos", "fotos.bin");
            try { foreach (string l in File.ReadAllLines(P.Combine(Estado.Base, "arte", "fotos", "indice.txt"))) { var c = l.Split('\t'); if (c.Length == 3) r[c[0]] = new[] { long.Parse(c[1]), long.Parse(c[2]) }; } } catch (Exception e) { Registro.Error(e); }
            indice = r;
        }
        public static void Soltar() { listas.Clear(); indice = null; }
        public static ImageSource Dar(string clave)
        {
            if (string.IsNullOrEmpty(clave)) return null; if (indice == null) Abrir(); ImageSource i; if (listas.TryGetValue(clave, out i)) return i; long[] p; if (!indice.TryGetValue(clave, out p)) return listas[clave] = null;
            try
            {
                var b = new byte[p[1]]; using (var f = File.OpenRead(archivo)) { f.Position = p[0]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; }
                var m = new BitmapImage(); m.BeginInit(); m.CacheOption = BitmapCacheOption.OnLoad; m.StreamSource = new MemoryStream(b); m.EndInit(); m.Freeze(); i = m;
            }
            catch (Exception e) { Registro.Error(e); return null; } // puede ser pasajero: se vuelve a intentar
            return listas[clave] = i;
        }
        public static ImageSource DeItem(J i) { return (i["u"].Nulo ? null : Dar("u:" + i["u"].S)) ?? Dar("b:" + i["b"].S); }

        /// <summary>El ícono de la habilidad, o la foto de la gema en los soportes.</summary>
        public static ImageSource DeGema(J g) { return (g["icon"].Nulo ? null : Dar("g:" + g["icon"].S)) ?? Dar("n:" + g["name"].S); }

        static readonly Brush fondo = Ui.C("#170E11"); static readonly Brush[] gema = { Ui.C("#B9A89B"), Ui.C("#D9705A"), Ui.C("#7FBF6A"), Ui.C("#6C9FE0") };
        /// <summary>Casilla cuadrada con la foto y el borde de su rareza.</summary>
        public static Border Casilla(ImageSource i, double lado, Brush borde, UIElement siFalta = null)
        {
            UIElement x = siFalta; if (i != null) { var im = new Image { Source = i, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); x = im; }
            return new Border { Width = lado, Height = lado, Background = fondo, BorderBrush = borde, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(4), Padding = new Thickness(1), Child = x, VerticalAlignment = VerticalAlignment.Top };
        }
        /// <summary>Si no hay foto, se dibuja una gema con el color de su atributo.</summary>
        public static Border Gema(J g, double lado)
        {
            int c = g["color"].I; var b = gema[c >= 1 && c <= 3 ? c : 0]; var i = DeGema(g);
            var dibujo = i != null ? null : new Viewbox { Margin = new Thickness(lado * .14), Child = new Grid { Width = 24, Height = 24 }.Mas(new System.Windows.Shapes.Path { Data = Geometry.Parse("M7,2 L17,2 22,9 12,22 2,9Z"), Fill = b, Opacity = .55 }, new System.Windows.Shapes.Path { Data = Geometry.Parse("M7,2 L17,2 22,9 12,22 2,9Z M2,9 L22,9 M7,2 L9,9 12,22 15,9 17,2"), Stroke = b, StrokeThickness = 1.3, StrokeLineJoin = PenLineJoin.Round }) };
            return Casilla(i, lado, i == null ? Ui.Pista : b, dibujo);
        }
    }

    /// <summary>La ficha que sale al pasar el mouse: las líneas de PoB, con los colores y el orden del juego.</summary>
    public class Fichas
    {
        readonly Estado e; readonly Dictionary<string, J> listas = new Dictionary<string, J>(); int version = -1;
        public Fichas(Estado estado) { e = estado; }

        public static string DeItem(string lado, J item, string ranura) { return "{\"side\":\"" + lado + "\",\"item\":" + (item["iid"].Nulo ? "0" : item["iid"].S) + (string.IsNullOrEmpty(ranura) ? "" : ",\"slot\":\"" + ranura.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"") + "}"; }
        public static string DeGema(string lado, J donde) { return "{\"side\":\"" + lado + "\",\"g\":" + donde["g"].S + ",\"i\":" + donde["i"].S + "}"; }

        public async System.Threading.Tasks.Task<J> Traer(string pedido)
        {
            if (version != e.Version) { listas.Clear(); version = e.Version; } J r; if (listas.TryGetValue(pedido, out r)) return r; int v = version;
            r = await e.Motor.Pedir("tip", pedido); if (v == version && v == e.Version) listas[pedido] = r; return r;
        }
        /// <summary>Le agrega la ficha a un elemento. Con dos pedidos, muestra las dos una al lado de la otra.</summary>
        public T Poner<T>(T x, params Pedido[] pedidos) where T : FrameworkElement
        {
            var p = pedidos.Where(y => y != null).ToArray(); if (p.Length == 0) return x;
            var t = new ToolTip { Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0) }; int turno = 0;
            t.Opened += async (o, a) => { int k = ++turno; t.Content = Ui.Caja(Ui.T(e.Motor.Dormido ? "Abriendo el motor de cálculo, tarda unos segundos…" : "Buscando…", 14, Ui.Suave), Fondo, 12); try { var c = Ui.Pila(true); foreach (var y in p) { var d = await Traer(y.Dato); if (k != turno) return; c.Children.Add(Tarjeta(d["lines"].L, y).M(c.Children.Count == 0 ? 0 : 8)); } c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double tope = SystemParameters.WorkArea.Height - 16; if (c.DesiredSize.Height > tope) c.LayoutTransform = new ScaleTransform(tope / c.DesiredSize.Height, tope / c.DesiredSize.Height); t.Content = c; } catch (Exception m) { Registro.Error(m); if (k == turno) t.Content = Ui.Caja(Ui.T("PoB no tiene la ficha de esto", 14, Ui.Suave), Fondo, 12); } };
            t.Closed += (o, a) => turno++; x.ToolTip = t; ToolTipService.SetInitialShowDelay(x, 180); ToolTipService.SetShowDuration(x, 120000); ToolTipService.SetBetweenShowDelay(x, 60); ToolTipService.SetPlacement(x, System.Windows.Controls.Primitives.PlacementMode.Right); return x;
        }
        static readonly Brush Fondo = Ui.C("#170E11");
        public static FrameworkElement Tarjeta(List<J> lineas, Pedido p)
        {
            var s = new StackPanel(); if (p.Rotulo != null) s.Children.Add(Centro(Ui.T(p.Rotulo, 12.5, p.Meta ? Ui.Meta : Ui.Suave)).M(0, 0, 0, 3));
            if (p.Foto != null) s.Children.Add(new Image { Source = p.Foto, MaxWidth = 78, MaxHeight = 116, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center }.M(0, 2, 0, 6)); int titulos = 0;
            foreach (var l in lineas)
            {
                if (l["sep"].B) { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = Ui.Pista }.M(24, 6, 24, 6)); continue; } bool titulo = l["z"].D >= 20; if (titulo) titulos++;
                foreach (string t in l["t"].S.Split('\n')) { var x = Linea(sangria.Replace(t.Trim(), "$1"), titulo ? titulos == 1 ? 18 : 16 : l["z"].D < 16 ? 13 : 14); if (titulo) { x.FontFamily = Ui.Titulo; x.FontWeight = FontWeights.SemiBold; } s.Children.Add(Centro(x).M(0, 1)); }
            }
            return new Border { Background = Fondo, BorderBrush = p.Borde ?? Ui.Pista, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(5), Padding = new Thickness(16, 11, 16, 13), MinWidth = 250, MaxWidth = 440, VerticalAlignment = VerticalAlignment.Top, Child = s };
        }
        static readonly System.Text.RegularExpressions.Regex sangria = new System.Text.RegularExpressions.Regex(@"^((?:\^x[0-9A-Fa-f]{6}|\^\d)+)\s+"); // PoB corre los títulos para dejarle lugar al ícono
        static TextBlock Centro(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t; }
        static readonly string[] fijos = { "#000000", "#FF7A5C", "#7FD36B", "#7C9CFF", "#F2E08A", "#D08BE0", "#6FD0D0", "#EFE6D8", "#C5B5A8", "#A8998E" }; static readonly Dictionary<string, Brush> pinceles = new Dictionary<string, Brush>();
        /// <summary>Texto de PoB: ^7 o ^xRRGGBB cambian el color de lo que sigue.</summary>
        public static TextBlock Linea(string s, double tam)
        {
            var t = Ui.T("", tam); t.Inlines.Clear(); Brush b = Ui.Texto; int i = 0, desde = 0; Action<int> cortar = h => { if (h > desde) t.Inlines.Add(new Run(s.Substring(desde, h - desde)) { Foreground = b }); };
            while (i < s.Length)
            {
                if (s[i] != '^') { i++; continue; } string c = null; int largo = 0;
                if (i + 1 < s.Length && char.IsDigit(s[i + 1])) { c = fijos[s[i + 1] - '0']; largo = 2; }
                else if (i + 7 < s.Length && s[i + 1] == 'x' && s.Substring(i + 2, 6).All(Uri.IsHexDigit)) { c = "#" + s.Substring(i + 2, 6).ToUpperInvariant(); largo = 8; }
                if (c == null) { i++; continue; } cortar(i); if (c == "#7F7F7F") c = "#A8998E"; if (c == "#DD0022") c = "#FF7A5C"; // los grises y rojos de PoB no se leen sobre este fondo
                if (!pinceles.TryGetValue(c, out b)) pinceles[c] = b = Ui.C(c); i += largo; desde = i;
            }
            cortar(s.Length); return t;
        }
    }
    public class Pedido { public string Dato, Rotulo; public ImageSource Foto; public Brush Borde; public bool Meta; }
}
