using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using P = System.IO.Path;

namespace OverlayPoE2
{
    /// <summary>Colores, letras y piezas que comparten la ventana y el mini overlay.</summary>
    public static class Ui
    {
        public static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");
        public static Brush C(string h) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(h); b.Freeze(); return b; }
        public static readonly Brush Fondo = C("#1B1114"), Panel = C("#241619"), Sub = C("#302025"), Boton = C("#3A262A"), Pista = C("#4A363B"), Texto = C("#EFE6D8"), Suave = C("#C5B5A8"), Meta = C("#6FD0BA"), Malo = C("#FF8F70"), Bien = C("#A9D27C"), Oscuro = C("#10211D"),
            Fuego = C("#F0804F"), Hielo = C("#7CC4EE"), Rayos = C("#F2D45C"), Caos = C("#C98BDB");
        public static readonly FontFamily Num = new FontFamily("Bahnschrift, Segoe UI"), Titulo = new FontFamily("Palatino Linotype, Georgia"), Cuerpo = new FontFamily("Segoe UI");
        public static Brush Elemento(string id) { return id == "Fire" ? Fuego : id == "Cold" ? Hielo : id == "Lightning" ? Rayos : Caos; }
        public static Brush Rareza(string r) { return r == "UNIQUE" || r == "RELIC" ? C("#E59A5A") : r == "RARE" ? C("#F2E08A") : r == "MAGIC" ? C("#A9A9FF") : Texto; }

