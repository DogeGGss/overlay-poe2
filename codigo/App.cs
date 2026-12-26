using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("Overlay PoE 2")]
[assembly: System.Reflection.AssemblyVersion("0.7.0.0")]

namespace OverlayPoE2
{
    public static class Programa
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "--motor") { Environment.ExitCode = Motor.Atender(args[1], args[2], args[3]); return; }
            Abrir(args);
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // el proceso del motor no carga nada de la interfaz
        static void Abrir(string[] args)
        {
            if (args.Length == 3 && (args[0] == "--instalar" || args[0] == "--volver")) { int pid; Environment.ExitCode = int.TryParse(args[1], out pid) ? Actualizador.Ayudante(args[0], pid, args[2]) : 1; return; }
            int c = Array.IndexOf(args, "--captura"); bool primera; var unica = new Mutex(true, "OverlayPoE2-unica", out primera);
            var llamar = new EventWaitHandle(false, EventResetMode.AutoReset, "OverlayPoE2-mostrar"); if (!primera && c < 0) { llamar.Set(); return; } // ya está abierta: que se muestre
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                using (var s = typeof(Programa).Assembly.GetManifestResourceStream("estilo.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(s);
                app.DispatcherUnhandledException += (o, x) => { Registro.Error(x.Exception); x.Handled = true; if (c >= 0) { Console.Error.WriteLine(x.Exception); app.Shutdown(1); } else MessageBox.Show("Algo falló: " + x.Exception.Message + "\n\nEn Ajustes puedes guardar un diagnóstico.", "Overlay PoE 2"); };
                var corte = new Actualizador(Estado.Base); if (corte.Cortada && c < 0) { corte.Lanzar("--volver"); return; } // se apagó la PC a mitad de una actualización
                var e = new Estado(); var v = new Ventana(e); app.MainWindow = v;
                if (c < 0) ThreadPool.RegisterWaitForSingleObject(llamar, (o, t) => app.Dispatcher.BeginInvoke(new Action(v.Mostrar)), null, -1, false);
                if (c >= 0) { v.ShowActivated = false; v.WindowStartupLocation = WindowStartupLocation.Manual; v.Left = -5000; v.Top = 0; }
                v.Loaded += async (o, a) => { await e.Iniciar(c >= 0 && Array.IndexOf(args, "--datos") < 0); if (c < 0) await Novedades(e, args); if (c >= 0) { try { await Capturar(e, v, args[c + 1]); } catch (Exception x) { File.WriteAllText(Path.Combine(args[c + 1], "error.txt"), x.ToString()); } app.Shutdown(); } };
                app.Run(v);
            }
            catch (Exception x) { Registro.Error(x); Environment.ExitCode = 1; if (Array.IndexOf(args, "--recien-actualizada") < 0) MessageBox.Show("No se pudo abrir la app: " + x.Message, "Overlay PoE 2"); }
            GC.KeepAlive(unica);
        }

        static async Task Novedades(Estado e, string[] args)
        {
            string a = args.Length > 0 ? args[0] : "";
            if (a == "--recien-actualizada") { if (!e.Listo) { Environment.Exit(1); return; } File.WriteAllText(Config.En("arranque-ok"), ""); e.Aviso = "App actualizada a la " + e.Act.Actual; }
            if (a == "--volvio" && args.Length > 1) { e.Config.VersionSaltada = args[1]; e.Config.Guardar(); e.Aviso = "Volviste a la versión " + e.Act.Actual; }
            if (a == "--fallo-actualizar") { e.AvisoMalo = true; e.Aviso = "No se pudo actualizar. La app sigue en la " + e.Act.Actual; }
            e.Avisar(); if (a == "" || a == "--recien-actualizada") await e.BuscarVersion(false);
        }

        /// <summary>Modo de prueba: recorre la app con el ejemplo y guarda una imagen de cada pantalla.</summary>
        static async Task Capturar(Estado e, Ventana v, string carpeta)
        {
            Directory.CreateDirectory(carpeta); int n = 0;
            foreach (string p in Ventana.Pestanas)
            {
                v.Ir(p); if (p == "Ítem copiado") await e.Evaluar(File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "item.txt")));
                do await Task.Delay(500); while (e.Ocupado); if (p == "Pasivas") await FotosArbol(e, v, carpeta); Foto(v, Path.Combine(carpeta, ++n + "-" + new string(p.Where(char.IsLetter).ToArray()) + ".png"));
            }
            foreach (string st in new[] { "AverageDamage", "TotalDPS", "TotalEHP" }) { await e.Elegir("skill", "Ice Strike"); v.Ir("Estadísticas"); v.Elegir(st); var lim = DateTime.Now.AddSeconds(15); while (v.Midiendo && DateTime.Now < lim) await Task.Delay(50); await Task.Delay(100); Foto(v, Path.Combine(carpeta, "factores-" + st + ".png")); }
            double aw = v.Width; v.Width = 1700; await Task.Delay(300); Foto(v, Path.Combine(carpeta, "ancha.png")); e.Config.Cerradas = new System.Collections.Generic.List<string> { "Resistencias", "Aguante", "Cuenta de PoB" }; v.Elegir("Life"); await Task.Delay(2500); v.Width = aw; await Task.Delay(300); Foto(v, Path.Combine(carpeta, "cerradas.png")); e.Config.Cerradas.Clear(); e.Config.Guardar();
            File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\n" + Ui.Cuenta("71105.2 (average damage)") + "\n" + Ui.Cuenta("x 24.00 (number of hits)") + "\n" + Ui.Cuenta("= 1706525.2 (total burst damage)") + "\n" + Ui.Cuenta("+61 1.5x 0.0325 v1.2.3 (T1) 1234567") + "\n" + Ui.F(3460049.4, 1) + " " + Ui.F(945.64, 1) + " " + Ui.F(-2514350.2, 1, "", true) + " " + Ui.F(123456789) + "\n");
            string arma = Path.Combine(Estado.Base, "pruebas", "arma.txt"); if (File.Exists(arma)) { v.Ir("Ítem copiado"); await e.Evaluar(File.ReadAllText(arma)); await Task.Delay(200); Foto(v, Path.Combine(carpeta, "item-arma.png")); }
            await FotosNuevas(e, v, carpeta);
            v.VerMini(true); v.Mini.Left = -5000; await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini.png")); v.Mini.VerItem = true; await e.Evaluar(File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "item.txt"))); await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini-item.png"));
            // Modo juego: queda solo el mini, y al volver está todo como antes
            var l = new System.Collections.Generic.List<string>(); Action<string, bool> ver = (t, b) => l.Add((b ? "ok " : "FALLA ") + t); Func<Task> cerrado = async () => { for (int i = 0; i < 100 && !e.Motor.Dormido; i++) await Task.Delay(50); };
            v.Mini.VerItem = false; v.Ir("Equipo"); v.ModoJuego(); await cerrado(); await Task.Delay(300); ver("modo juego deja solo el mini", !v.IsVisible && v.Mini.IsVisible && v.EnJuego && v.Arbol == null && e.Motor.Dormido);
            int va = e.Version; await e.Evaluar(File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "item.txt"))); ver("en modo juego se prueba un ítem", e.Item != null && !e.AvisoMalo && !v.IsVisible); await e.Elegir("skill", "Ice Strike"); ver("en modo juego se calcula sin mostrar la ventana", e.Version > va && !v.IsVisible); Foto(v.Mini, Path.Combine(carpeta, "mini-juego.png"));
            v.Mostrar(); await Task.Delay(300); ver("volver del modo juego", v.IsVisible && !v.EnJuego && v.Actual == "Equipo"); Foto(v, Path.Combine(carpeta, "vuelta.png")); e.Motor.Dormir(); await cerrado(); v.Ir("Estadísticas"); await Task.Delay(300); ver("mirar los números no abre el motor", e.Motor.Dormido); Foto(v, Path.Combine(carpeta, "motor-cerrado.png"));
            v.Elegir("Life"); var fin = DateTime.Now.AddSeconds(20); while (v.Midiendo && DateTime.Now < fin) await Task.Delay(50); ver("elegir un número lo abre", !e.Motor.Dormido); v.Ir("Pasivas"); await v.Arbol.Carga; ver("el árbol vuelve a cargar", v.Arbol.L.Nodos.Count > 1000); v.Ir("Ajustes"); await Task.Delay(200); Foto(v, Path.Combine(carpeta, "ajustes.png")); File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\n" + string.Join("\n", l.ToArray()) + "\n");
        }
        static System.Collections.Generic.IEnumerable<FrameworkElement> Todos(DependencyObject d) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var h = VisualTreeHelper.GetChild(d, i); var f = h as FrameworkElement; if (f != null) yield return f; foreach (var x in Todos(h)) yield return x; } }
        /// <summary>Fichas al pasar el mouse, etapas de la build y metas guardadas.</summary>
        static async Task FotosNuevas(Estado e, Ventana v, string carpeta)
        {
            var l = new System.Collections.Generic.List<string>(); Action<string, bool> ver = (t, b) => l.Add((b ? "ok " : "FALLA ") + t);
            foreach (string p in new[] { "Equipo", "Gemas", "Mejoras" })
            {
                v.Ir(p); do await Task.Delay(200); while (e.Ocupado); v.UpdateLayout(); int n = 0, mal = 0; var caja = new System.Windows.Controls.WrapPanel { Width = 1500 };
                foreach (var x in Todos(v).Where(x => x.ToolTip is System.Windows.Controls.ToolTip).ToList()) { var tt = (System.Windows.Controls.ToolTip)x.ToolTip; tt.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.ToolTip.OpenedEvent)); for (int k = 0; k < 60 && !(tt.Content is System.Windows.Controls.StackPanel); k++) await Task.Delay(25); var c = tt.Content as System.Windows.Controls.StackPanel; n++; if (c == null) { mal++; continue; } tt.Content = null; if (n <= 7) caja.Children.Add(c.M(6, 6)); }
                ver("fichas de " + p + ": " + n + ", sin datos " + mal, n > 2 && mal == 0); caja.Measure(new Size(1500, 3000)); caja.Arrange(new Rect(caja.DesiredSize)); Guardar(caja, Math.Max(1, (int)caja.ActualWidth), Math.Max(1, (int)caja.ActualHeight), Path.Combine(carpeta, "fichas-" + p + ".png"));
            }
            e.Config.VerStats = true; v.Ir("Gemas"); v.Ir("Equipo"); await Task.Delay(150); Foto(v, Path.Combine(carpeta, "equipo-stats.png")); e.Config.VerStats = false; double aw = v.Width; v.Width = 1700; v.Ir("Gemas"); await Task.Delay(300); Foto(v, Path.Combine(carpeta, "gemas-ancha.png")); v.Width = aw;
            v.Ir("Pasivas"); foreach (string b in new[] { "Lista de diferencias", "Estadísticas sumadas", "Árbol" }) { var bt = Todos(v).OfType<System.Windows.Controls.Button>().First(x => x.Content as string == b); bt.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); await Task.Delay(700); if (b != "Árbol") Foto(v, Path.Combine(carpeta, "pasivas-" + b.Split(' ')[0] + ".png")); }
            if (e.Ejemplo || !Environment.GetCommandLineArgs().Contains("--datos")) { File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\n" + string.Join("\n", l.ToArray()) + "\n"); return; }
            string xml = File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "meta.xml")).Trim(), antes = File.ReadAllText(Config.En("meta.xml")), una = xml; string[] nom = { "Leveling", "Early Maps", "Late" };
            foreach (string tag in new[] { "Spec", "ItemSet", "SkillSet" }) { var m = System.Text.RegularExpressions.Regex.Match(xml, "<" + tag + "\\s[^>]*>.*?</" + tag + ">", System.Text.RegularExpressions.RegexOptions.Singleline); string todo = ""; for (int i = 0; i < 3; i++) todo += System.Text.RegularExpressions.Regex.Replace(m.Value, "^<" + tag + "\\s([^>]*)>", q => "<" + tag + " " + System.Text.RegularExpressions.Regex.Replace(q.Groups[1].Value, "\\b(id|title)=\"[^\"]*\"", "") + (tag == "Spec" ? "" : " id=\"" + (i + 1) + "\"") + " title=\"" + nom[i] + "\">"); xml = xml.Substring(0, m.Index) + todo + xml.Substring(m.Index + m.Length); }
            await e.CargarMeta(xml); v.Ir("Cargar"); await Task.Delay(200); ver("la build ofrece 3 etapas", e.Foto != null && e.TieneEtapas && e.Foto["loadouts"].L.Count == 3); await e.ElegirEtapa("loadout", "2"); ver("se recuerda la etapa", e.Config.Etapa == "2,2,2,1"); await e.GuardarMeta("Early"); await e.ElegirEtapa("loadout", "3"); ver("la meta guardada sigue la etapa elegida", e.Config.Metas.Count == 1 && e.Config.Metas[0].Etapa == "3,3,3,1");
            await e.CargarMeta(una); ver("una build de una etapa no pregunta", !e.TieneEtapas && e.Config.Etapa == "" && e.Config.MetaEnUso == ""); await e.GuardarMeta("Final"); await e.UsarMeta("Early"); ver("cambiar de meta guardada", !e.AvisoMalo && e.Foto["loadout"].I == 3 && e.Config.MetaEnUso == "Early"); v.Ir("Ajustes"); v.Ir("Cargar"); await Task.Delay(200); Foto(v, Path.Combine(carpeta, "etapas.png")); v.Width = 1080; await Task.Delay(300); Foto(v, Path.Combine(carpeta, "etapas-chica.png")); v.Width = aw;
            await e.UsarMeta("Final"); foreach (string x in new[] { "Early", "Final" }) { string f = Config.En(e.Config.Metas.First(y => y.Nombre == x).Archivo); e.BorrarMeta(x); ver("borrar " + x, !File.Exists(f)); } ver("queda la meta de antes", File.ReadAllText(Config.En("meta.xml")).Trim() == una); await e.CargarMeta(antes); File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\n" + string.Join("\n", l.ToArray()) + "\n");
        }
        static async Task FotosArbol(Estado e, Ventana v, string carpeta)
        {
            var a = v.Arbol; await a.Carga; await Task.Delay(200); Foto(v, Path.Combine(carpeta, "arbol-1.png")); a.Grande = true; v.Ir("Gemas"); v.Ir("Pasivas"); await a.Carga; v.UpdateLayout(); a.L.Encuadrar(); await Task.Delay(100); Foto(v, Path.Combine(carpeta, "arbol-2.png"));
            var reloj = System.Diagnostics.Stopwatch.StartNew(); a.L.Encuadrar(n => true); v.UpdateLayout(); long t1 = reloj.ElapsedMilliseconds; Foto(v, Path.Combine(carpeta, "arbol-todo.png")); reloj.Restart(); a.L.Ascendencia(); long t2 = reloj.ElapsedMilliseconds; await Task.Delay(100); Foto(v, Path.Combine(carpeta, "arbol-ascendencia.png"));
            reloj.Restart(); for (int i = 0; i < 60; i++) { a.L.Centro = new Point(a.L.Centro.X + 40, a.L.Centro.Y + 25); a.L.Mover(); } File.WriteAllText(Path.Combine(carpeta, "tiempos.txt"), "todo " + t1 + " ms, ascendencia " + t2 + " ms, 60 movimientos " + reloj.ElapsedMilliseconds + " ms, " + a.L.Nodos.Count + " pasivas");
            a.L.Encuadrar(); var m = a.L.Nodos.Values.Where(x => x.Tipo == "Notable" && x.Asc == null && a.L.Estado(x) == 0).OrderBy(x => (x.P - a.L.Centro).Length).First(); a.L.Centro = m.P; a.L.Z = 0.3; a.L.Mover(); a.Senalar(m); a.Ubicar(a.L.APantalla(m.P)); await Task.Delay(1800); a.Ubicar(a.L.APantalla(m.P)); Foto(v, Path.Combine(carpeta, "arbol-ficha.png"));
            var pm = a.L.APantalla(m.P); int antes = a.L.Mio.Puntos.Count; a.Bajar(pm); a.Soltar(pm); while (e.Ocupado) await Task.Delay(50); await a.Carga; var uso = new System.Collections.Generic.List<string>(); Action<string, bool> v2 = (t, b) => uso.Add((b ? "ok " : "FALLA ") + t); v2("clic asigna", a.L.Mio.Puntos.Count > antes && a.L.Mio.Puntos.ContainsKey(m.Id)); await Task.Delay(300); Foto(v, Path.Combine(carpeta, "arbol-prueba.png")); a.Bajar(pm); a.Soltar(pm); while (e.Ocupado) await Task.Delay(50); await a.Carga; v2("otro clic la quita", !a.L.Mio.Puntos.ContainsKey(m.Id)); await e.ProbarArbol("treeReset", ""); await a.Carga; v2("volver al real", a.L.Mio.Puntos.Count == antes);
            var pr = new Point(300, 200); var fijo = a.L.AlArbol(pr); a.Rueda(pr, true); v2("la rueda acerca hacia el cursor", (a.L.AlArbol(pr) - fijo).Length < 0.01 && a.L.Z > 0.3); a.Bajar(pr); a.Llevar(new Point(360, 230)); v2("arrastrar mueve el árbol", (a.L.AlArbol(new Point(360, 230)) - fijo).Length < 0.01); antes = a.L.Mio.Puntos.Count; a.Soltar(new Point(360, 230)); await a.Carga; v2("arrastrar no asigna", !e.Ocupado && a.L.Mio.Puntos.Count == antes);
            a.Buscador.Text = "maximum life"; v2("buscar", a.L.Hallados.Count > 5); a.L.Encuadrar(); a.Senalar(null); await Task.Delay(100); Foto(v, Path.Combine(carpeta, "arbol-buscar.png")); a.Buscador.Text = ""; v2("borrar la búsqueda", a.L.Hallados.Count == 0);
            a.IrA = m.Id; a.Refrescar(); await a.Carga; v2("ir a una pasiva desde la lista", a.L.Centro == m.P && a.L.Hallados.Count == 1 && a.L.Hallados[0] == m); a.L.Hallados.Clear();
            var jo = a.L.Nodos.Values.FirstOrDefault(x => a.L.Joya(x, a.L.Meta) != null && a.L.Joya(x, a.L.Meta)["radius"].D > 0); if (jo != null) { a.L.Centro = jo.P; a.L.Z = 0.2; a.L.Mover(); a.Llevar(a.L.APantalla(jo.P)); await Task.Delay(1500); a.Ubicar(a.L.APantalla(jo.P)); Foto(v, Path.Combine(carpeta, "arbol-joya.png")); } File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\n" + string.Join("\n", uso.ToArray()) + "\n"); a.Senalar(null); a.Grande = false; v.Ir("Gemas"); v.Ir("Pasivas"); await a.Carga; v.UpdateLayout(); a.L.Encuadrar();
        }
        static void Foto(Window w, string f)
        {
            w.UpdateLayout(); var el = (FrameworkElement)w.Content; Guardar(el, (int)Math.Ceiling(el.ActualWidth), (int)Math.Ceiling(el.ActualHeight), f);
        }
        static void Guardar(FrameworkElement el, int an, int al, string f)
        {
            var d = new DrawingVisual(); using (var c = d.RenderOpen()) { c.DrawRectangle(Ui.Fondo, null, new Rect(0, 0, an, al)); c.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, an, al)); }
            var r = new RenderTargetBitmap(an, al, 96, 96, PixelFormats.Pbgra32); r.Render(d); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var s = File.Create(f)) p.Save(s);
        }
    }
}
