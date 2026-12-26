using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using P = System.IO.Path;

namespace OverlayPoE2
{
    /// <summary>Íconos y marcos del árbol: dos hojas y un índice en arte/arbol. Cada pieza se achica una sola vez por tamaño.</summary>
    public static class Hojas
    {
        class Pieza { public bool Icono; public Int32Rect R; }
        public static bool Listas { get { return indice != null; } }
        static Dictionary<string, Pieza> indice; static BitmapSource iconos, marcos;
        static readonly Dictionary<string, ImageSource> listas = new Dictionary<string, ImageSource>();
        static BitmapSource Abrir(string f)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.UriSource = new Uri(f); b.EndInit(); b.Freeze();
            var c = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0); c.Freeze(); var d = new CachedBitmap(c, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); d.Freeze(); return d;
        }
        public static void Soltar() { listas.Clear(); indice = null; iconos = marcos = null; }
        /// <summary>Se puede llamar desde otro hilo. Si faltan las imágenes, el árbol se dibuja con círculos.</summary>
        public static void Cargar()
        {
            if (indice != null) return; var r = new Dictionary<string, Pieza>(); string d = P.Combine(Estado.Base, "arte", "arbol");
            try
            {
                iconos = Abrir(P.Combine(d, "iconos.jpg")); marcos = Abrir(P.Combine(d, "marcos.png"));
                foreach (string l in File.ReadAllLines(P.Combine(d, "indice.txt"))) { var c = l.Split('\t'); if (c.Length == 6) r[c[0]] = new Pieza { Icono = c[1] == "i", R = new Int32Rect(int.Parse(c[2]), int.Parse(c[3]), int.Parse(c[4]), int.Parse(c[5])) }; }
            }
            catch (Exception e) { Registro.Error(e); r.Clear(); }
            indice = r;
        }
        public static ImageSource Dar(string nombre, int nivel, bool apagado)
        {
            if (string.IsNullOrEmpty(nombre) || indice == null) return null; string k = nombre + "|" + nivel + (apagado ? "a" : ""); ImageSource i; if (listas.TryGetValue(k, out i)) return i;
            Pieza p; if (!indice.TryGetValue(nombre, out p)) return listas[k] = null;
            int w = p.R.Width, h = p.R.Height; var b = new byte[w * h * 4]; (p.Icono ? iconos : marcos).CopyPixels(p.R, b, w * 4, 0);
            int quitar = nivel - (p.Icono && w <= 64 ? 1 : 0);
            for (int n = 0; n < quitar && w > 4 && h > 4; n++)
            {
                int w2 = w / 2, h2 = h / 2; var c = new byte[w2 * h2 * 4];
                for (int y = 0; y < h2; y++) for (int x = 0; x < w2; x++) for (int q = 0; q < 4; q++) { int o = (y * 2 * w + x * 2) * 4 + q; c[(y * w2 + x) * 4 + q] = (byte)((b[o] + b[o + 4] + b[o + w * 4] + b[o + w * 4 + 4] + 2) / 4); }
                b = c; w = w2; h = h2;
            }
            if (apagado) for (int n = 0; n < b.Length; n++) if (n % 4 != 3) b[n] = (byte)(b[n] * 45 / 100);
            var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, b, w * 4); s.Freeze(); return listas[k] = s;
        }
    }

    public class Nodo
    {
        public int Id, Celda; public double X, Y, X0, Y0, Icono, Marco; public string Tipo, Img, On, Off, Nombre, Asc; public string[] Textos; public bool Mision, SoloSet; public List<J> Opciones;
        public Point P { get { return new Point(X, Y); } }
        public string TipoEs { get { return Mision ? "Recompensa de campaña" : Asc != null ? "Ascendencia " + Asc : Tipo == "Keystone" ? "Piedra angular" : Tipo == "Notable" ? "Notable" : Tipo == "Socket" ? "Engaste de joya" : Opciones != null ? "Atributo a elección" : "Menor"; } }
    }
    class Camino { public Nodo A, B; public Point C, C0; public double R; }
    /// <summary>Lo asignado en un lado: tu personaje o la meta.</summary>
    class Lado
    {
        public readonly Dictionary<int, int> Puntos = new Dictionary<int, int>(); public readonly Dictionary<int, J> Cambios = new Dictionary<int, J>(), Joyas = new Dictionary<int, J>(); public readonly HashSet<int> Ocultos = new HashSet<int>(); public J D;
        public Lado(J d) { D = d; foreach (var x in d["alloc"].L) { var p = x.L; Puntos[p[0].I] = p[1].I; } foreach (var x in d["over"].L) Cambios[x["id"].I] = x; foreach (var x in d["jewels"].L) Joyas[x["id"].I] = x; foreach (var x in d["hidden"].L) Ocultos.Add(x.I); }
        public static Lado De(J d) { return d.Nulo ? null : new Lado(d); }
    }

    /// <summary>El dibujo del árbol. Moverse y acercarse solo cambia una transformación; las piezas se dibujan por zonas y cuando se ven.</summary>
    class Lienzo : FrameworkElement
    {
        const double ZONA = 3000; const int LADO = 40;
        public static readonly Brush Oro = Ui.C("#E3C27A"), Falta = Ui.Meta, Sobra = Ui.Malo, Set1 = Ui.C("#C7A6FF"), Set2 = Ui.C("#7CC4EE"), Set3 = Ui.C("#F0A95F"); public static Brush ColorSet(int n) { return n == 1 ? Set1 : n == 2 ? Set2 : Set3; }
        static readonly Brush lineaOff = Ui.C("#5A4A42"), halo = Ui.C("#336FD0BA"), haloSobra = Ui.C("#33FF8F70"), vacio = Ui.C("#1F1518"), discoAsc = Ui.C("#66120B0D"), radioJoya = Ui.C("#1FC98BDB");
        readonly ContainerVisual raiz = new ContainerVisual(), zonas = new ContainerVisual(); readonly DrawingVisual fondo = new DrawingVisual(), lineas = new DrawingVisual(), encima = new DrawingVisual(), camino = new DrawingVisual(); readonly MatrixTransform vista = new MatrixTransform();
        readonly Dictionary<int, DrawingVisual> dibujadas = new Dictionary<int, DrawingVisual>(); readonly Dictionary<int, int> nivelDe = new Dictionary<int, int>();
        public readonly Dictionary<int, Nodo> Nodos = new Dictionary<int, Nodo>(); Dictionary<int, List<Nodo>> porZona = new Dictionary<int, List<Nodo>>(); List<Camino> caminos = new List<Camino>(); List<J> ascendencias = new List<J>(); string central = "";
        public Lado Mio, Meta; public string Modo = "comparar"; public double Z = 0.05; public Point Centro; int nivel = -1; public bool Tocado;
        public Nodo Sobre; public HashSet<int> Ruta = new HashSet<int>(); public bool RutaQuita; public List<Nodo> Hallados = new List<Nodo>();

        public Lienzo()
        {
            ClipToBounds = true; Focusable = true; raiz.Transform = vista; foreach (Visual v in new Visual[] { fondo, lineas, camino, zonas, encima }) raiz.Children.Add(v); AddVisualChild(raiz); RenderOptions.SetBitmapScalingMode(raiz, BitmapScalingMode.LowQuality); System.Windows.Automation.AutomationProperties.SetName(this, "Árbol de pasivas");
            SizeChanged += (s, a) => { if (!Tocado) Encuadrar(); else Mover(); };
        }
        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int i) { return raiz; }
        protected override void OnRender(DrawingContext c) { c.DrawRectangle(Ui.C("#CC120B0D"), null, new Rect(RenderSize)); }

        public void Datos(J d)
        {
            Nodos.Clear(); caminos.Clear(); porZona = new Dictionary<int, List<Nodo>>(); Tocado = false;
            foreach (var x in d["nodes"].L)
            {
                var n = new Nodo { Id = x["id"].I, X0 = x["x"].D, Y0 = x["y"].D, Tipo = x["t"].S, Icono = x["r"].D, Marco = x["o"].D, Img = x["i"].S, On = x["f"].S, Off = x["u"].S, Nombre = x["n"].S, Asc = x["a"].Nulo ? null : x["a"].S, Mision = x["q"].B, SoloSet = x["w"].B, Textos = x["s"].L.Select(y => y.S).ToArray(), Opciones = x["opts"].Nulo ? null : x["opts"].L };
                Nodos[n.Id] = n;
            }
            foreach (var x in d["lines"].L) { var p = x.L; Nodo a, b; if (!Nodos.TryGetValue(p[0].I, out a) || !Nodos.TryGetValue(p[1].I, out b)) continue; caminos.Add(p.Count > 2 ? new Camino { A = a, B = b, C0 = new Point(p[2].D, p[3].D), R = p[4].D } : new Camino { A = a, B = b }); }
            ascendencias = d["asc"].L; central = null; Acomodar();
        }
        /// <summary>Igual que en el juego, la ascendencia elegida va en el hueco del centro del árbol. Las demás quedan afuera.</summary>
        public string Central { get { return central ?? ""; } }
        void Acomodar()
        {
            var l = VeMio ? Mio : Meta ?? Mio; string id = l == null ? "" : l.D["asc"].S; if (id == central) return; central = id; var a = ascendencias.FirstOrDefault(x => x["id"].S == id); double dx = a == null ? 0 : a["x"].D, dy = a == null ? 0 : a["y"].D;
            porZona = new Dictionary<int, List<Nodo>>(); foreach (var n in Nodos.Values) { bool c = a != null && n.Asc == id; n.X = n.X0 - (c ? dx : 0); n.Y = n.Y0 - (c ? dy : 0); n.Celda = Celda(n.X, n.Y); List<Nodo> z; if (!porZona.TryGetValue(n.Celda, out z)) porZona[n.Celda] = z = new List<Nodo>(); z.Add(n); }
            foreach (var k in caminos) k.C = a != null && k.A.Asc == id && k.B.Asc == id ? new Point(k.C0.X - dx, k.C0.Y - dy) : k.C0;
        }
        Point Lugar(J a) { return a["id"].S == central ? new Point() : new Point(a["x"].D, a["y"].D); }
        static int Celda(double x, double y) { return ((int)Math.Floor(y / ZONA) + LADO / 2) * LADO + (int)Math.Floor(x / ZONA) + LADO / 2; }

        // ---- qué se muestra de cada pasiva
        public bool VeMio { get { return Mio != null && Modo != "meta"; } }
        public bool VeMeta { get { return Meta != null && Modo != "mio"; } }
        /// <summary>0 sin asignar, 1 asignada, 2 te falta, 3 no está en la meta.</summary>
        public int Estado(Nodo n) { bool a = VeMio && Mio.Puntos.ContainsKey(n.Id), b = VeMeta && Meta.Puntos.ContainsKey(n.Id); return VeMio && VeMeta ? a && b ? 1 : b ? 2 : a ? 3 : 0 : a || b ? 1 : 0; }
        Lado Principal(Nodo n) { return VeMio && (Mio.Puntos.ContainsKey(n.Id) || !VeMeta || !Meta.Puntos.ContainsKey(n.Id)) ? Mio : Meta; }
        public J Cambio(Nodo n, Lado l) { J j; return l != null && l.Cambios.TryGetValue(n.Id, out j) ? j : null; }
        public string NombreDe(Nodo n) { var c = Cambio(n, Principal(n)); return c != null ? c["n"].S : n.Nombre; }
        public string[] TextosDe(Nodo n) { var c = Cambio(n, Principal(n)); return c != null ? c["s"].L.Select(x => x.S).ToArray() : n.Textos; }
        public J Joya(Nodo n, Lado l) { J j; return l != null && l.Joyas.TryGetValue(n.Id, out j) ? j : null; }
        public bool Oculto(Nodo n) { return (!VeMio || Mio.Ocultos.Contains(n.Id)) && (!VeMeta || Meta.Ocultos.Contains(n.Id)) && (VeMio || VeMeta); }

        // ---- dibujo
        public void Redibujar() { Acomodar(); nivel = -1; Mover(); }
        public void Mover()
        {
            if (ActualWidth < 1) return; Z = Math.Max(0.01, Math.Min(1.4, Z)); vista.Matrix = new Matrix(Z, 0, 0, Z, ActualWidth / 2 - Centro.X * Z, ActualHeight / 2 - Centro.Y * Z);
            int nv = Z >= 0.5 ? 0 : Z >= 0.25 ? 1 : Z >= 0.125 ? 2 : Z >= 0.0625 ? 3 : Z >= 0.031 ? 4 : 5;
            if (nv != nivel) { if (nivel < 0) { zonas.Children.Clear(); dibujadas.Clear(); nivelDe.Clear(); } nivel = nv; Fondo(); Lineas(); Encima(); }
            double mx = ActualWidth / 2 / Z + 200, my = ActualHeight / 2 / Z + 200; int x0 = (int)Math.Floor((Centro.X - mx) / ZONA), x1 = (int)Math.Floor((Centro.X + mx) / ZONA), y0 = (int)Math.Floor((Centro.Y - my) / ZONA), y1 = (int)Math.Floor((Centro.Y + my) / ZONA);
            foreach (int k in porZona.Keys)
            {
                int x = k % LADO - LADO / 2, y = k / LADO - LADO / 2; if (x < x0 || x > x1 || y < y0 || y > y1) continue; int hecho; if (nivelDe.TryGetValue(k, out hecho) && hecho == nivel) continue;
                DrawingVisual v; if (!dibujadas.TryGetValue(k, out v)) { dibujadas[k] = v = new DrawingVisual(); zonas.Children.Add(v); } using (var c = v.RenderOpen()) foreach (var n in porZona[k]) Pasiva(c, n); nivelDe[k] = nivel;
            }
        }
        double Px(double p) { return p / Math.Max(0.018, nivel <= 0 ? 0.5 : 0.5 / (1 << nivel) * 1.35); } // grosor mínimo en pantalla, en unidades del árbol
        static void Img(DrawingContext c, ImageSource i, Point p, double r) { c.DrawImage(i, new Rect(p.X - r, p.Y - r, r * 2, r * 2)); }
        void Pasiva(DrawingContext c, Nodo n)
        {
            if (Oculto(n)) return; int e = Estado(n); var l = Principal(n); var p = n.P;
            if (n.Tipo == "AscendClassStart") { var m = Hojas.Dar("AscendancyMiddle", nivel, false); if (m != null) Img(c, m, p, n.Marco); return; }
            double r = n.Marco > 0 ? n.Marco : n.Icono; if (r <= 0) return;
            if (e >= 2) c.DrawEllipse(e == 2 ? halo : haloSobra, null, p, r * 1.45, r * 1.45);
            var ov = Cambio(n, l); var ico = Hojas.Dar(ov != null && !ov["i"].Nulo ? ov["i"].S : n.Img, nivel, e == 0); var mar = Hojas.Dar(e > 0 ? n.On : n.Off, nivel, false); bool socket = n.Tipo == "Socket" || n.On.IndexOf("jewelsocket", StringComparison.OrdinalIgnoreCase) >= 0;
            if (n.Mision && mar != null) Img(c, mar, p, r);
            if (!socket) { if (ico != null) Img(c, ico, p, n.Icono); else c.DrawEllipse(vacio, null, p, n.Icono, n.Icono); }
            if (!n.Mision) { if (mar != null) Img(c, mar, p, r); else c.DrawEllipse(null, new Pen(e > 0 ? Oro : lineaOff, 8), p, r * 0.85, r * 0.85); }
            var jy = socket ? Joya(n, l) ?? (VeMeta ? Joya(n, Meta) : null) : null; if (jy != null) { var a = Hojas.Dar(jy["key"].S, nivel, false) ?? Hojas.Dar("Diamond", nivel, false); if (a != null) Img(c, a, p, r); }
            if (e >= 2) c.DrawEllipse(null, new Pen(e == 2 ? Falta : Sobra, Math.Max(9, Px(2))), p, r * 1.12, r * 1.12);
            int set; if (e > 0 && nivel < 4 && l.Puntos.TryGetValue(n.Id, out set) && set > 0)
            {
                var q = new Point(p.X + r * 0.72, p.Y - r * 0.72); double t = Math.Max(19, Px(5)); c.DrawEllipse(ColorSet(set), new Pen(Ui.Oscuro, 3), q, t, t);
                var f = Texto(set.ToString(), t * 1.5, Ui.Oscuro, true); c.DrawText(f, new Point(q.X - f.Width / 2, q.Y - f.Height / 2));
            }
        }
        static FormattedText Texto(string s, double t, Brush b, bool fuerte) { return new FormattedText(s, Ui.Es, FlowDirection.LeftToRight, new Typeface(fuerte ? Ui.Num : Ui.Titulo, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), t, b); }
        void Fondo()
        {
            using (var c = fondo.RenderOpen()) foreach (var a in ascendencias)
            {
                string id = a["id"].S; bool mia = VeMio && Mio.D["asc"].S == id, meta = VeMeta && Meta.D["asc"].S == id, tapa = VeMio && Mio.D["asc"].S == a["by"].S || VeMeta && !VeMio && Meta.D["asc"].S == a["by"].S; if (!a["by"].Nulo && tapa || !a["of"].Nulo && !mia && !meta) continue;
                bool centro = id == central; var p = Lugar(a); double r = a["r"].D * (centro ? 1.0 : 0.96); c.DrawEllipse(discoAsc, new Pen(mia ? Oro : meta ? Falta : lineaOff, mia || meta ? Math.Max(14, Px(2.2)) : Math.Max(6, Px(0.8))), p, r, r);
                if (centro) continue; var f = Texto(a["n"].S, Math.Max(150, Math.Min(330, Px(9))), mia ? Oro : meta ? Falta : Ui.Suave, false); c.DrawText(f, new Point(p.X - f.Width / 2, p.Y - r - f.Height * 1.15));
            }
        }
        static void Trazo(StreamGeometryContext g, Camino k)
        {
            g.BeginFigure(k.A.P, false, false); if (k.R <= 0) { g.LineTo(k.B.P, true, false); return; }
            double cruz = (k.A.X - k.C.X) * (k.B.Y - k.C.Y) - (k.A.Y - k.C.Y) * (k.B.X - k.C.X); g.ArcTo(k.B.P, new Size(k.R, k.R), 0, false, cruz >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
        }
        void Lineas()
        {
            var grupos = new[] { new StreamGeometry(), new StreamGeometry(), new StreamGeometry(), new StreamGeometry() }; var ctx = grupos.Select(g => g.Open()).ToArray();
            foreach (var k in caminos)
            {
                if (Oculto(k.A) || Oculto(k.B)) continue; Func<Lado, bool> une = l => l != null && (l.Puntos.ContainsKey(k.A.Id) && l.Puntos.ContainsKey(k.B.Id)); bool a = VeMio && une(Mio), b = VeMeta && une(Meta);
                Trazo(ctx[VeMio && VeMeta ? a && b ? 1 : b ? 2 : a ? 3 : 0 : a || b ? 1 : 0], k);
            }
            foreach (var x in ctx) x.Close(); foreach (var g in grupos) g.Freeze();
            using (var c = lineas.RenderOpen()) for (int i = 0; i < 4; i++) c.DrawGeometry(null, new Pen(i == 0 ? lineaOff : i == 1 ? Oro : i == 2 ? Falta : Sobra, i == 0 ? Math.Max(7, Px(0.7)) : Math.Max(15, Px(2))), grupos[i]);
        }
        public void Encima()
        {
            using (var c = camino.RenderOpen()) if (Sobre != null) foreach (var k in caminos)
            {
                bool a = Ruta.Contains(k.A.Id), d = Ruta.Contains(k.B.Id); if (!a && !d) continue; if (!(a && d) && !((VeMio ? Mio : Meta) ?? Meta).Puntos.ContainsKey(a ? k.B.Id : k.A.Id)) continue;
                var g = new StreamGeometry(); using (var x = g.Open()) Trazo(x, k); g.Freeze(); c.DrawGeometry(null, new Pen(RutaQuita ? Sobra : Ui.Bien, Math.Max(17, Px(2.4))), g);
            }
            using (var c = encima.RenderOpen())
            {
                foreach (var n in Hallados) if (!Oculto(n)) c.DrawEllipse(null, new Pen(Brushes.White, Math.Max(10, Px(2.2))), n.P, Math.Max(n.Marco * 1.45, Px(7)), Math.Max(n.Marco * 1.45, Px(7)));
                if (Sobre == null) return; var b = RutaQuita ? Sobra : Ui.Bien;
                foreach (int id in Ruta) { Nodo n; if (Nodos.TryGetValue(id, out n)) c.DrawEllipse(null, new Pen(b, Math.Max(10, Px(2))), n.P, n.Marco * 1.1, n.Marco * 1.1); }
                double r = Math.Max(Sobre.Marco, 20) * 1.1; c.DrawEllipse(null, new Pen(Ui.Texto, Math.Max(7, Px(1.6))), Sobre.P, r, r);
                var j = Joya(Sobre, Principal(Sobre)); if (j != null && j["radius"].D > 0) c.DrawEllipse(radioJoya, new Pen(Ui.Caos, Math.Max(8, Px(1.4))), Sobre.P, j["radius"].D, j["radius"].D);
            }
        }

        // ---- moverse
        public Point AlArbol(Point p) { return new Point(Centro.X + (p.X - ActualWidth / 2) / Z, Centro.Y + (p.Y - ActualHeight / 2) / Z); }
        public Point APantalla(Point p) { return new Point((p.X - Centro.X) * Z + ActualWidth / 2, (p.Y - Centro.Y) * Z + ActualHeight / 2); }
        public void Acercar(double f, Point p) { Tocado = true; var a = AlArbol(p); Z = Math.Max(0.01, Math.Min(1.4, Z * f)); Centro = new Point(a.X - (p.X - ActualWidth / 2) / Z, a.Y - (p.Y - ActualHeight / 2) / Z); Mover(); }
        public void Encuadrar(Func<Nodo, bool> cuales = null)
        {
            if (Nodos.Count == 0 || ActualWidth < 1) return; Tocado = cuales != null; var l = Nodos.Values.Where(cuales ?? (n => (n.Asc == null || n.Asc == central) && !n.Mision && Estado(n) > 0)).ToList(); if (l.Count == 0) l = Nodos.Values.ToList();
            double a = l.Min(n => n.X), b = l.Max(n => n.X), c = l.Min(n => n.Y), d = l.Max(n => n.Y); Centro = new Point((a + b) / 2, (c + d) / 2); Z = Math.Min(0.7, Math.Min(ActualWidth / (b - a + 700), ActualHeight / (d - c + 700))); Mover();
        }
        public void Ascendencia() { string id = (VeMio ? Mio : Meta) == null ? "" : (VeMio ? Mio : Meta).D["asc"].S; var a = ascendencias.FirstOrDefault(x => x["id"].S == id); if (a == null) return; Tocado = true; Centro = Lugar(a); Z = Math.Min(ActualWidth, ActualHeight) / (a["r"].D * 2 + 700); Mover(); }
        public Nodo En(Point pantalla)
        {
            var p = AlArbol(pantalla); Nodo r = null; double mejor = double.MaxValue;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { List<Nodo> l; if (!porZona.TryGetValue(Celda(p.X + i * 300, p.Y + j * 300), out l)) continue; foreach (var n in l) { if (n.Tipo == "AscendClassStart") continue; double dx = n.X - p.X, dy = n.Y - p.Y, d = dx * dx + dy * dy, t = Math.Max(n.Marco, 5 / Z); if (d <= t * t && d < mejor && !Oculto(n)) { mejor = d; r = n; } } }
            return r;
        }
    }

    /// <summary>Árbol de pasivas interactivo: barra, dibujo y la ficha de la pasiva bajo el cursor.</summary>
    public class Arbol : Grid
    {
        readonly Estado e; internal readonly Lienzo L = new Lienzo(); readonly Border ficha = new Border(), prueba = new Border(), barra = new Border(), leyenda = new Border(); readonly TextBlock cargando = Ui.T("Cargando el árbol…", 17, Ui.Suave, Ui.Titulo), cuantos = Ui.T("", 13.5, Ui.Suave);
        readonly Action ampliar; string version = ""; J mostrado; int turno, puntos, hallado; Point agarre; bool arrastra, movio; readonly TextBox buscar = new TextBox { Width = 190, FontSize = 14 };
        public Task Carga = Task.FromResult(0); public bool Grande;

        public Arbol(Estado estado, Action alAmpliar)
        {
            e = estado; ampliar = alAmpliar; RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            ficha.Background = Ui.C("#F5241619"); ficha.BorderBrush = Ui.Pista; ficha.BorderThickness = new Thickness(1); ficha.CornerRadius = new CornerRadius(4); ficha.Padding = new Thickness(13, 10, 13, 11); ficha.Width = 370; ficha.HorizontalAlignment = HorizontalAlignment.Left; ficha.VerticalAlignment = VerticalAlignment.Top; ficha.IsHitTestVisible = false; ficha.Visibility = Visibility.Collapsed;
            prueba.VerticalAlignment = VerticalAlignment.Bottom; prueba.HorizontalAlignment = HorizontalAlignment.Center; leyenda.VerticalAlignment = VerticalAlignment.Bottom; leyenda.HorizontalAlignment = HorizontalAlignment.Left; leyenda.IsHitTestVisible = false; cargando.HorizontalAlignment = HorizontalAlignment.Center;
            var capa = new Grid { ClipToBounds = true }.Mas(L, cargando, leyenda.M(12, 0, 0, 10), prueba.M(0, 0, 0, 12), ficha); this.Mas(barra.M(0, 0, 0, 8), capa.En(0, 1));
            System.Windows.Automation.AutomationProperties.SetName(buscar, "Buscar pasiva"); buscar.TextChanged += (s, a) => Buscar(); buscar.KeyDown += (s, a) => { if (a.Key == Key.Enter && L.Hallados.Count > 0) { var n = L.Hallados[hallado++ % L.Hallados.Count]; L.Tocado = true; L.Centro = n.P; L.Z = Math.Max(L.Z, 0.22); L.Mover(); a.Handled = true; } };
            L.MouseWheel += (s, a) => { Rueda(a.GetPosition(L), a.Delta > 0); a.Handled = true; }; L.MouseLeftButtonDown += (s, a) => { L.Focus(); L.CaptureMouse(); Bajar(a.GetPosition(L)); };
            L.MouseMove += (s, a) => { if (a.LeftButton == MouseButtonState.Released) arrastra = false; Llevar(a.GetPosition(L)); }; L.MouseLeftButtonUp += (s, a) => { L.ReleaseMouseCapture(); Soltar(a.GetPosition(L)); };
            L.MouseRightButtonUp += (s, a) => Clic(L.En(a.GetPosition(L)), true); L.MouseLeave += (s, a) => { if (!arrastra) Senalar(null); };
        }
        internal void Rueda(Point p, bool cerca) { L.Acercar(cerca ? 1.22 : 1 / 1.22, p); Senalar(L.En(p)); Ubicar(p); }
        internal void Bajar(Point p) { agarre = p; arrastra = true; movio = false; }
        internal void Llevar(Point p)
        {
            if (!arrastra) { Senalar(L.En(p)); Ubicar(p); return; } if (!movio && (p - agarre).Length < 5) return;
            movio = true; L.Tocado = true; L.Centro = new Point(L.Centro.X - (p.X - agarre.X) / L.Z, L.Centro.Y - (p.Y - agarre.Y) / L.Z); agarre = p; Senalar(null); L.Mover();
        }
        internal void Soltar(Point p) { bool clic = arrastra && !movio; arrastra = false; if (clic) Clic(L.En(p), false); }
        internal TextBox Buscador { get { return buscar; } }

        // ---- datos
        public void Refrescar() { Carga = Cargar(); }
        async Task Cargar()
        {
            try
            {
                if (e.Foto == null || !e.Listo) return; int v = e.Version;
                if (e.ArbolEstado == null) { if (e.Motor.Dormido) cargando.Visibility = Visibility.Visible; var s = await e.Motor.Pedir("treeState"); if (v != e.Version) return; e.ArbolEstado = s; }
                if (mostrado == e.ArbolEstado) { cargando.Visibility = Visibility.Collapsed; Barra(); Buscada(); return; }
                string ver = e.ArbolEstado[e.ArbolEstado["cur"].Nulo ? "goal" : "cur"]["version"].S;
                if (ver != version) { cargando.Visibility = Visibility.Visible; var d = await e.Motor.Pedir("treeData"); await Task.Run(() => Hojas.Cargar()); if (v != e.Version || e.ArbolEstado == null) return; L.Datos(d); version = ver; }
                bool primera = mostrado == null; mostrado = e.ArbolEstado; L.Mio = Lado.De(mostrado["cur"]); L.Meta = Lado.De(mostrado["goal"]);
                if (L.Mio == null && L.Modo == "mio" || L.Meta == null && L.Modo == "meta") L.Modo = "comparar"; cargando.Visibility = Visibility.Collapsed; if (primera) L.Encuadrar(); L.Redibujar(); Barra(); Buscada(); var s2 = L.Sobre; L.Sobre = null; Senalar(s2);
            }
            catch (Exception x) { Registro.Error(x); cargando.Text = "No se pudo mostrar el árbol. En Ajustes puedes guardar un diagnóstico"; cargando.Visibility = Visibility.Visible; }
        }
        /// <summary>Al abrir el árbol, va a esta pasiva y la marca.</summary>
        public int IrA; void Buscada() { Nodo n; if (IrA == 0 || !L.Nodos.TryGetValue(IrA, out n)) return; IrA = 0; if (L.Estado(n) == 0) L.Modo = "comparar"; L.Tocado = true; L.Centro = n.P; L.Z = 0.3; L.Hallados = new List<Nodo> { n }; L.Redibujar(); Barra(); }
        static Button Chico(string t, Action a, bool activo, string ayuda) { var b = Ui.B(t, a); b.FontSize = 13.5; b.Padding = new Thickness(11, 6, 11, 6); if (activo) { b.Background = Ui.Meta; b.Foreground = Ui.Oscuro; } b.ToolTip = ayuda; return b; }
        void Barra()
        {
            var p = Ui.Pila(true); Action<string> modo = m => { L.Modo = m; Senalar(null); L.Redibujar(); Barra(); };
            if (L.Mio != null && L.Meta != null) foreach (var m in new[] { new[] { "comparar", "Comparar" }, new[] { "mio", "Mi personaje" }, new[] { "meta", "Meta" } }) { string k = m[0]; p.Children.Add(Chico(m[1], () => modo(k), L.Modo == k, null).M(0, 0, 5)); }
            if (buscar.Parent != null) ((Panel)buscar.Parent).Children.Remove(buscar); if (cuantos.Parent != null) ((Panel)cuantos.Parent).Children.Remove(cuantos);
            p.Mas(Ui.T("Buscar", 13.5, Ui.Suave).M(12, 0, 7), buscar, cuantos.M(8, 0, 0));
            var lp = L.VeMio ? L.Mio : L.Meta; int sets = lp == null ? 2 : Math.Max(2, lp.D["sets"].I); puntos = Math.Min(puntos, sets); var d = Ui.Pila(true); var c = new ComboBox { Width = 150, FontSize = 13.5, ItemsSource = new[] { "Puntos normales", "Puntos del set 1", "Puntos del set 2", "Puntos del set 3" }.Take(sets + 1).ToList(), SelectedIndex = puntos, ToolTip = "Qué puntos gasta el clic" }; System.Windows.Automation.AutomationProperties.SetName(c, "Puntos que gasta el clic"); c.SelectionChanged += (s, a) => puntos = Math.Max(0, c.SelectedIndex);
            d.Mas(c.M(0, 0, 10), Chico("−", () => L.Acercar(1 / 1.5, Medio()), false, "Alejar").M(0, 0, 5), Chico("+", () => L.Acercar(1.5, Medio()), false, "Acercar").M(0, 0, 5), Chico("Mi árbol", () => L.Encuadrar(), false, "Volver a las pasivas asignadas").M(0, 0, 5), Chico("Ascendencia", () => L.Ascendencia(), false, null).M(0, 0, 5), Chico(Grande ? "Reducir" : "Ampliar", () => { Grande = !Grande; ampliar(); Barra(); }, false, "Oculta los números de arriba para ver más árbol"));
            barra.Child = Ui.Cols(-1, 0).Mas(p, d.En(1));
            bool dos = L.VeMio && L.VeMeta; var le = Ui.Pila(true); Action<Brush, string> marca = (b, t) => le.Children.Add(Ui.Pila(true, new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Stroke = b, StrokeThickness = 3, VerticalAlignment = VerticalAlignment.Center }, Ui.T(t, 13, Ui.Texto).M(6, 0, 15)));
            if (dos) { int f = L.Nodos.Values.Count(n => L.Estado(n) == 2), so = L.Nodos.Values.Count(n => L.Estado(n) == 3); marca(Lienzo.Oro, "Coincide"); marca(Lienzo.Falta, "Te falta (" + f + ")"); marca(Lienzo.Sobra, "No está en la meta (" + so + ")"); }
            var pt = L.VeMio ? L.Mio : L.Meta; if (pt != null) { var q = pt.D["points"]; le.Children.Add(Ui.T((dos ? "Tú: " : "") + q["used"].S + " puntos, " + q["asc"].S + " de ascendencia" + string.Join("", new[] { "set1", "set2", "set3" }.Where(x => q[x].D > 0).Select(x => ", " + q[x].S + " solo del set " + x.Substring(3)).ToArray()), 13, Ui.Suave)); }
            if (L.Mio != null && L.Meta != null && L.Mio.D["version"].S != L.Meta.D["version"].S) le.Children.Add(Ui.T("La meta usa el árbol " + L.Meta.D["version"].S.Replace('_', '.') + ", más viejo que el tuyo", 13, Ui.Malo).M(15));
            leyenda.Child = le; leyenda.Background = Ui.C("#D9120B0D"); leyenda.Padding = new Thickness(9, 5, 9, 5); leyenda.CornerRadius = new CornerRadius(4);
            J tr = null; foreach (var l in new[] { L.Mio, L.Meta }) if (l != null && !l.D["trial"].Nulo) tr = l.D["trial"];
            prueba.Child = tr == null ? null : Ui.Caja(Ui.Pila(true, Ui.T("Estás probando cambios: " + tr["add"].S + (tr["add"].D == 1 ? " pasiva más y " : " pasivas más y ") + tr["del"].S + " menos", 14, Ui.Texto, null, true).M(0, 0, 14), Ui.B("Volver al árbol real", () => { var _ = e.ProbarArbol("treeReset", ""); }, true)), Ui.C("#F53A262A"), 9);
            leyenda.Margin = new Thickness(12, 0, 0, tr == null ? 10 : 70);
        }
        /// <summary>Marca las pasivas que PoB no pudo conectar y va hasta ellas.</summary>
        public void Mostrar(List<int> ids) { L.Hallados = ids.Where(L.Nodos.ContainsKey).Select(i => L.Nodos[i]).ToList(); if (L.Hallados.Count == 0) return; L.Encuadrar(L.Hallados.Contains); L.Z = Math.Min(L.Z, .3); L.Redibujar(); cuantos.Text = L.Hallados.Count + " sin conectar"; }
        Point Medio() { return new Point(L.ActualWidth / 2, L.ActualHeight / 2); }
        void Buscar()
        {
            var w = buscar.Text.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); hallado = 0;
            L.Hallados = w.Length == 0 || w.Length == 1 && w[0].Length < 2 ? new List<Nodo>() : L.Nodos.Values.Where(n => { if (L.Oculto(n)) return false; string t = (L.NombreDe(n) + " " + string.Join(" ", L.TextosDe(n))).ToLowerInvariant(); return w.All(t.Contains); }).OrderByDescending(n => L.Estado(n) > 0).ThenByDescending(n => n.Marco).ToList();
            cuantos.Text = w.Length == 0 ? "" : L.Hallados.Count == 0 ? "Sin resultados (en inglés)" : L.Hallados.Count + ", Enter para ir"; L.Encima();
        }

        // ---- pasiva bajo el cursor
        string Lado_ { get { return L.VeMio ? "cur" : "goal"; } }
        string Pedido(Nodo n, int opcion = 0) { return "{\"id\":" + n.Id + ",\"side\":\"" + Lado_ + "\",\"mode\":" + (n.Asc != null && !n.SoloSet ? 0 : puntos) + (opcion > 0 ? ",\"option\":" + opcion : "") + "}"; }
        internal async void Senalar(Nodo n)
        {
            if (n == L.Sobre) return; L.Sobre = n; L.Ruta.Clear(); int t = ++turno; L.Encima(); L.Cursor = n == null ? Cursors.Arrow : Cursors.Hand;
            if (n == null) { ficha.Visibility = Visibility.Collapsed; return; } Ficha(n, null, null); ficha.Visibility = Visibility.Visible;
            try
            {
                if (e.Ocupado || !e.Listo) return; var r = await e.Motor.Pedir("treePath", Pedido(n)); if (t != turno) return; L.RutaQuita = r["alloc"].B; foreach (var x in r["ids"].L) L.Ruta.Add(x.I); L.Encima(); Ficha(n, r, null);
                if (L.Ruta.Count == 0) return; await Task.Delay(180); if (t != turno || e.Ocupado) return; var f = await e.Motor.Pedir("treeEffect", Pedido(n)); if (t == turno) Ficha(n, r, f);
            }
            catch (Exception x) { Registro.Error(x); }
        }
        void Ficha(Nodo n, J ruta, J efecto)
        {
            var s = new StackPanel(); int est = L.Estado(n); s.Children.Add(Ui.T(L.NombreDe(n), 17, Ui.Texto, Ui.Titulo, true)); s.Children.Add(Ui.T(n.TipoEs, 12.5, Ui.Suave).M(0, 0, 0, 5));
            foreach (string x in L.TextosDe(n)) s.Children.Add(Ui.Parrafo(x, 14, Ui.Texto));
            if (n.Opciones != null && est == 0) foreach (var o in n.Opciones) s.Children.Add(Ui.Parrafo(o["n"].S + (o["s"].L.Count > 0 ? ": " + string.Join(", ", o["s"].L.Select(x => x.S).ToArray()) : ""), 13));
            foreach (var l in new[] { L.VeMio ? L.Mio : null, L.VeMeta ? L.Meta : null })
            {
                var j = L.Joya(n, l); if (j == null) continue; bool meta = l == L.Meta; s.Children.Add(Ui.T((L.VeMio && L.VeMeta ? meta ? "Meta: " : "Tuya: " : "") + j["name"].S, 14.5, Ui.Rareza(j["rarity"].S), Ui.Titulo, true).M(0, 6, 0, 0)); s.Children.Add(Ui.T(j["base"].S, 12.5, Ui.Suave));
                foreach (var m in j["mods"].L) s.Children.Add(Ui.Parrafo(m.S, 13, j["unread"].L.Any(u => u.S == m.S) ? Ui.Suave : Ui.Texto));
            }
            if (L.VeMio && L.VeMeta && est > 0)
            {
                var ca = L.Cambio(n, L.Mio); var cb = L.Cambio(n, L.Meta); string a = ca == null ? n.Nombre : ca["n"].S, b = cb == null ? n.Nombre : cb["n"].S; int sa, sb; L.Mio.Puntos.TryGetValue(n.Id, out sa); L.Meta.Puntos.TryGetValue(n.Id, out sb); Func<int, string> st = x => x == 0 ? "puntos normales" : "el set " + x;
                string t = est == 2 ? "Te falta para la meta" : est == 3 ? "La tienes, pero no está en la meta" : a != b ? "En la meta es " + b : sa != sb ? "La tienes con " + st(sa) + "; en la meta usa " + st(sb) : "La tienes, igual que en la meta"; s.Children.Add(Ui.Parrafo(t, 13.5, est == 2 || est == 1 && (a != b || sa != sb) ? Lienzo.Falta : est == 3 ? Lienzo.Sobra : Lienzo.Oro).M(0, 6, 0, 0));
            }
            int set; var pr = L.VeMio && L.Mio.Puntos.ContainsKey(n.Id) ? L.Mio : L.Meta; if (est > 0 && pr != null && pr.Puntos.TryGetValue(n.Id, out set) && set > 0) s.Children.Add(Ui.T("Solo activa con el set " + set, 13.5, Lienzo.ColorSet(set)));
            if (ruta != null)
            {
                int c = ruta["ids"].L.Count; bool q = ruta["alloc"].B; string t = c == 0 ? "Sin camino desde tu árbol" : q ? (c == 1 ? "Si la quitas" : "Si la quitas, se van " + c + " pasivas") : c == 1 ? "Si la asignas (1 punto)" : "Si la asignas (" + c + " puntos con el camino)"; s.Children.Add(new Border { Height = 1, Background = Ui.Pista }.M(0, 9, 0, 7)); s.Children.Add(Ui.T(t, 14, q ? Ui.Malo : c == 0 ? Ui.Suave : Ui.Bien, null, true));
                if (!ruta["attr"].Nulo && c > 0) s.Children.Add(Ui.Parrafo("Los atributos del camino cuentan como " + ruta["attr"].S + ". Se cambian con clic derecho.", 12.5)); if (c > 0 && efecto == null) s.Children.Add(Ui.T("Calculando…", 13, Ui.Suave)); else if (c > 0) s.Children.Add(Ui.Cambios(efecto, 9, 13));
                if (c > 0) s.Children.Add(Ui.Parrafo(q && n.Opciones != null ? "Clic para quitarla, clic derecho para cambiarla" : q ? "Clic para probar sin ella" : "Clic para probarla", 12.5).M(0, 6, 0, 0));
            }
            ficha.Child = s;
        }
        internal void Ubicar(Point p)
        {
            if (ficha.Visibility != Visibility.Visible) return; ficha.Measure(new Size(370, double.PositiveInfinity)); double h = ficha.DesiredSize.Height, x = p.X + 24, y = p.Y + 14; if (x + 376 > L.ActualWidth) x = p.X - 394; ficha.Margin = new Thickness(Math.Max(4, x), Math.Max(4, Math.Min(y, L.ActualHeight - h - 4)), 0, 0);
        }
        void Clic(Nodo n, bool derecho)
        {
            if (n == null || e.Ocupado || !e.Listo) return; var l = L.VeMio ? L.Mio : L.Meta; bool tiene = l != null && l.Puntos.ContainsKey(n.Id);
            if (derecho && !(tiene && n.Opciones != null)) return;
            if (n.Opciones != null && (!tiene || derecho))
            {
                var m = new ContextMenu(); int i = 0; foreach (var o in n.Opciones) { int k = ++i; var it = new MenuItem { Header = o["n"].S, ToolTip = string.Join("\n", o["s"].L.Select(x => x.S).ToArray()) }; it.Click += (s, a) => { var _ = e.ProbarArbol("treeClick", Pedido(n, k)); }; m.Items.Add(it); }
                m.PlacementTarget = L; m.IsOpen = true; return;
            }
            var t = e.ProbarArbol("treeClick", Pedido(n));
        }
    }
}