        public static TextBlock T(string s, double t = 14, Brush c = null, FontFamily f = null, bool fuerte = false)
        { return new TextBlock { Text = s, FontSize = t, Foreground = c ?? Texto, FontFamily = f ?? Cuerpo, FontWeight = fuerte ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; }
        public static TextBlock Parrafo(string s, double t = 14, Brush c = null) { var x = T(s, t, c ?? Suave); x.TextWrapping = TextWrapping.Wrap; x.TextTrimming = TextTrimming.None; x.HorizontalAlignment = HorizontalAlignment.Left; x.MaxWidth = 640; return x; }
        public static T M<T>(this T e, double i, double a = 0, double d = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(i, a, d, b); return e; }
        public static T En<T>(this T e, int col, int fila = 0) where T : UIElement { Grid.SetColumn(e, col); Grid.SetRow(e, fila); return e; }
        public static T Derecha<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
        public static Grid Cols(params double[] w) { var g = new Grid(); foreach (double x in w) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x < 0 ? new GridLength(-x, GridUnitType.Star) : x == 0 ? GridLength.Auto : new GridLength(x) }); return g; }
        public static StackPanel Pila(bool h, params UIElement[] e) { var s = new StackPanel { Orientation = h ? Orientation.Horizontal : Orientation.Vertical }; foreach (var x in e) if (x != null) s.Children.Add(x); return s; }
        public static T Mas<T>(this T p, params UIElement[] e) where T : Panel { foreach (var x in e) if (x != null) p.Children.Add(x); return p; }
        public static Border Caja(UIElement e, Brush f = null, double pad = 14) { return new Border { Background = f ?? Panel, CornerRadius = new CornerRadius(4), Padding = new Thickness(pad), Child = e }; }
        public static Button B(string s, Action a, bool principal = false) { var b = new Button { Content = s, FontSize = 14 }; if (principal) { b.Background = Meta; b.Foreground = Oscuro; } b.Click += (o, e) => a(); return b; }
        public static ScrollViewer Rodar(UIElement e) { return new ScrollViewer { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; }

        public static string F(double? v, int dec = 0, string suf = "", bool signo = false)
        {
            if (v == null) return "–";
            if (Math.Abs(v.Value) >= 1e14) return "∞";
            double x = Math.Abs(v.Value); if (x >= 1e8) return (signo && v > 0 ? "+" : "") + (v.Value / 1e6).ToString("N1", Es) + " M" + (suf ?? ""); if (x >= 1000) dec = 0; // en números grandes los decimales solo estorban
            return (signo && v > 0 ? "+" : "") + v.Value.ToString("N" + dec, Es) + (suf ?? "");
        }
        static readonly Regex numero = new Regex(@"(?<![\w.])\d+(\.\d+)?(?![\w]*[\w.]\d)"); static readonly string[] frases = { "average damage", "daño promedio", "number of hits", "cantidad de golpes", "total burst damage", "daño total de la ráfaga", "chance to hit", "prob. de acertar", "attack rate", "ataques por segundo", "cast rate", "lanzamientos por segundo", "hit rate", "golpes por segundo", "attacks per second", "ataques por segundo", "casts per second", "lanzamientos por segundo", "average hit", "golpe promedio", "average non-crit hit", "golpe promedio sin crítico", "average crit hit", "golpe crítico promedio", "crit chance", "prob. de crítico", "crit multi", "multiplicador de crítico", "more/less", "más/menos", "increased/reduced", "aumentado/reducido", "base from weapon", "base del arma", "enemy resistance", "resistencia del enemigo", "damage taken", "daño recibido", "total damage", "daño total", "duration", "duración", "ignite", "ignición" };
        /// <summary>Pasa las cuentas de PoB a números con puntos de miles y coma decimal.</summary>
        public static string Cuenta(string s)
        {
            for (int i = 0; i < frases.Length; i += 2) s = Regex.Replace(s, @"\b" + Regex.Escape(frases[i]) + @"\b", frases[i + 1], RegexOptions.IgnoreCase);
            return Numeros(s);
        }
        public static string Numeros(string s) { return numero.Replace(s, m => { double v; if (!double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return m.Value; return v.ToString(v >= 1000 ? "#,0" : "#,0.###", Es); }); }

        /// <summary>Marco con título que se abre y se cierra. Recuerda cómo lo dejaste.</summary>
        public static Border Seccion(Config c, string clave, Func<bool, UIElement> titulo, UIElement cuerpo, Action alCambiar = null)
        {
            var flecha = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L5,5 L10,0"), Stroke = Suave, StrokeThickness = 2, Width = 10, Height = 6, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, RenderTransformOrigin = new Point(.5, .5) };
            var cab = new Button { HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 5, 7, 5), Background = Boton, FontWeight = FontWeights.Normal }; var pie = new Border { Child = cuerpo, Padding = new Thickness(0, 4, 0, 5) };
            Action pintar = () => { bool abierta = !c.Cerradas.Contains(clave); flecha.RenderTransform = new RotateTransform(abierta ? 0 : -90); var g = Cols(19, -1); var viejo = flecha.Parent as Panel; if (viejo != null) viejo.Children.Remove(flecha); cab.Content = g.Mas(flecha, titulo(abierta).En(1)); pie.Visibility = abierta ? Visibility.Visible : Visibility.Collapsed; System.Windows.Automation.AutomationProperties.SetHelpText(cab, abierta ? "Abierta" : "Cerrada"); };
            cab.Click += (o, a) => { if (!c.Cerradas.Remove(clave)) c.Cerradas.Add(clave); c.Guardar(); pintar(); if (alCambiar != null) alCambiar(); }; System.Windows.Automation.AutomationProperties.SetName(cab, clave); pintar();
            return new Border { BorderBrush = Pista, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Background = Panel, Child = Pila(false, cab, pie) };
        }
        /// <summary>El signo dice si tu personaje está por encima o por debajo de la meta.</summary>
        public static Brush ColorDif(double d, bool menosEsMejor) { return Math.Abs(d) < 1e-9 ? Suave : (d > 0) != menosEsMejor ? Bien : Malo; }

        // ---- arte reemplazable: carpeta "arte" junto a la app, un PNG por nombre
        static readonly Dictionary<string, ImageSource> arte = new Dictionary<string, ImageSource>();
        public static ImageSource Arte(string nombre)
        {
            ImageSource r; if (arte.TryGetValue(nombre, out r)) return r;
            try { string f = P.Combine(Estado.Base, "arte", nombre + ".png"); if (File.Exists(f)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); r = b; } } catch (Exception e) { Registro.Error(e); }
            return arte[nombre] = r;
        }
        static readonly Dictionary<string, string> trazos = new Dictionary<string, string> {
            { "res_fuego", "M12,1 C13,6 19,9 19,15 A7,7 0 0 1 5,15 C5,11 8,10 8,6 C10,7 11,9 11,11 C13,8 13,5 12,1Z" }, { "res_hielo", "M12,1 L14,9 22,7 16,12 22,17 14,15 12,23 10,15 2,17 8,12 2,7 10,9Z" },
            { "res_rayos", "M14,1 L4,13 11,13 9,23 20,10 13,10Z" }, { "res_caos", "M12,2 A10,10 0 1 0 22,12 C20,16 15,17 13,14 C11,11 14,8 17,9 C16,5 14,2 12,2Z" },
            { "stat_dano", "M20,2 L22,4 10,17 12,19 10,21 7,18 4,22 2,20 6,17 3,14 5,12 7,14Z" }, { "stat_aguante", "M12,2 L21,5 C21,13 18,19 12,22 C6,19 3,13 3,5Z" }, { "stat_vida", "M12,21 C4,15 2,11 2,8 A5,5 0 0 1 12,6 A5,5 0 0 1 22,8 C22,11 20,15 12,21Z" },
            { "stat_escudo", "M12,2 A10,10 0 1 1 11.9,2Z M12,6 A6,6 0 1 0 12.1,6Z" }, { "stat_mana", "M12,2 C16,8 19,11 19,15 A7,7 0 0 1 5,15 C5,11 8,8 12,2Z" }, { "stat_espiritu", "M12,2 L15,9 22,12 15,15 12,22 9,15 2,12 9,9Z" }, { "stat_golpe", "M2,12 L12,2 22,12 12,22Z M7,12 L12,17 17,12 12,7Z" } };
        public static UIElement Icono(string nombre, double lado, Brush c)
        {
            var i = Arte(nombre); if (i != null) { var im = new Image { Source = i, Width = lado, Height = lado }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); return im; }
            string t; if (!trazos.TryGetValue(nombre, out t)) return null;
            return new Viewbox { Width = lado, Height = lado, Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("F0 " + t), Fill = c, Width = 24, Height = 24 } };
        }
        /// <summary>Pone una imagen de fondo sin deformar sus bordes: las esquinas conservan su tamaño.</summary>
        public static UIElement Marco(Border b, string nombre, double corte, double lado)
        {
            var i = Arte(nombre) as BitmapSource; if (i == null) return b; b.Background = null; b.Padding = new Thickness(20, 18, 20, 18);
            double x = corte / i.PixelWidth, y = corte / i.PixelHeight; double[] cx = { 0, x, 1 - x, 1 }, cy = { 0, y, 1 - y, 1 };
            var g = Cols(lado, -1, lado); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(lado) }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(lado) });
            for (int f = 0; f < 3; f++) for (int c = 0; c < 3; c++) g.Children.Add(new Border { Background = new ImageBrush(i) { Stretch = Stretch.Fill, Viewbox = new Rect(cx[c], cy[f], cx[c + 1] - cx[c], cy[f + 1] - cy[f]) } }.En(c, f));
            return new Grid { Background = Fondo, UseLayoutRounding = true }.Mas(g, b);
        }
        public static void Fondear(Border b, string nombre, Stretch s = Stretch.UniformToFill) { var i = Arte(nombre); if (i != null) b.Background = new ImageBrush(i) { Stretch = s, AlignmentX = AlignmentX.Right }; }

        /// <summary>Barra de 0 al tope, con la marca de la meta.</summary>
        public static UIElement Barra(double v, double max, double? meta, Brush c)
        {
            double p = max <= 0 ? 0 : Math.Max(0, Math.Min(1, v / max)), m = meta == null || max <= 0 ? -1 : Math.Max(0, Math.Min(1, meta.Value / max));
            var g = new Grid { Height = 8 };
            var a = Cols(-Math.Max(p, 1e-4), -Math.Max(1 - p, 1e-4)); a.Children.Add(new Border { Background = c, CornerRadius = new CornerRadius(2) });
            g.Mas(new Border { Background = Pista, CornerRadius = new CornerRadius(2) }, a);
            if (m >= 0) { var k = Cols(-Math.Max(m, 1e-4), -Math.Max(1 - m, 1e-4)); k.Children.Add(new Border { Width = 3, Height = 14, Background = Meta, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, -3, 0, -3) }); g.Children.Add(k); }
            return g;
        }
        public static J Stat(J foto, string stat) { return foto["stats"].L.FirstOrDefault(x => x["stat"].S == stat) ?? new J(null); }
        /// <summary>El daño que PoB muestra para la habilidad: el más completo que exista en los dos lados.</summary>
        public static J Dano(J foto)
        {
            J primero = null;
            foreach (string s in new[] { "FullDPS", "CombinedDPS", "TotalDPS", "TotalDot", "Minion:CombinedDPS", "Minion:TotalDPS", "AverageDamage" })
            {
                var x = Stat(foto, s); if (x.Nulo) continue; if (primero == null) primero = x;
                if ((!foto["hasCur"].B || x["cur"].D > 0) && (!foto["hasGoal"].B || x["goal"].D > 0)) return x;
            }
            return primero ?? new J(null);
        }
        public static string TextoRes(J lado) { return lado.Nulo ? "–" : lado["immune"].B ? "Inmune" : F(lado["val"].N, 0, "%"); }

        /// <summary>Filas de cambios de un ítem: antes, después y diferencia.</summary>
        public static StackPanel Cambios(J ranura, int max, double t)
        {
            var s = new StackPanel();
            var filas = ranura["rows"].L; string[] orden = { "Resistencias", "Daño", "Aguante", "Vida y recursos" };
            foreach (var r in filas.OrderBy(x => { int i = Array.IndexOf(orden, x["cat"].S); return i < 0 ? 9 : i; }).Take(max))
            {
                double d = r["goal"].D - r["cur"].D; int dec = r["dec"].I;
                s.Children.Add(Cols(-1, t * 5.4, t * 5.4, t * 5.4).Mas(T(r["label"].S, t, Suave), T(F(r["cur"].N, dec, r["suffix"].S), t, Suave, Num).Derecha().En(1), T(F(r["goal"].N, dec, r["suffix"].S), t, Texto, Num).Derecha().En(2), T(F(d, dec, r["suffix"].S, true), t, ColorDif(d, r["lower"].B), Num, true).Derecha().En(3)).M(0, 3));
            }
            if (filas.Count == 0) s.Children.Add(T("Este cambio no mueve ningún número", t, Suave));
            else if (filas.Count > max) s.Children.Add(T("y " + (filas.Count - max) + " números más en la ventana", t - 1, Suave).M(0, 5));
            return s;
        }
    }
}
