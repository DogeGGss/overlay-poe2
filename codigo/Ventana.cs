using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace OverlayPoE2
{
    public class Ventana : Window
    {
        [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k);
        [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
        public static readonly string[] Pestanas = { "Estadísticas", "Mejoras", "Equipo", "Pasivas", "Gemas", "Sets de armas", "Squire", "Ítem copiado", "Todos los valores", "Cargar", "Ajustes" };
        readonly Estado e; readonly Border cabecera = new Border(), numeros = new Border(), pestanas = new Border(), contenido = new Border(), novedad = new Border();
        public string Actual = "Estadísticas", Detalle = "FireResist"; public Mini Mini; TextBlock aviso; Button actualizar;
        int pintada = -1, pintadaExtras; string pintadaPestana = ""; bool pintadaOcupado; J pintadaMejoras, pintadaItem; string pintadaError = "", fallaTeclas = ""; List<J> personajes; string actualTexto = "", metaTexto = ""; CancellationTokenSource permiso;

        public Ventana(Estado estado)
        {
            e = estado; Title = "Overlay PoE 2"; Width = 1280; Height = 860; MinWidth = 1080; MinHeight = 680; Background = Ui.Fondo; FontFamily = Ui.Cuerpo; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
            Icon = Ui.Arte("logo"); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            var g = new Grid(); foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) }) g.RowDefinitions.Add(new RowDefinition { Height = h });
            cabecera.Background = Ui.Panel; cabecera.Padding = new Thickness(22, 13, 22, 13); numeros.Padding = new Thickness(22, 14, 22, 6); pestanas.Padding = new Thickness(18, 0, 22, 0); contenido.Padding = new Thickness(22, 12, 22, 16);
            novedad.Background = Ui.Sub; g.Mas(novedad, cabecera.En(0, 1), numeros.En(0, 2), pestanas.En(0, 3), contenido.En(0, 4)); var dibujo = new Border { Opacity = 0.42 }; Ui.Fondear(dibujo, "fondo"); Content = new Grid().Mas(dibujo, g); // atenuado: los números mandan
            e.Cambio += Pintar;
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; reloj.Tick += (s, a) => Boton(); reloj.Start();
            SourceInitialized += (s, a) => { HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Mensaje); Teclas(); };
            Closed += (s, a) => { reloj.Stop(); for (int i = 1; i < 5; i++) UnregisterHotKey(new WindowInteropHelper(this).Handle, i); if (permiso != null) permiso.Cancel(); if (e.Log != null) e.Log.Parar(); if (Mini != null) Mini.Close(); };
            Pintar();
        }

        // ---------------------------------------------------------------- teclas globales
        static bool Leer(string t, out uint m, out uint k)
        {
            m = 0x4000; k = 0; string[] p = (t ?? "").Split('+');
            foreach (string x in p.Take(p.Length - 1)) m |= x == "Ctrl" ? 2u : x == "Alt" ? 1u : x == "Shift" ? 4u : 0u;
            Key key; if (!Enum.TryParse(p.Last(), out key) || key == Key.None) return false; k = (uint)KeyInterop.VirtualKeyFromKey(key); return k != 0;
        }
        void Teclas()
        {
            IntPtr h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; int i = 0; var mal = new List<string>();
            foreach (string t in new[] { e.Config.TeclaVentana, e.Config.TeclaActualizar, e.Config.TeclaItem, e.Config.TeclaMini }) { i++; UnregisterHotKey(h, i); uint m, k; if (!Leer(t, out m, out k) || !RegisterHotKey(h, i, m, k)) mal.Add(t); }
            fallaTeclas = mal.Count == 0 ? "" : "Otro programa ya usa " + string.Join(" y ", mal.ToArray()) + ". Elige otra combinación";
        }
        IntPtr Mensaje(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool ok) { if (msg == 0x0312) { ok = true; Tecla((int)w); } return IntPtr.Zero; }
        async void Tecla(int id)
        {
            if (id == 1) { if (IsVisible && WindowState != WindowState.Minimized && IsActive) WindowState = WindowState.Minimized; else Mostrar(); }
            else if (id == 2) await e.Actualizar();
            else if (id == 3) { VerMini(true); Mini.VerItem = true; await e.Evaluar(Portapapeles()); }
            else if (id == 4) VerMini(Mini == null || !Mini.IsVisible);
        }
        void Mostrar() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
        public void VerMini(bool ver) { if (Mini == null) { if (!ver) return; Mini = new Mini(e, Mostrar); } if (ver) { Mini.Topmost = false; Mini.Topmost = true; Mini.Show(); } else Mini.Hide(); }
        static string Portapapeles() { for (int i = 0; i < 5; i++) try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch (COMException) { Thread.Sleep(40); } return ""; }

        // ---------------------------------------------------------------- pintar
        public void Ir(string p) { Actual = p; Pintar(); }
        void Pintar()
        {
            if (e.Foto == null && e.Listo && !e.Ocupado && Actual != "Ajustes") Actual = "Cargar";
            Novedad(); Cabecera(); Pestanas_(); if (Actual == "Ajustes" && avisoVersion != null) avisoVersion.Text = e.AvisoVersion;
            bool foto = pintada != e.Version; if (foto) Numeros();
            if (foto || pintadaPestana != Actual || pintadaOcupado != e.Ocupado && (Actual == "Cargar" || Actual == "Mejoras" || Actual == "Estadísticas" && e.Foto == null) || pintadaExtras != e.Extras.Count || pintadaMejoras != e.Mejoras || pintadaItem != e.Item || pintadaError != e.ErrorItem) Contenido();
            pintada = e.Version; pintadaPestana = Actual; pintadaOcupado = e.Ocupado; pintadaExtras = e.Extras.Count; pintadaMejoras = e.Mejoras; pintadaItem = e.Item; pintadaError = e.ErrorItem;
        }
        static string Quien(J b) { return b.Nulo ? "Sin cargar" : (b["asc"].S != "" && b["asc"].S != "None" ? b["asc"].S : b["class"].S) + ", nivel " + b["level"].S; }

        TextBlock avisoVersion;
        void Novedad()
        {
            var a = e.Act; if (a.Nueva == null) { novedad.Child = null; novedad.Padding = new Thickness(0); return; }
            novedad.Padding = new Thickness(22, 8, 22, 8); string t = a.Bajando || a.Progreso == "Instalando…" && a.Problema == "" ? a.Progreso : a.Problema != "" ? a.Problema : "Hay una versión nueva, la " + a.Nueva.version + (string.IsNullOrEmpty(a.Nueva.notas) ? "" : ": " + a.Nueva.notas);
            var tx = Ui.T(t, 14.5, a.Problema != "" && !a.Bajando ? Ui.Malo : Ui.Texto); tx.ToolTip = t; var bs = Ui.Pila(true);
            if (!a.Bajando) { bs.Children.Add(Ui.B("Ahora no", () => { a.Nueva = null; Pintar(); })); bs.Children.Add(Ui.B(a.Problema != "" ? "Reintentar" : "Actualizar app", ActualizarApp, true).M(8)); }
            novedad.Child = Ui.Cols(-1, 0).Mas(tx, bs.M(16).En(1));
        }
        async void ActualizarApp() { if (await e.ActualizarApp()) Close(); }

        void Cabecera()
        {
            var f = e.Foto ?? new J(null);
            var nombres = Ui.Pila(true, Ui.Icono("logo", 40, Ui.Meta), Ui.Pila(false, Ui.T("Tu personaje", 12, Ui.Suave), Ui.T(Quien(f["cur"]), 20, Ui.Texto, Ui.Titulo, true)).M(Ui.Arte("logo") != null ? 14 : 0), Ui.Pila(false, Ui.T("Meta", 12, Ui.Suave), Ui.T(Quien(f["goal"]), 20, Ui.Meta, Ui.Titulo, true)).M(34));
            var der = Ui.Pila(true); der.VerticalAlignment = VerticalAlignment.Center;
            if (f["loadouts"].L.Count > 1) der.Children.Add(Lista("Etapa de la meta", f["loadouts"].L.Select(x => x.S).ToList(), f["loadout"].I - 1, i => { var _ = e.Elegir("loadout", (i + 1).ToString()); }, 170));
            if (f["skills"].L.Count > 0) { var h = f["skills"].L.Select(x => x.S).ToList(); der.Children.Add(Lista("Habilidad", h, h.IndexOf(f["skill"].S), i => { var _ = e.Elegir("skill", h[i]); }, 190)); }
            var mini = Ui.B("Mini overlay", () => VerMini(Mini == null || !Mini.IsVisible)); mini.VerticalAlignment = VerticalAlignment.Bottom; der.Children.Add(mini.M(10));
            actualizar = Ui.B("Actualizar", () => { var _ = e.Actualizar(); }, true); actualizar.MinWidth = 124; actualizar.VerticalAlignment = VerticalAlignment.Bottom; der.Children.Add(actualizar.M(10)); Boton();
            var dib = Ui.Arte("cabecera"); var cen = dib == null ? null : new Border { Margin = new Thickness(20, -13, 16, -13), ClipToBounds = true, Child = new Image { Source = dib, Stretch = Stretch.UniformToFill, MaxWidth = 472, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center } };
            cabecera.Child = Ui.Cols(0, -1, 0).Mas(nombres, cen == null ? null : cen.En(1), der.En(2));
        }
        void Boton() { if (actualizar == null) return; int s = e.Espera; string t = s > 0 ? "Espera " + s + " s" : "Actualizar"; if ((string)actualizar.Content != t) actualizar.Content = t; actualizar.IsEnabled = e.Listo && !e.Ocupado && s == 0; }
        UIElement Lista(string rotulo, List<string> l, int sel, Action<int> al, double ancho)
        {
            var c = new ComboBox { Width = ancho, ItemsSource = l, SelectedIndex = sel, IsEnabled = !e.Ocupado, FontSize = 14 }; System.Windows.Automation.AutomationProperties.SetName(c, rotulo);
            c.SelectionChanged += (s, a) => { if (c.SelectedIndex >= 0) al(c.SelectedIndex); };
            return Ui.Pila(false, Ui.T(rotulo, 12, Ui.Suave).M(0, 0, 0, 3), c).M(10);
        }

        void Numeros()
        {
            var f = e.Foto; if (f == null) { numeros.Child = null; return; }
            var res = Ui.Cols(-1, -1, -1, -1); int n = 0;
            foreach (var r in f["resist"].L)
            {
                J a = r["cur"], m = r["goal"], v = a.Nulo ? m : a; var c = Ui.Elemento(r["id"].S); bool inm = v["immune"].B; double falta = v["max"].D - v["val"].D; string id = r["id"].S + "Resist";
                var arriba = Ui.Cols(0, -1, 0).Mas(Ui.Icono("res_" + r["label"].S.ToLower(), 30, c), Ui.T(r["label"].S, 16, Ui.Texto, null, true).M(9).En(1), Ui.T(inm ? "" : falta > 0 ? "Faltan " + Ui.F(falta) : "Al tope", 15, falta > 0 ? Ui.Malo : Ui.Bien, Ui.Num, true).En(2));
                var grande = Ui.Pila(true, Ui.T(Ui.TextoRes(v), 40, falta > 0 && !inm ? Ui.Malo : Ui.Texto, Ui.Num, true), Ui.T(inm ? "" : "/ " + Ui.F(v["max"].N, 0, "%"), 19, Ui.Suave, Ui.Num).M(8, 10));
                double sobra = v["over"].D;
                var abajo = Ui.Cols(-1, 0).Mas(Ui.T(m.Nulo || a.Nulo ? "" : "Meta " + Ui.TextoRes(m) + (m["over"].D > 0 ? " (+" + Ui.F(m["over"].D) + " de sobra)" : ""), 13, Ui.Meta), Ui.T(sobra > 0 ? "Sobran " + Ui.F(sobra) : "", 13, Ui.Suave).En(1));
                var b = new Button { Content = Ui.Pila(false, arriba, grande.M(0, 1, 0, 5), inm ? null : Ui.Barra(v["val"].D, v["max"].D, a.Nulo || m.Nulo ? (double?)null : m["val"].D, c), abajo.M(0, 8, 0, 0)), Background = Ui.Panel, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(15, 11, 15, 11), FontWeight = FontWeights.Normal, ToolTip = "Ver de dónde sale" };
                b.Click += (s, x) => { Detalle = id; pintadaPestana = ""; Ir("Estadísticas"); }; res.Children.Add(b.M(n == 0 ? 0 : 6, 0, n == 3 ? 0 : 6, 0).En(n++));
            }
            var lista = new List<J> { Ui.Dano(f) }; foreach (string s in new[] { "TotalEHP", "Life", "EnergyShield", "Mana", "Spirit" }) lista.Add(Ui.Stat(f, s)); lista = lista.Where(x => !x.Nulo).ToList();
            var ico = new Dictionary<string, string> { { "TotalEHP", "stat_aguante" }, { "Life", "stat_vida" }, { "EnergyShield", "stat_escudo" }, { "Mana", "stat_mana" }, { "Spirit", "stat_espiritu" } };
            var clave = Ui.Cols(lista.Select(x => -1.0).ToArray()); n = 0;
            foreach (var x in lista)
            {
                string i; if (!ico.TryGetValue(x["stat"].S, out i)) i = "stat_dano"; bool dos = !x["cur"].Nulo && !x["goal"].Nulo; double d = x["cur"].D - x["goal"].D; int dec = Math.Max(x["cur"].D, x["goal"].D) >= 100 ? 0 : x["dec"].I;
                clave.Children.Add(Ui.Pila(true, Ui.Icono(i, 34, Ui.Suave), Ui.Pila(false, Ui.T(x["label"].S.Replace("Aguante efectivo (EHP)", "Aguante (EHP)"), 12.5, Ui.Suave), Ui.Pila(true, Ui.T(Ui.F(f["hasCur"].B ? x["cur"].N ?? 0 : x["goal"].N, dec, x["suffix"].S), 23, Ui.Texto, Ui.Num, true), Ui.T(f["hasCur"].B && f["hasGoal"].B ? "/ " + Ui.F(x["goal"].N, dec, x["suffix"].S) : "", 15, Ui.Meta, Ui.Num).M(6, 4))).M(10)).En(n++));
            }
            var pie = Ui.Pila(true).M(2, 9, 0, 0); if (f["hasCur"].B) { var pen = Ui.B("Penalización de campaña: " + Ui.F(f["penalty"].N, 0, "%") + (f["penaltyFixed"].B ? "" : e.Config.Origen == "cuenta" && !e.Ejemplo ? " (estimada, revísala)" : ""), () => Ir("Ajustes")); pen.Background = Brushes.Transparent; pen.Foreground = Ui.Suave; pen.FontSize = 13.5; pen.FontWeight = FontWeights.Normal; pen.Padding = new Thickness(0, 2, 0, 2); pen.ToolTip = "Cambiarla en Ajustes"; pie.Children.Add(pen.M(-2, 0, 22, 0)); }
            if (f["notes"].L.Count > 0) { var av = Ui.B(f["notes"].L.Count == 1 ? "1 aviso de lectura" : f["notes"].L.Count + " avisos de lectura", () => Ir("Equipo")); av.Background = Brushes.Transparent; av.Foreground = Ui.Malo; av.FontSize = 13.5; av.Padding = new Thickness(0, 2, 0, 2); pie.Children.Add(av.M(0, 0, 22, 0)); }
            pie.Children.Add(Ui.T(string.Join(".  ", f["warnings"].L.Select(x => x.S).ToArray()), 14, Ui.Malo, null, true));
            var gm = Ui.B("Guardar personaje como meta", GuardarMeta); gm.FontSize = 13.5; gm.Padding = new Thickness(11, 5, 11, 5); gm.VerticalAlignment = VerticalAlignment.Bottom; gm.ToolTip = "Tu personaje de hoy pasa a ser la build a seguir"; gm.IsEnabled = !e.Ejemplo;
            numeros.Child = Ui.Pila(false, res, clave.M(2, 14, 0, 0), Ui.Cols(-1, 0).Mas(pie, f["hasCur"].B ? gm.M(12, 5, 0, 0).En(1) : null));
        }

        async void GuardarMeta()
        {
            if (e.Ocupado) return; bool prueba = e.ArbolEstado != null && !e.ArbolEstado["cur"]["trial"].Nulo;
            string t = (e.Foto["hasGoal"].B ? "Tu personaje de hoy va a reemplazar a la meta actual (" + Quien(e.Foto["goal"]) + "). La meta actual queda guardada y puedes volver a ella en Cargar." : "Tu personaje de hoy va a ser la build a seguir.") + (prueba ? "\n\nIncluye las pasivas que estás probando en el árbol." : "");
            if (MessageBox.Show(this, t + "\n\n¿Guardar?", "Guardar como meta", MessageBoxButton.YesNo) == MessageBoxResult.Yes) await e.GuardarComoMeta();
        }

        void Pestanas_()
        {
            var p = Ui.Pila(true);
            foreach (string s in Pestanas)
            {
                if (s == "Squire" && (e.Foto == null || !e.Foto["squire"].B)) continue;
                string t = s; var b = new Button { Content = Ui.T(s, 14.5, s == Actual ? Ui.Texto : Ui.Suave, null, s == Actual), Background = Brushes.Transparent, Padding = new Thickness(9, 8, 9, 7) }; b.Click += (o, a) => Ir(t);
                p.Children.Add(Ui.Pila(false, b, new Border { Height = 3, Background = s == Actual ? Ui.Meta : Brushes.Transparent, Margin = new Thickness(11, 0, 11, 0) }).M(0, 0, 3, 0));
            }
            string tx = e.Ocupado || e.AvisoMalo ? e.Aviso : e.Conviene != "" ? e.Conviene : e.Aviso;
            aviso = Ui.T(tx, 13.5, e.AvisoMalo && !e.Ocupado ? Ui.Malo : e.Conviene != "" && !e.Ocupado ? Ui.Meta : Ui.Suave); aviso.ToolTip = tx == "" ? null : tx;
            pestanas.Child = Ui.Cols(0, -1).Mas(p, aviso.Derecha().M(16).En(1)); pestanas.BorderBrush = Ui.Pista; pestanas.BorderThickness = new Thickness(0, 0, 0, 1);
        }

        void Contenido()
        {
            turnoDetalle++;
            numeros.Visibility = Arbol != null && Arbol.Grande && Actual == "Pasivas" ? Visibility.Collapsed : Visibility.Visible;
            if (Actual == "Cargar") { contenido.Child = Ui.Rodar(Cargar()); return; }
            if (Actual == "Ajustes") { contenido.Child = Ui.Rodar(Ajustes()); return; }
            if (e.Foto == null) { contenido.Child = Ui.T(e.Ocupado ? "Abriendo el motor de cálculo. Tarda unos segundos…" : e.Aviso, 18, Ui.Suave, Ui.Titulo).M(4); return; }
            contenido.Child = Actual == "Estadísticas" ? Estadisticas() : Actual == "Mejoras" ? Mejoras() : Actual == "Equipo" ? Equipo() : Actual == "Pasivas" ? Pasivas() : Actual == "Gemas" ? Gemas() : Actual == "Sets de armas" ? SetsDeArmas() : Actual == "Squire" ? Squire() : Actual == "Ítem copiado" ? ItemCopiado() : Todos();
        }

        // ---------------------------------------------------------------- estadísticas
        int turnoDetalle; bool detalleMeta;
        UIElement Estadisticas()
        {
            var f = e.Foto; var det = new Border { Background = Ui.Panel, BorderBrush = Ui.Pista, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(14, 12, 6, 12) };
            string[] orden = { "Daño", "Resistencias", "Aguante", "Vida y recursos", "Mitigación", "Recuperación", "Atributos", "Costos", "Movimiento" }; if (Ui.Dano(f)["cat"].S == "Esbirros") orden = new[] { "Esbirros" }.Concat(orden).ToArray(); else orden = orden.Concat(new[] { "Esbirros" }).ToArray();
            var grupos = f["stats"].L.GroupBy(x => x["cat"].S).OrderBy(g => Array.IndexOf(orden, g.Key)).ToList(); var botones = new List<Button>(); var tarjetas = new List<Border>(); var altos = new List<int>();
            foreach (var g in grupos)
            {
                var s = new StackPanel(); string cat = g.Key; int cuantas = g.Count();
                foreach (var x in g)
                {
                    J fila = x; bool dos = f["hasCur"].B && f["hasGoal"].B; double d = x["cur"].D - x["goal"].D; int dec = x["dec"].I; string suf = x["suffix"].S;
                    double? pc = !dos || suf.StartsWith("%") || x["goal"].D <= 1e-9 ? (double?)null : d / Math.Abs(x["goal"].D) * 100; bool infinito = Math.Abs(x["cur"].D) >= 1e14 || Math.Abs(x["goal"].D) >= 1e14;
                    var bt = new Button { Content = Fila(x["label"].S, f["hasCur"].B ? Ui.F(x["cur"].N, dec, suf) : "–", f["hasGoal"].B ? Ui.F(x["goal"].N, dec, suf) : "–", dos && !infinito ? Ui.F(d, dec, suf, true) : "", pc == null || infinito || Math.Abs(pc.Value) < .5 ? "" : Ui.F(pc, 0, "%", true), dos ? Ui.ColorDif(d, x["lower"].B) : Ui.Suave, false), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 3, 7, 3), FontWeight = FontWeights.Normal, Tag = x["stat"].S, ToolTip = x["label"].S };
                    bt.Background = x["stat"].S == Detalle ? Ui.Boton : Brushes.Transparent;
                    bt.Click += (o, q) => { foreach (var k in botones) k.Background = k == bt ? Ui.Boton : Brushes.Transparent; Detalle = fila["stat"].S; VerDetalle(det, fila["id"].S); }; botones.Add(bt); s.Children.Add(bt);
                }
                tarjetas.Add(Ui.Seccion(e.Config, cat, ab => ab ? Fila(cat, "Ahora", "Meta", "Diferencia", "", Ui.Suave, true) : Fila(cat, "", "", "", cuantas.ToString(), Ui.Suave, true), s).M(0, 0, 0, 12)); altos.Add(cuantas + 2);
            }
            // Una columna si no entran dos con los números completos
            var izq = new StackPanel(); var der = new StackPanel(); var lista = new Grid(); lista.ColumnDefinitions.Add(new ColumnDefinition()); lista.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) }); lista.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) }); lista.Mas(izq, der.En(2)); int columnas = 0;
            Action<double> acomodar = ancho => { int n = ancho >= 960 ? 2 : 1; if (n == columnas) return; columnas = n; izq.Children.Clear(); der.Children.Clear(); int a = 0, b = 0; for (int i = 0; i < tarjetas.Count; i++) if (n == 1 || a <= b) { izq.Children.Add(tarjetas[i]); a += altos[i]; } else { der.Children.Add(tarjetas[i]); b += altos[i]; } lista.ColumnDefinitions[1].Width = new GridLength(n == 2 ? 12 : 0); lista.ColumnDefinitions[2].Width = n == 2 ? new GridLength(1, GridUnitType.Star) : new GridLength(0); };
            acomodar(Math.Max(0, ActualWidth - 460)); var rueda = Ui.Rodar(lista.M(0, 0, 8)); rueda.SizeChanged += (o, a) => acomodar(a.NewSize.Width - 20);
            var sel = f["stats"].L.FirstOrDefault(x => x["stat"].S == Detalle); if (sel == null) sel = f["stats"].L.FirstOrDefault(); if (sel != null) VerDetalle(det, sel["id"].S);
            return Ui.Cols(-1, 392).Mas(rueda, det.M(8).En(1));
        }
        static Grid Fila(string n, string a, string m, string d, string p, Brush c, bool titulo)
        {
            double t = titulo ? 12.5 : 14.5; var fn = titulo ? Ui.Cuerpo : Ui.Num; var g = Ui.Cols(-1, 84, 84, 90, 50);
            return g.Mas(Ui.T(n, titulo ? 16.5 : 14, titulo ? Ui.Texto : Ui.Suave, titulo ? Ui.Titulo : null, titulo), Ui.T(a, t, titulo ? Ui.Suave : Ui.Texto, fn, !titulo).Derecha().En(1), Ui.T(m, t, titulo ? Ui.Suave : Ui.Meta, fn).Derecha().En(2), Ui.T(d, t, c, fn).Derecha().En(3), Ui.T(p, 13, c, fn).Derecha().En(4));
        }
        /// <summary>Todo lo que influye en un número. Primero la lista, y enseguida cuánto aporta cada cosa, medido quitándola.</summary>
        public bool Midiendo; internal void Elegir(string stat) { Detalle = stat; Contenido(); }
        async void VerDetalle(Border det, string id)
        {
            int t = ++turnoDetalle; Midiendo = true; bool hc = e.Foto["hasCur"].B, hg = e.Foto["hasGoal"].B, meta = hg && (detalleMeta || !hc); string lado = meta ? "goal" : "cur", pide = "{\"id\":\"" + id + "\",\"side\":\"" + lado + "\"}";
            try
            {
                J d = await e.Motor.Pedir("detail", id); if (t != turnoDetalle) return; J fa = await e.Motor.Pedir("factors", pide); if (t != turnoDetalle) return;
                var marcha = Ui.T("", 13, Ui.Suave); PintarDetalle(det, id, d, fa, meta, marcha); if (fa["total"].I == 0 || fa["done"].I >= fa["total"].I) return;
                while (true)
                {
                    var m = await e.Motor.Pedir("measure", "{\"side\":\"" + lado + "\",\"ms\":220}"); if (t != turnoDetalle) return;
                    if (m["total"].I == 0) { marcha.Text = "PoB no pudo medir cada aporte"; return; } if (m["done"].I >= m["total"].I) break; marcha.Text = "Midiendo cuánto aporta cada cosa: " + m["done"].S + " de " + m["total"].S;
                }
                fa = await e.Motor.Pedir("factors", pide); if (t == turnoDetalle) PintarDetalle(det, id, d, fa, meta, Ui.T("", 13));
            }
            catch (Exception x) { Registro.Error(x); if (t == turnoDetalle) det.Child = Ui.Parrafo("PoB no pudo explicar este número", 14); }
            finally { if (t == turnoDetalle) Midiendo = false; }
        }
        void PintarDetalle(Border det, string id, J d, J fa, bool meta, TextBlock marcha)
        {
            var viejo = det.Child as ScrollViewer; double alto = viejo != null && (string)viejo.Tag == id + meta ? viejo.VerticalOffset : 0;
            var s = new StackPanel(); var titulo = Ui.Parrafo(d["label"].S, 19, Ui.Texto); titulo.FontFamily = Ui.Titulo; s.Children.Add(titulo); int dec = fa["dec"].I; string suf = fa["suffix"].S; bool medido = fa["total"].I > 0 && fa["done"].I >= fa["total"].I;
            if (e.Foto["hasCur"].B && e.Foto["hasGoal"].B) { var p = Ui.Pila(true); foreach (bool q in new[] { false, true }) { bool k = q; var b = Ui.B(k ? "Meta" : "Tu personaje", () => { detalleMeta = k; VerDetalle(det, id); }, k == meta); b.FontSize = 13.5; b.Padding = new Thickness(11, 5, 11, 5); p.Children.Add(b.M(0, 0, 6)); } s.Children.Add(p.M(0, 9, 0, 0)); }
            else s.Children.Add(Ui.T(meta ? "Meta" : "Tu personaje", 14, meta ? Ui.Meta : Ui.Texto, null, true).M(0, 6, 0, 0));
            s.Children.Add(Ui.Parrafo(medido ? "Al lado de cada cosa, cuánto suma tenerla. Los aportes se potencian entre sí, por eso no suman el total." : "Todo lo que influye en este número:", 12.5).M(0, 8, 0, 6)); if (!medido) { if (marcha.Text == "") marcha.Text = "Midiendo cuánto aporta cada cosa…"; s.Children.Add(marcha.M(0, 0, 0, 6)); }
            var filas = fa["rows"].L; Func<J, bool> nada = x => medido && !x["impact"].Nulo && x["impact"].D == 0;
            foreach (string g in new[] { "Árbol", "Equipo", "Joyas", "Gemas", "Otros", "Enemigo" }) Factores(s, g == "Joyas" ? "Joyas del árbol" : g == "Enemigo" ? "Del enemigo" : g, filas.Where(x => x["group"].S == g && !nada(x)).ToList(), dec, suf, fa["lower"].B, meta);
            Factores(s, "Hoy no cambian este número", filas.Where(nada).ToList(), dec, suf, false, meta);
            if (filas.Count == 0) s.Children.Add(Ui.Parrafo(medido ? "Nada de lo que tienes puesto cambia este número" : "PoB no lista modificadores para este número. Mido cada pasiva, ítem y gema para encontrarlos.", 13).M(0, 4, 0, 8));
            var l = d[meta ? "goal" : "cur"]["lines"].L; if (l.Count > 0) { var c = new StackPanel(); foreach (var x in l.Take(40)) c.Children.Add(Ui.Parrafo(Ui.Cuenta(x.S), 13.5, Ui.Suave).M(9, 1, 6)); s.Children.Add(Ui.Seccion(e.Config, "Cuenta de PoB", ab => Ui.T("La cuenta de PoB", 14, Ui.Texto, null, true), c).M(0, 0, 0, 8)); }
            s.M(0, 0, 8); var r = Ui.Rodar(s); r.Tag = id + meta; det.Child = r; if (alto > 0) r.ScrollToVerticalOffset(alto);
        }
        static TextBlock Nombre(J x) { var t = Ui.Parrafo(x["name"].S, 14, x["rarity"].Nulo ? Ui.Texto : Ui.Rareza(x["rarity"].S)); t.FontWeight = FontWeights.SemiBold; return t; }
        void ArbolListo() { if (Arbol == null) Arbol = new Arbol(e, () => numeros.Visibility = Arbol.Grande && Actual == "Pasivas" ? Visibility.Collapsed : Visibility.Visible); }
        void Factores(StackPanel s, string nombre, List<J> filas, int dec, string suf, bool menos, bool meta)
        {
            if (filas.Count == 0) return; var c = new StackPanel();
            foreach (var x in filas)
            {
                var v = new StackPanel(); double im = x["impact"].D; string im2 = x["impact"].Nulo || im == 0 ? "" : Ui.F(im, dec == 0 && Math.Abs(im) < 1 ? 2 : dec, suf, true) + (suf.StartsWith("%") || x["pct"].Nulo || Math.Abs(x["pct"].D) < .05 ? "" : "  (" + Ui.F(x["pct"].D, Math.Abs(x["pct"].D) < 10 ? 1 : 0, "%", true) + ")");
                v.Children.Add(Ui.Cols(-1, 0).Mas(Nombre(x), Ui.T(im2, 14, Ui.ColorDif(im, menos), Ui.Num, true).M(8).En(1)));
                string sub = x["sub"].S + (x["only"].B ? (x["sub"].S == "" ? "" : ", ") + (meta ? "te falta" : "no está en la meta") : ""); if (sub != "") v.Children.Add(Ui.T(sub, 12.5, x["only"].B ? meta ? Ui.Meta : Ui.Malo : Ui.Suave));
                foreach (var y in x["lines"].L) v.Children.Add(Ui.Parrafo(y.S, 13, Ui.Suave));
                if (x["whole"].B) v.Children.Add(Ui.Parrafo("Influye de forma indirecta, por otro atributo o una joya", 12.5));
                if (x["node"].Nulo) { c.Children.Add(v.M(9, 4, 8, 4)); continue; }
                int nodo = x["node"].I; var b = new Button { Content = v, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, Padding = new Thickness(7, 2, 6, 2), FontWeight = FontWeights.Normal, ToolTip = "Ver en el árbol" }; b.Click += (o, a) => { vistaPasivas = 0; ArbolListo(); Arbol.IrA = nodo; Ir("Pasivas"); }; c.Children.Add(b);
            }
            int n = filas.Count; s.Children.Add(Ui.Seccion(e.Config, "Factores: " + nombre, ab => Ui.Cols(-1, 0).Mas(Ui.T(nombre, 14, Ui.Texto, null, true), Ui.T(n.ToString(), 13, Ui.Suave).En(1)), c).M(0, 0, 0, 8));
        }

        // ---------------------------------------------------------------- mejoras
        UIElement Mejoras()
        {
            var f = e.Foto; if (!f["hasCur"].B || !f["hasGoal"].B) return Falta();
            if (e.Mejoras == null) { if (!e.Ocupado && !e.AvisoMalo) Dispatcher.BeginInvoke(new Action(() => { if (Actual == "Mejoras" && e.Mejoras == null) { var _ = e.CalcularMejoras(); } })); return Ui.T(e.AvisoMalo ? e.Aviso : "Probando cada cambio en tu personaje…", 17, Ui.Suave, Ui.Titulo); }
            var s = new StackPanel { MaxWidth = 980, HorizontalAlignment = HorizontalAlignment.Left };
            s.Children.Add(Ui.Parrafo("Cada pieza de la meta, probada sola en tu personaje de hoy. Las pasivas no cuentan los puntos del camino hasta ellas.", 14).M(0, 0, 0, 12));
            Func<string, string, string, string, string, bool, Grid> fila = (k, n, d, a, r, t) => Ui.Cols(90, 430, 130, 130, 170).Mas(Ui.T(k, 14, Ui.Suave), Ui.T(n, 15, t ? Ui.Suave : Ui.Texto).En(1), Num(d, t).En(2), Num(a, t).En(3), Num(r, t).En(4));
            s.Children.Add(fila("", "", "Daño", "Aguante", "Resistencia útil", true).M(0, 0, 0, 5)); int quietas = 0;
            foreach (var x in e.Mejoras["list"].L)
            {
                if (Math.Abs(x["dps"].D) < .05 && Math.Abs(x["ehp"].D) < .05 && Math.Abs(x["res"].D) < .5) { quietas++; continue; }
                s.Children.Add(fila(x["kind"].S, x["name"].S, Ui.F(x["dps"].N, 1, "%", true), Ui.F(x["ehp"].N, 1, "%", true), Ui.F(x["res"].N, 0, "", true), false).M(0, 5));
            }
            if (quietas > 0) s.Children.Add(Ui.Parrafo("Otras " + quietas + " pasivas no cambian estos números por sí solas.", 13.5).M(0, 12));
            return Ui.Rodar(s);
        }
        static TextBlock Num(string s, bool t) { return Ui.T(s, t ? 13 : 17, t || s.StartsWith("0") ? Ui.Suave : s.StartsWith("-") ? Ui.Malo : Ui.Bien, t ? Ui.Cuerpo : Ui.Num, !t).Derecha(); }
        UIElement Falta() { var b = Ui.B("Ir a Cargar", () => Ir("Cargar"), true); b.HorizontalAlignment = HorizontalAlignment.Left; return Ui.Pila(false, Ui.Icono("vacio", 180, Ui.Suave), Ui.T(e.Foto["hasCur"].B ? "Falta la build a seguir" : "Falta tu personaje", 20, Ui.Texto, Ui.Titulo), b.M(0, 12)); }

        // ---------------------------------------------------------------- equipo, pasivas, gemas, ítem
        static readonly Dictionary<string, string> piezas = new Dictionary<string, string> { { "Weapon", "arma" }, { "Helmet", "casco" }, { "Body", "pecho" }, { "Gloves", "guantes" }, { "Boots", "botas" }, { "Amulet", "amuleto" }, { "Ring", "anillo" }, { "Belt", "cinturon" }, { "Flask", "frasco" }, { "Charm", "talisman" } };
        static UIElement Pieza(J i)
        {
            if (i.Nulo) return Ui.T("Vacío", 14, Ui.Suave); var no = i["unread"].L.Select(x => x.S).ToList(); var s = Ui.Pila(false, Ui.T(i["name"].S, 16, Ui.Rareza(i["rarity"].S), Ui.Titulo, true));
            if (i["base"].S != "" && !i["name"].S.Contains(i["base"].S)) s.Children.Add(Ui.T(i["base"].S, 13, Ui.Suave)); foreach (var m in i["mods"].L) { bool nl = no.Contains(m.S); var t = Ui.Parrafo(m.S + (nl ? " (PoB no lo calcula)" : ""), 13.5, nl ? Ui.Suave : Ui.Texto); s.Children.Add(t); }
            var rf = i["reflects"]; if (!rf.Nulo) { s.Children.Add(Ui.T("Copia de " + rf["name"].S + ":", 13, Ui.Meta).M(0, 4, 0, 0)); foreach (var m in rf["mods"].L) s.Children.Add(Ui.Parrafo(m.S, 13.5, Ui.Texto)); } return s;
        }
        UIElement Equipo()
        {
            var s = new StackPanel(); if (e.Foto["notes"].L.Count > 0) s.Children.Add(Ui.Caja(Ui.Pila(false, Ui.T("Avisos de lectura", 15, Ui.Malo, null, true), Ui.Parrafo(string.Join("\n", e.Foto["notes"].L.Select(x => x.S).ToArray()), 14, Ui.Texto).M(0, 4))).M(0, 0, 0, 12));
            s.Children.Add(Ui.Cols(190, -1, 24, -1).Mas(Ui.T("Tu personaje", 14, Ui.Texto, null, true).En(1), Ui.T("Meta", 14, Ui.Meta, null, true).En(3)).M(14, 0, 14, 8));
            foreach (var g in e.Foto["gear"].L)
            {
                string k = piezas.Where(x => g["slot"].S.StartsWith(x.Key)).Select(x => x.Value).FirstOrDefault(); var fila = Ui.Cols(190, -1, 24, -1).Mas(Ui.Pila(true, k == null ? null : Ui.Icono("pieza_" + k, 52, Ui.Suave), Ui.T(g["label"].S, 14.5, Ui.Suave).M(k != null && Ui.Arte("pieza_" + k) != null ? 10 : 0)), Pieza(g["cur"]).En(1), Pieza(g["goal"]).En(3));
                foreach (FrameworkElement x in fila.Children) x.VerticalAlignment = VerticalAlignment.Top; s.Children.Add(Ui.Caja(fila).M(0, 0, 0, 7));
            }
            if (e.Foto["gear"].L.Count == 0) s.Children.Add(Ui.T("No hay equipo cargado", 16, Ui.Suave)); return Ui.Rodar(s.M(0, 0, 10));
        }
        UIElement Pasivas()
        {
            var t = e.Foto["tree"]; Func<string, Brush, J, StackPanel> col = (n, c, l) =>
            {
                var s = Ui.Pila(false, Ui.T(n + " (" + l.L.Count + ")", 17, c, Ui.Titulo, true).M(0, 0, 0, 8)); var menores = l.L.Where(x => x["type"].S == "Menor").ToList();
                foreach (var x in l.L.Where(x => x["type"].S != "Menor")) s.Children.Add(Ui.Caja(Ui.Pila(false, Ui.Cols(-1, 0).Mas(Ui.T(x["name"].S, 15, Ui.Texto, null, true), Ui.T(x["asc"].B ? "Ascendencia" : x["type"].S, 12.5, Ui.Suave).En(1)), Ui.Parrafo(string.Join("\n", x["stats"].L.Select(y => y.S).ToArray()), 13.5)), null, 10).M(0, 0, 0, 6));
                foreach (var g in menores.GroupBy(x => x["name"].S + ": " + string.Join(", ", x["stats"].L.Select(y => y.S).ToArray())).OrderByDescending(g => g.Count())) s.Children.Add(Ui.Parrafo((g.Count() > 1 ? g.Count() + " × " : "") + g.Key, 13.5).M(2, 2)); return s;
            };
            FrameworkElement cab = Ui.T("Tienes " + t["cur"].S + " pasivas y la meta " + t["goal"].S + ". Coinciden " + t["common"].S + ".", 15, Ui.Suave).M(0, 0, 0, 12);
            var vs = Ui.Pila(true); for (int q = 0; q < 3; q++) { int k = q; var bt = Ui.B(new[] { "Árbol", "Estadísticas sumadas", "Lista de diferencias" }[k], () => { vistaPasivas = k; Contenido(); }); if (k == vistaPasivas) { bt.Background = Ui.Meta; bt.Foreground = Ui.Oscuro; } vs.Children.Add(bt.M(0, 0, 8)); } 
            if (vistaPasivas == 0)
            {
                ArbolListo(); var pa = Arbol.Parent as Panel; if (pa != null) pa.Children.Remove(Arbol); Arbol.Refrescar();
                cab.VerticalAlignment = VerticalAlignment.Center; cab.Margin = new Thickness(14, 0, 0, 0); var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); return g.Mas(Ui.Pila(true, vs, cab).M(0, 0, 0, 9), Arbol.En(0, 1));
            }
            cab = Ui.Pila(false, vs.M(0, 0, 0, 12), cab); if (vistaPasivas == 1) return Ui.Rodar(Ui.Pila(false, cab, SumaPasivas()).M(0, 0, 10));
            return Ui.Rodar(Ui.Pila(false, cab, Ui.Cols(-1, 20, -1).Mas(col("Te faltan", Ui.Malo, t["missing"]), col("No están en la meta", Ui.Suave, t["extra"]).En(2))).M(0, 0, 10));
        }
        UIElement Gemas()
        {
            var s = new StackPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left }; Func<J, string, string> nv = (g, q) => g[q].Nulo ? "–" : "nivel " + g[q].S + (g[q + "Q"].D > 0 ? " (" + g[q + "Q"].S + "%)" : "");
            Func<string, string, string, string, Brush, Grid> fila = (n, a, b, c, col) => Ui.Cols(420, 130, 130, 170).Mas(Ui.T(n, 14.5, Ui.Texto), Ui.T(a, 15, Ui.Texto, Ui.Num).Derecha().En(1), Ui.T(b, 15, Ui.Meta, Ui.Num).Derecha().En(2), Ui.T(c, 13.5, col).Derecha().En(3));
            s.Children.Add(fila("", "Ahora", "Meta", "", Ui.Suave).M(14, 0, 14, 6));
            var ds = Extra("skills", "Calculando el daño de cada habilidad…"); if (ds == null) s.Children.Add(Ui.T(e.AvisoMalo ? e.Aviso : "Calculando el daño de cada habilidad…", 14, Ui.Meta).M(14, 0, 0, 8)); bool dosl = e.Foto["hasCur"].B && e.Foto["hasGoal"].B;
            foreach (var g in e.Foto["gems"].L)
            {
                var p = new StackPanel(); if (ds != null) foreach (var x in ds["list"].L.Where(x => x["group"].S == g["name"].S))
                {
                    bool hay = x["cur"]["hit"].D > 0 || x["goal"]["hit"].D > 0 || x["cur"]["dps"].D > 0 || x["goal"]["dps"].D > 0; var set = x[x["cur"].Nulo ? "goal" : "cur"]["set"].S; string nom = x["name"].S; if (!hay) continue;
                    foreach (string k in new[] { "dps", "hit" }) { double d = x["cur"][k].D - x["goal"][k].D; bool am = !x["cur"].Nulo && !x["goal"].Nulo && x["goal"][k].D > 0, pr = k == "dps"; p.Children.Add(Ui.Cols(420, 130, 130, 170).Mas(Ui.T(pr ? "DPS de " + nom + (set.StartsWith("Set") ? " (" + set.ToLower() + ")" : "") : "Daño promedio", pr ? 16 : 14, pr ? Ui.Texto : Ui.Suave, pr ? Ui.Titulo : null, pr), Ui.T(Danio(x["cur"], k), pr ? 20 : 15, Ui.Texto, Ui.Num, pr).Derecha().En(1), Ui.T(Danio(x["goal"], k), pr ? 20 : 15, Ui.Meta, Ui.Num, pr).Derecha().En(2), Ui.T(am ? Ui.F(d / x["goal"][k].D * 100, 0, "%", true) : "", pr ? 16 : 14, Ui.ColorDif(d, false), Ui.Num).Derecha().En(3)).M(0, pr ? 1 : 0, 0, pr ? 0 : 8)); }
                }
                foreach (var x in g["gems"].L) { bool falta = x["state"].S == "falta"; double d = x["goal"].D - x["cur"].D; string est = falta ? (e.Foto["hasCur"].B ? "Te falta" : "") : x["state"].S == "sobra" ? "No está en la meta" : d > 0 && !x["goal"].Nulo ? "Subir " + d + (d == 1 ? " nivel" : " niveles") : ""; var r = fila(x["name"].S, nv(x, "cur"), nv(x, "goal"), est, falta || d > 0 && !x["goal"].Nulo ? Ui.Malo : Ui.Suave); if (x["support"].B) ((TextBlock)r.Children[0]).Margin = new Thickness(18, 0, 0, 0); p.Children.Add(r.M(0, 3)); }
                s.Children.Add(Ui.Caja(p).M(0, 0, 0, 7));
            }
            if (e.Foto["gems"].L.Count == 0) s.Children.Add(Ui.T("No hay gemas cargadas", 16, Ui.Suave)); return Ui.Rodar(s.M(0, 0, 10));
        }
        // Un arma puede servir para varias habilidades: se muestra el daño de cada una en ese set
        static UIElement DanoConArma(J r)
        {
            if (r["skill"].Nulo) return null; var s = new StackPanel(); if (r["unused"].B) s.Children.Add(Ui.Parrafo("Hoy ninguna de tus habilidades usa este set. Así quedarían si lo usaran.", 13.5).M(0, 0, 0, 6)); else if (r["other"].B) s.Children.Add(Ui.Parrafo("La habilidad elegida arriba no usa este set. Los números son de " + r["skill"].S + ".", 13.5).M(0, 0, 0, 6));
            var l = r["skills"].L; if (l.Count == 0) return s.Children.Count > 0 ? s : null; s.Children.Add(Ui.Cols(-1, 75.6, 75.6, 75.6).Mas(Ui.T("DPS por habilidad", 14, Ui.Texto, null, true), Ui.T("Ahora", 13, Ui.Suave).Derecha().En(1), Ui.T("Con este", 13, Ui.Suave).Derecha().En(2), Ui.T("Cambio", 13, Ui.Suave).Derecha().En(3)));
            foreach (var x in l) { double a = x["cur"]["dps"].D, b = x["goal"]["dps"].D; if (a == 0 && b == 0) { a = x["cur"]["hit"].D; b = x["goal"]["hit"].D; } s.Children.Add(Ui.Cols(-1, 75.6, 75.6, 75.6).Mas(Ui.T(x["name"].S, 14, Ui.Suave), Ui.T(Ui.F(a, a < 100 ? 1 : 0), 14.5, Ui.Suave, Ui.Num).Derecha().En(1), Ui.T(Ui.F(b, b < 100 ? 1 : 0), 14.5, Ui.Texto, Ui.Num, true).Derecha().En(2), Ui.T(a > 0 ? Ui.F((b / a - 1) * 100, 0, "%", true) : "", 14.5, Ui.ColorDif(b - a, false), Ui.Num, true).Derecha().En(3)).M(0, 3)); }
            return s.M(0, 0, 0, 12);
        }
        UIElement ItemCopiado()
        {
            var b = Ui.B("Probar el ítem copiado", () => { var _ = e.Evaluar(Portapapeles()); }, true); var s = Ui.Pila(false, Ui.Pila(true, b, Ui.T("En el juego: cursor sobre el ítem, Ctrl+C, y después " + e.Config.TeclaItem + ". El juego tiene que estar en inglés.", 14, Ui.Suave).M(16)));
            if (e.ErrorItem != "") s.Children.Add(Ui.Parrafo(e.ErrorItem, 16, Ui.Malo).M(0, 16));
            if (e.Item != null)
            {
                var filas = new StackPanel(); if (e.Item["unusable"].B) filas.Children.Add(Ui.Parrafo("El juego dice que tu personaje no puede usar este ítem en este momento. Aquí ves cómo quedarías si pudieras.", 14, Ui.Malo).M(0, 0, 0, 10)); foreach (var r in e.Item["slots"].L.OrderByDescending(x => x["effect"]["dps"].D + x["effect"]["ehp"].D))
                    filas.Children.Add(Ui.Caja(Ui.Pila(false, Ui.T("En " + r["label"].S.ToLower() + (r["cur"].Nulo ? " (vacío)" : ", en lugar de " + r["cur"]["name"].S), 16, Ui.Texto, Ui.Titulo, true), Ui.T("Daño " + Ui.F(r["effect"]["dps"].N, 1, "%", true) + "    Aguante " + Ui.F(r["effect"]["ehp"].N, 1, "%", true) + "    Resistencia útil " + Ui.F(r["effect"]["res"].N, 0, "", true), 15, Ui.Meta, Ui.Num).M(0, 5, 0, 7), DanoConArma(r), Ui.Cambios(r, 40, 14))).M(0, 0, 0, 8));
                var it = Ui.Caja(Pieza(e.Item["item"])); it.VerticalAlignment = VerticalAlignment.Top; s.Children.Add(Ui.Cols(320, 16, -1).Mas(it, filas.En(2)).M(0, 14));
            }
            return Ui.Rodar(s.M(0, 0, 10));
        }

        // ---------------------------------------------------------------- lo que se calcula al abrir su pestaña
        J Extra(string accion, string mientras)
        {
            J x; if (e.Extras.TryGetValue(accion, out x)) return x; string t = Actual;
            if (!e.Ocupado && !e.AvisoMalo) Dispatcher.BeginInvoke(new Action(() => { if (Actual == t && !e.Extras.ContainsKey(accion)) { var _ = e.CalcularExtra(accion, mientras); } })); return null;
        }
        UIElement Espera(string mientras) { return Ui.T(e.AvisoMalo ? e.Aviso : mientras, 17, Ui.Suave, Ui.Titulo); }
        static string Danio(J x, string k) { return x.Nulo ? "–" : Ui.F(x[k].N, x[k].D >= 100 ? 0 : 1); }

        static UIElement Lados(UIElement a, UIElement b) { ((FrameworkElement)a).VerticalAlignment = VerticalAlignment.Top; if (b != null) ((FrameworkElement)b).VerticalAlignment = VerticalAlignment.Top; return b == null ? a : Ui.Cols(-1, 16, -1).Mas(a, b.En(2)); }
        UIElement SetsDeArmas()
        {
            var x = Extra("sets", "Probando cada set de armas…"); if (x == null) return Espera("Probando cada set de armas…");
            Func<J, bool, StackPanel> lado = (l, mio) =>
            {
                var s = Ui.Pila(false, Ui.T(mio ? "Tu personaje" : "Meta", 17, mio ? Ui.Texto : Ui.Meta, Ui.Titulo, true).M(0, 0, 0, 8));
                foreach (var t in l["sets"].L)
                {
                    var p = Ui.Pila(false, Ui.T("Set " + t["n"].S, 17, Ui.Texto, Ui.Titulo, true)); bool vacio = t["main"].Nulo && t["off"].Nulo;
                    if (vacio) p.Children.Add(Ui.T("Sin armas", 14, Ui.Suave).M(0, 4)); else p.Children.Add(Ui.Cols(-1, 14, -1).Mas(Arriba(Pieza(t["main"])), Arriba(Pieza(t["off"])).En(2)).M(0, 6));
                    p.Children.Add(Ui.Cols(-1, 90, 90).Mas(Ui.T("Habilidades que lo usan", 14, Ui.Texto, null, true), Ui.T("Daño", 12.5, Ui.Suave).Derecha().En(1), Ui.T("DPS", 12.5, Ui.Suave).Derecha().En(2)).M(0, 8, 0, 2));
                    if (t["skills"].L.Count == 0) p.Children.Add(Ui.T("Ninguna", 14, Ui.Suave));
                    foreach (var h in t["skills"].L) p.Children.Add(Ui.Cols(-1, 90, 90).Mas(Ui.Pila(true, Ui.T(h["name"].S, 14.5), Ui.T(h["only"].B ? "solo en este set" : "", 12.5, Ui.Meta).M(8)), Ui.T(h["hit"].D > 0 ? Danio(h, "hit") : "–", 14.5, Ui.Texto, Ui.Num).Derecha().En(1), Ui.T(h["dps"].D > 0 ? Danio(h, "dps") : "–", 14.5, Ui.Texto, Ui.Num, true).Derecha().En(2)).M(0, 2));
                    if (t["points"].D > 0) { p.Children.Add(Ui.T("Pasivas solo de este set: " + t["points"].S, 14, Ui.Texto, null, true).M(0, 10, 0, 2)); foreach (var y in t["stats"].L) p.Children.Add(Ui.Parrafo(TextoPasiva(y["key"].S, y["value"].B, y["sum"].D, y["count"].D), 13.5)); }
                    s.Children.Add(Ui.Caja(p).M(0, 0, 0, 8));
                }
                if (l["rows"].L.Count > 0)
                {
                    var p = Ui.Pila(false, Ui.T("Al pasar del set 1 al set 2", 17, Ui.Texto, Ui.Titulo, true), Ui.Parrafo(l["damage"].S != "" ? "El daño es el de " + l["damage"].S + "." : "Los dos sets usan habilidades distintas: el daño de cada una está arriba.", 13.5).M(0, 3, 0, 6));
                    p.Children.Add(Ui.Cols(-1, 78, 78, 78).Mas(Ui.T("Set 1", 12.5, Ui.Suave).Derecha().En(1), Ui.T("Set 2", 12.5, Ui.Suave).Derecha().En(2), Ui.T("Cambio", 12.5, Ui.Suave).Derecha().En(3)));
                    p.Children.Add(Ui.Cambios(l, 60, 14)); s.Children.Add(Ui.Caja(p));
                }
                else s.Children.Add(Ui.Parrafo("Cambiar de set no mueve ningún número.", 14)); return s;
            };
            var v = Ui.Pila(false); if (e.Foto["hasCur"].B && e.Config.Origen == "cuenta" && !e.Ejemplo) v.Children.Add(Ui.Parrafo("PoB asigna cada habilidad a un set según el arma que necesita. Si en el juego elegiste otra cosa en una habilidad que sirve en los dos, no lo ve.", 13.5).M(0, 0, 0, 10));
            var a = x["cur"].Nulo ? null : lado(x["cur"], true); var b = x["goal"].Nulo ? null : lado(x["goal"], false);
            v.Children.Add(a == null ? (UIElement)b : Lados(a, b)); return Ui.Rodar(v.M(0, 0, 10));
        }
        static FrameworkElement Arriba(UIElement x) { var y = (FrameworkElement)x; y.VerticalAlignment = VerticalAlignment.Top; return y; }

        UIElement Squire()
        {
            var x = Extra("squire", "Calculando al Squire…"); if (x == null) return Espera("Calculando al Squire…"); if (!x["has"].B) return Ui.T("Ni tu personaje ni la meta usan al Squire", 16, Ui.Suave);
            bool ha = x["inCur"].B, hb = x["inGoal"].B; var izq = Ui.Pila(false); var der = Ui.Pila(false);
            izq.Children.Add(Ui.Parrafo("En prueba: PoB todavía está terminando el cálculo del Squire. Toma estos números como una guía, sobre todo los de aguante.", 13.5, Ui.Meta).M(0, 0, 0, 10));
            if (ha && x["shared"].B) izq.Children.Add(Ui.Parrafo("No llegó el equipo de tu Squire, así que PoB lo calcula con el tuyo.", 14, Ui.Malo).M(0, 0, 0, 10));
            var res = Ui.Cols(-1, -1, -1, -1); int n = 0; foreach (var r in x["resist"].L) { var v = ha ? r["cur"] : r["goal"]; res.Children.Add(Ui.Pila(true, Ui.Icono("res_" + r["label"].S.ToLower(), 26, Ui.Elemento(r["id"].S)), Ui.Pila(false, Ui.T(r["label"].S, 12.5, Ui.Suave), Ui.Pila(true, Ui.T(Ui.TextoRes(v), 21, v["max"].D > v["val"].D ? Ui.Malo : Ui.Texto, Ui.Num, true), Ui.T(ha && hb ? "/ " + Ui.TextoRes(r["goal"]) : "", 14, Ui.Meta, Ui.Num).M(6, 4))).M(8)).En(n++)); }
            izq.Children.Add(Ui.Caja(res).M(0, 0, 0, 10));
            var h = Ui.Pila(false, Fila("Habilidades", "Ahora", "Meta", "Diferencia", "", Ui.Suave, true));
            foreach (var y in x["skills"].L) foreach (string k in new[] { "hit", "dps" })
            {
                bool dos = !y["cur"].Nulo && !y["goal"].Nulo; double d = y["cur"][k].D - y["goal"][k].D; string nom = y["name"].S + (k == "hit" ? ", daño" : ", DPS");
                h.Children.Add(Fila(nom, Danio(y["cur"], k), Danio(y["goal"], k), dos ? Ui.F(d, 0, "", true) : "", dos && y["goal"][k].D > 0 ? Ui.F(d / y["goal"][k].D * 100, 0, "%", true) : "", dos ? Ui.ColorDif(d, false) : Ui.Suave, false).M(7, 3, 7, 3));
            }
            izq.Children.Add(h.M(0, 0, 0, 14)); var st = Ui.Pila(false, Fila("Estadísticas", "Ahora", "Meta", "Diferencia", "", Ui.Suave, true));
            var arr = new[] { "Minion:AverageDamage", "Minion:Speed", "Minion:HitSpeed", "Minion:TotalDPS", "Minion:CombinedDPS" }; // ya están por habilidad, arriba
            foreach (var y in x["rows"].L.Where(q => !arr.Contains(q["stat"].S))) { bool dos = ha && hb; double d = y["cur"].D - y["goal"].D; int dec = y["dec"].I; string suf = y["suffix"].S; st.Children.Add(Fila(y["label"].S, ha ? Ui.F(y["cur"].N, dec, suf) : "–", hb ? Ui.F(y["goal"].N, dec, suf) : "–", dos ? Ui.F(d, dec, suf, true) : "", "", dos ? Ui.ColorDif(d, y["lower"].B) : Ui.Suave, false).M(7, 3, 7, 3)); }
            izq.Children.Add(st);
            string tit = "Equipo del Squire" + (ha && x["level"].D > 0 ? " (nivel " + x["level"].S + ")" : ""); der.Children.Add(Ui.T(tit, 17, Ui.Texto, Ui.Titulo, true).M(0, 0, 0, 8)); if (x["gear"].L.Count == 0) der.Children.Add(Ui.T("Sin equipo", 14, Ui.Suave).M(0, 0, 0, 10));
            foreach (var g in x["gear"].L) der.Children.Add(Ui.Caja(Ui.Pila(false, Ui.T(g["label"].S, 13, Ui.Suave), ha && hb ? (UIElement)Ui.Cols(-1, 14, -1).Mas(Arriba(Pieza(g["cur"])), Arriba(Pieza(g["goal"])).En(2)) : Pieza(ha ? g["cur"] : g["goal"])), null, 11).M(0, 0, 0, 6));
            foreach (bool mio in new[] { true, false }) { var gm = x[mio ? "gemsCur" : "gemsGoal"].L; if (gm.Count > 0) der.Children.Add(Ui.Pila(false, Ui.T(mio ? "Sus gemas" : "Sus gemas en la meta", 15, mio ? Ui.Texto : Ui.Meta, null, true).M(0, 8, 0, 2), Ui.Parrafo(string.Join(", ", gm.Select(y => y["name"].S + (y["level"].D > 0 ? " " + y["level"].S : "")).ToArray()), 14))); }
            return Ui.Rodar(Ui.Cols(-1, 18, -1).Mas(Arriba(izq), Arriba(der).En(2)).M(0, 0, 10));
        }

        // Las pasivas iguales vienen sumadas: el # marca dónde va el número
        static string TextoPasiva(string t, bool valor, double suma, double veces) { return valor ? t.Replace("+#", (suma >= 0 ? "+" : "") + Ui.F(suma, suma == Math.Floor(suma) ? 0 : 1)).Replace("#", Ui.F(suma, suma == Math.Floor(suma) ? 0 : 1)) : t + (veces > 1 ? " (" + veces + " veces)" : ""); }
        int vistaPasivas; public Arbol Arbol;
        UIElement SumaPasivas()
        {
            var s = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Left }; int set = -1; bool dos = e.Foto["hasCur"].B && e.Foto["hasGoal"].B; Func<J, bool, string, string> val = (v, num, suf) => v.Nulo ? "–" : num ? Ui.F(v.N, v.D == Math.Floor(v.D) ? 0 : 1, suf) : v.D > 1 ? v.S + " veces" : "Sí";
            foreach (var r in e.Foto["treeStats"].L)
            {
                if (r["set"].I != set) { set = r["set"].I; s.Children.Add(Ui.Cols(-1, 90, 90, 100).Mas(Ui.T(set == 0 ? "Siempre activas" : "Solo con el set " + set, 17, Ui.Texto, Ui.Titulo, true), Ui.T("Ahora", 13, Ui.Suave).Derecha().En(1), Ui.T("Meta", 13, Ui.Suave).Derecha().En(2), Ui.T("Diferencia", 13, Ui.Suave).Derecha().En(3)).M(0, s.Children.Count == 0 ? 0 : 18, 0, 6)); }
                string t = r["text"].S; bool num = r["value"].B; string suf = t.Contains("#%") ? "%" : ""; if (num) t = t.StartsWith("#%") || t.StartsWith("+#%") || t.StartsWith("-#%") ? t.Substring(t.IndexOf('%') + 1).Trim() : t.StartsWith("#") || t.StartsWith("+#") ? t.Substring(t.IndexOf('#') + 1).Trim() : t.Replace("#", "X"); if (t.StartsWith("to ")) t = t.Substring(3); if (t.Length > 0) t = char.ToUpper(t[0]) + t.Substring(1);
                double d = r["cur"].D - r["goal"].D; var tx = Ui.Parrafo(t, 14); s.Children.Add(Ui.Cols(-1, 90, 90, 100).Mas(tx, Ui.T(val(r["cur"], num, suf), 14.5, Ui.Texto, Ui.Num, true).Derecha().En(1), Ui.T(val(r["goal"], num, suf), 14.5, Ui.Meta, Ui.Num).Derecha().En(2), Ui.T(dos && num && d != 0 ? Ui.F(d, d == Math.Floor(d) ? 0 : 1, suf, true) : "", 14.5, Ui.Suave, Ui.Num).Derecha().En(3)).M(0, 3));
            }
            return s;
        }

        // ---------------------------------------------------------------- todos los valores
        public class Valor { public string N { get; set; } public string A { get; set; } public string M { get; set; } public string D { get; set; } }
        static readonly DataTemplate plantilla = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Grid Margin='6,3'><Grid.ColumnDefinitions><ColumnDefinition Width='420'/><ColumnDefinition Width='150'/><ColumnDefinition Width='150'/><ColumnDefinition Width='150'/></Grid.ColumnDefinitions><TextBlock Text='{Binding N}' FontSize='14' Foreground='#C5B5A8'/><TextBlock Grid.Column='1' Text='{Binding A}' FontFamily='Bahnschrift' FontSize='15' Foreground='#EFE6D8' HorizontalAlignment='Right'/><TextBlock Grid.Column='2' Text='{Binding M}' FontFamily='Bahnschrift' FontSize='15' Foreground='#6FD0BA' HorizontalAlignment='Right'/><TextBlock Grid.Column='3' Text='{Binding D}' FontFamily='Bahnschrift' FontSize='15' Foreground='#C5B5A8' HorizontalAlignment='Right'/></Grid></DataTemplate>");
        UIElement Todos()
        {
            bool dos = e.Foto["hasCur"].B && e.Foto["hasGoal"].B; Func<double?, string> n = v => v == null ? "–" : Ui.F(v, Math.Abs(v.Value) >= 100 || v.Value == Math.Floor(v.Value) ? 0 : 3);
            var filas = e.Foto["all"].L.Select(x => new Valor { N = x["k"].S, A = n(x["cur"].N), M = n(x["goal"].N), D = dos ? Ui.F(x["cur"].D - x["goal"].D, Math.Abs(x["cur"].D - x["goal"].D) >= 100 || (x["cur"].D - x["goal"].D) == Math.Floor(x["cur"].D - x["goal"].D) ? 0 : 3, "", true) : "" }).ToList();
            var l = new ListBox { ItemTemplate = plantilla, Background = Brushes.Transparent, BorderThickness = new Thickness(0), ItemsSource = filas }; ScrollViewer.SetHorizontalScrollBarVisibility(l, ScrollBarVisibility.Disabled);
            var q = new TextBox { Width = 300, FontSize = 14 }; System.Windows.Automation.AutomationProperties.SetName(q, "Buscar valor"); q.TextChanged += (s, a) => l.ItemsSource = filas.Where(x => x.N.IndexOf(q.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition());
            return g.Mas(Ui.Pila(true, Ui.T("Buscar", 14, Ui.Suave).M(0, 0, 10), q, Ui.T(filas.Count + " valores internos de PoB, con su nombre original", 14, Ui.Suave).M(16)), Ui.Cols(420, 150, 150, 150).Mas(Ui.T("Ahora", 13, Ui.Suave).Derecha().En(1), Ui.T("Meta", 13, Ui.Suave).Derecha().En(2), Ui.T("Diferencia", 13, Ui.Suave).Derecha().En(3)).M(12, 10, 0, 2).En(0, 1), l.En(0, 2));
        }

        // ---------------------------------------------------------------- cargar
        static string Archivo(string titulo, string filtro, string carpeta) { var d = new Microsoft.Win32.OpenFileDialog { Title = titulo, Filter = filtro }; if (Directory.Exists(carpeta)) d.InitialDirectory = carpeta; return d.ShowDialog() == true ? d.FileName : null; }
        bool cargaActual; // de qué lado de la pantalla va el aviso de error
        UIElement Cargar()
        {
            var a = Ui.Pila(false, Ui.T("Tu personaje", 21, Ui.Texto, Ui.Titulo, true)); var c = e.Config; bool ar = c.Origen == "archivo";
            a.Children.Add(Ui.T("Desde Path of Building 2", 16, Ui.Texto, null, true).M(0, 14, 0, 4));
            a.Children.Add(Ui.Parrafo("Importa el personaje en PoB 2, guárdalo y elige ese archivo una sola vez. Después, Actualizar lo vuelve a leer.", 14));
            a.Children.Add(Ui.Pila(true, Ui.B("Elegir archivo", async () => { string f = Archivo("Archivo de tu personaje", "Builds de PoB 2 (*.xml)|*.xml", Builds.CarpetaPob); if (f == null) return; c.ArchivoPob = f; c.Origen = "archivo"; c.Guardar(); await e.Actualizar(); Ir(e.AvisoMalo ? "Cargar" : "Estadísticas"); }), Ui.T(c.ArchivoPob == "" ? "" : Path.GetFileName(c.ArchivoPob) + (ar ? " (en uso)" : ""), 14, Ui.Meta).M(12)).M(0, 9, 0, 0));
            a.Children.Add(Ui.T("Con un código de PoB 2", 16, Ui.Texto, null, true).M(0, 24, 0, 4));
            a.Children.Add(Ui.Parrafo("Sirve el código que se copia en la página de un personaje en poe.ninja, o un enlace de los mismos sitios que la build a seguir. Para actualizarlo, pega uno nuevo.", 14));
            var ta = new TextBox { Height = 62, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 13, Text = actualTexto }; System.Windows.Automation.AutomationProperties.SetName(ta, "Código o enlace de tu personaje"); ta.TextChanged += (s, x) => actualTexto = ta.Text; a.Children.Add(ta.M(0, 8, 0, 0));
            a.Children.Add(Ui.Pila(true, Ui.B("Cargar personaje", async () => { cargaActual = true; await e.CargarPersonaje(actualTexto); if (!e.AvisoMalo) actualTexto = ""; Ir(e.AvisoMalo ? "Cargar" : "Estadísticas"); }), Ui.T(c.Origen == "codigo" ? "Código (en uso)" : "", 14, Ui.Meta).M(12)).M(0, 9, 0, 0));
            if (e.AvisoMalo && !e.Ocupado && cargaActual) a.Children.Add(Ui.Parrafo(e.Aviso, 14.5, Ui.Malo).M(0, 8));
            a.Children.Add(Ui.T("Desde tu cuenta de PoE 2", 16, Ui.Texto, null, true).M(0, 24, 0, 4));
            a.Children.Add(Ui.Parrafo("Actualizar trae el personaje directo de GGG, sin abrir PoB. Usa el permiso de Path of Building, que GGG no aprobó para esta app: hay un riesgo pequeño para la cuenta.", 14));
            if (!e.Cuenta.Conectada)
            {
                var ok = new CheckBox { Content = Ui.T("Entiendo el riesgo", 14), IsChecked = c.AceptoRiesgo }; var b = Ui.B(permiso != null ? "Cancelar" : "Conectar cuenta", () => { if (permiso != null) permiso.Cancel(); else Conectar(); }); b.IsEnabled = c.AceptoRiesgo && e.Listo;
                ok.Click += (s, x) => { c.AceptoRiesgo = ok.IsChecked == true; c.Guardar(); b.IsEnabled = c.AceptoRiesgo && e.Listo; }; a.Children.Add(ok.M(0, 11, 0, 9)); b.HorizontalAlignment = HorizontalAlignment.Left; a.Children.Add(b);
                a.Children.Add(Ui.Parrafo("Se abre la página oficial y la contraseña se escribe solo ahí. La app no la ve.", 13.5).M(0, 8));
            }
            else
            {
                var fila = Ui.Pila(true).M(0, 9);
                if (personajes != null) { var l = personajes.Select(x => x["name"].S + " (" + x["class"].S + " " + x["level"].S + ")").ToList(); if (l.Count == 0) fila.Children.Add(Ui.T("La cuenta no tiene personajes de PoE 2", 14, Ui.Malo).M(0, 0, 10)); else fila.Children.Add(((FrameworkElement)Lista("Personaje", l, c.Origen != "cuenta" ? -1 : personajes.FindIndex(x => x["name"].S == c.Personaje), async i => { c.Personaje = personajes[i]["name"].S; c.Origen = "cuenta"; c.Guardar(); if (e.Log != null) { e.Log.Seguir = c.Personaje; e.Log.Nivel = 0; } await e.Actualizar(); if (!e.AvisoMalo) Ir("Estadísticas"); }, 280)).M(0, 0, 10)); }
                else { if (c.Personaje != "") fila.Children.Add(Ui.T(c.Personaje + (c.Origen != "cuenta" ? "" : " (en uso)"), 14, Ui.Meta).M(0, 0, 12)); fila.Children.Add(Ui.B("Elegir personaje", Personajes)); }
                var des = Ui.B("Desconectar", () => { e.Cuenta.Olvidar(); personajes = null; c.Personaje = ""; if (c.Origen == "cuenta") c.Origen = "archivo"; c.Guardar(); Contenido(); }); des.VerticalAlignment = VerticalAlignment.Bottom; fila.Children.Add(des.M(10)); a.Children.Add(fila);
            }
            var m = Ui.Pila(false, Ui.T("Build a seguir", 21, Ui.Meta, Ui.Titulo, true), Ui.Parrafo("Pega un código de PoB 2 o un enlace de pobb.in, maxroll, poe.ninja, pob.codes, poe2db, pastebin o rentry.", 14).M(0, 14, 0, 8));
            var t = new TextBox { Height = 110, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 13, Text = metaTexto }; System.Windows.Automation.AutomationProperties.SetName(t, "Código o enlace de la build"); t.TextChanged += (s, x) => metaTexto = t.Text; m.Children.Add(t);
            Func<string, Task> cargar = async x => { cargaActual = false; await e.CargarMeta(x); if (!e.AvisoMalo) { metaTexto = ""; Ir(e.Foto["hasCur"].B ? "Estadísticas" : "Cargar"); } };
            m.Children.Add(Ui.Pila(true, Ui.B("Cargar build", async () => await cargar(metaTexto), true), Ui.B("Elegir archivo", async () => { string f = Archivo("Build a seguir", "Builds de PoB 2 (*.xml)|*.xml", Builds.CarpetaPob); if (f != null) await cargar(File.ReadAllText(f)); }).M(10)).M(0, 10));
            var mb = Ui.Pila(true); if (e.Foto != null && e.Foto["hasCur"].B && !e.Ejemplo) mb.Children.Add(Ui.B("Usar mi personaje de hoy", GuardarMeta).M(0, 0, 10)); if (e.HayMetaAnterior && !e.Ejemplo) mb.Children.Add(Ui.B("Volver a la meta anterior", async () => { await e.VolverMetaAnterior(); Contenido(); })); if (mb.Children.Count > 0) m.Children.Add(mb.M(0, 2, 0, 0));
            if (e.AvisoMalo && !e.Ocupado && !cargaActual) m.Children.Add(Ui.Parrafo(e.Aviso, 14.5, Ui.Malo).M(0, 8));
            m.Children.Add(Ui.T("¿Todavía no tienes nada para cargar?", 14, Ui.Suave).M(0, 26, 0, 8)); var ej = Ui.B("Ver un ejemplo", async () => { await e.VerEjemplo(); if (!e.AvisoMalo) Ir("Estadísticas"); }); ej.HorizontalAlignment = HorizontalAlignment.Left; ej.IsEnabled = e.Listo && !e.Ocupado; m.Children.Add(ej);
            return Ui.Cols(-1, 16, -1).Mas(Ui.Caja(a, null, 22), Ui.Caja(m, null, 22).En(2)).M(0, 0, 10);
        }
        async void Conectar()
        {
            permiso = new CancellationTokenSource(); var p = permiso; bool ok = false; Contenido();
            await e.Hacer("Esperando tu autorización en el navegador…", async () => { await e.Cuenta.Autorizar(u => Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }), p.Token); ok = true; return "Cuenta conectada"; });
            permiso = null; Contenido(); if (ok) Personajes();
        }
        async void Personajes() { await e.Hacer("Buscando tus personajes…", async () => { personajes = await e.Cuenta.Personajes(); return "Elige tu personaje"; }); Contenido(); }

        // ---------------------------------------------------------------- ajustes
        UIElement Ajustes()
        {
            var c = e.Config; var s = new StackPanel { MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left }; Action<string> tit = x => s.Children.Add(Ui.T(x, 18, Ui.Texto, Ui.Titulo, true).M(0, s.Children.Count == 0 ? 0 : 24, 0, 6));
            tit("Cálculo"); var g = new CheckBox { Content = Ui.T("Usar en los dos la configuración de la meta (jefe, cargas, condiciones)", 14), IsChecked = e.Foto == null || e.Foto["goalConfig"].B, IsEnabled = e.Listo && !e.Ocupado }; g.Click += (o, a) => { var _ = e.Elegir("config", g.IsChecked == true ? "1" : "0"); }; s.Children.Add(g);
            s.Children.Add(Ui.Parrafo("Así la diferencia sale de tu personaje y no de opciones distintas de PoB.", 13.5).M(0, 5));
            s.Children.Add(Ui.T("Penalización de resistencias por la campaña", 14).M(0, 10, 0, 4)); var pv = new[] { "", "0", "-10", "-20", "-30", "-40", "-50", "-60" }; var pc = new ComboBox { Width = 330, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = e.Listo && !e.Ocupado, ItemsSource = pv.Select(x => x == "" ? "La que indique PoB" : x == "-60" ? "-60% (campaña terminada)" : x + "%").ToList(), SelectedIndex = Math.Max(0, Array.IndexOf(pv, c.Penalizacion)) }; System.Windows.Automation.AutomationProperties.SetName(pc, "Penalización de resistencias"); pc.SelectionChanged += (o, a) => { var _ = e.Penalizar(pv[pc.SelectedIndex]); }; s.Children.Add(pc);
            s.Children.Add(Ui.Parrafo("Al importar de la cuenta, desde el nivel 65 la app usa -60%. Antes, PoB la estima por tus puntos de pasivas y puede errar: elige la tuya si no coincide.", 13.5).M(0, 5));
            tit("Teclas"); s.Children.Add(Ui.Parrafo("Haz clic en una casilla y presiona la combinación nueva.", 13.5).M(0, 0, 0, 4));
            Action<string, string, Action<string>> tecla = (n, v, al) =>
            {
                var t = new TextBox { Text = v, IsReadOnly = true, Width = 170, FontSize = 14 }; System.Windows.Automation.AutomationProperties.SetName(t, n);
                t.PreviewKeyDown += (o, k) => { var key = k.Key == Key.System ? k.SystemKey : k.Key; if (key == Key.Tab) return; k.Handled = true; if (key >= Key.LeftShift && key <= Key.RightAlt || key == Key.LWin || key == Key.RWin) return; var md = Keyboard.Modifiers; if (md == ModifierKeys.None && (key < Key.F1 || key > Key.F24)) return; string x = ((md & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((md & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((md & ModifierKeys.Shift) != 0 ? "Shift+" : "") + key; al(x); c.Guardar(); Teclas(); Contenido(); };
                s.Children.Add(Ui.Cols(300, 170).Mas(Ui.T(n, 14), t.En(1)).M(0, 4));
            };
            tecla("Mostrar u ocultar la ventana", c.TeclaVentana, x => c.TeclaVentana = x); tecla("Actualizar", c.TeclaActualizar, x => c.TeclaActualizar = x); tecla("Probar el ítem copiado", c.TeclaItem, x => c.TeclaItem = x); tecla("Mostrar u ocultar el mini overlay", c.TeclaMini, x => c.TeclaMini = x);
            if (fallaTeclas != "") s.Children.Add(Ui.Parrafo(fallaTeclas, 14, Ui.Malo).M(0, 6));
            tit("Registro del juego"); s.Children.Add(Ui.Parrafo(c.Log == "" ? "No encontré Client.txt. Está en la carpeta logs del juego. Sin él, solo se pierden los avisos de cuándo conviene actualizar." : c.Log, 14).M(0, 0, 0, 8));
            var lb = Ui.B("Elegir Client.txt", () => { string f = Archivo("Client.txt de PoE 2", "Client.txt|Client.txt|Texto (*.txt)|*.txt", ""); if (f == null) return; c.Log = f; c.Guardar(); e.AbrirLog(); Contenido(); }); lb.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(lb);
            s.Children.Add(Ui.Parrafo("La app lee de ese archivo la zona, el nivel y las pasivas. Ignora el chat y no envía nada.", 13.5).M(0, 8));
            tit("Versión de la app"); avisoVersion = Ui.T(e.AvisoVersion, 14, Ui.Suave); var bv = Ui.B("Buscar versión nueva", () => { var _ = e.BuscarVersion(true); });
            s.Children.Add(Ui.Pila(true, bv, avisoVersion.M(12))); var au = new CheckBox { Content = Ui.T("Buscar al abrir la app", 14), IsChecked = c.BuscarVersiones }; au.Click += (o, a) => { c.BuscarVersiones = au.IsChecked == true; c.Guardar(); }; s.Children.Add(au.M(0, 10, 0, 0));
            s.Children.Add(Ui.Parrafo("Tienes la " + e.Act.Actual + ". Buscar solo consulta GitHub y no envía datos tuyos. Nada se instala sin que lo pidas.", 13.5).M(0, 6));
            string prev = e.Act.Previa; if (prev != "") { var vb = Ui.B("Volver a la versión " + prev, () => { e.Act.Lanzar("--volver"); Close(); }); vb.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(vb.M(0, 4)); }
            tit("Si algo falla"); var db = Ui.B("Guardar diagnóstico", () => { var d = new Microsoft.Win32.SaveFileDialog { FileName = "diagnostico-overlay.txt", Filter = "Texto (*.txt)|*.txt" }; if (d.ShowDialog() != true) return; File.WriteAllText(d.FileName, e.Diagnostico(), System.Text.Encoding.UTF8); }); db.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(db);
            s.Children.Add(Ui.Parrafo("Incluye el equipo, las gemas y las pasivas que mandó GGG, sin el nombre de tu personaje. No incluye tu cuenta, el acceso ni el chat.", 13.5).M(0, 8));
            s.Children.Add(Ui.Parrafo("Hecho sin fines de lucro. No está afiliado a Grinding Gear Games ni avalado por esa empresa. Los cálculos son de Path of Building Community (licencia MIT).", 13).M(0, 26)); return Ui.Rodar(s.M(0, 0, 10));
        }
    }
}
