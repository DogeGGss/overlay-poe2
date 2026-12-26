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
[assembly: System.Reflection.AssemblyVersion("0.5.1.0")]

namespace OverlayPoE2
{
    public static class Programa
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 3 && (args[0] == "--instalar" || args[0] == "--volver")) { int pid; Environment.ExitCode = int.TryParse(args[1], out pid) ? Actualizador.Ayudante(args[0], pid, args[2]) : 1; return; }
            int c = Array.IndexOf(args, "--captura"); bool primera; var unica = new Mutex(true, "OverlayPoE2-unica", out primera);
            if (!primera && c < 0) { MessageBox.Show("La app ya está abierta. Búscala en la barra de tareas.", "Overlay PoE 2"); return; }
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                using (var s = typeof(Programa).Assembly.GetManifestResourceStream("estilo.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(s);
                app.DispatcherUnhandledException += (o, x) => { Registro.Error(x.Exception); x.Handled = true; if (c >= 0) { Console.Error.WriteLine(x.Exception); app.Shutdown(1); } else MessageBox.Show("Algo falló: " + x.Exception.Message + "\n\nEn Ajustes puedes guardar un diagnóstico.", "Overlay PoE 2"); };
                var corte = new Actualizador(Estado.Base); if (corte.Cortada && c < 0) { corte.Lanzar("--volver"); return; } // se apagó la PC a mitad de una actualización
                var e = new Estado(); var v = new Ventana(e); app.MainWindow = v;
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
            v.VerMini(true); v.Mini.Left = -5000; await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini.png")); v.Mini.VerItem = true; await e.Evaluar(File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "item.txt"))); await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini-item.png"));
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
            w.UpdateLayout(); var el = (FrameworkElement)w.Content; int an = (int)Math.Ceiling(el.ActualWidth), al = (int)Math.Ceiling(el.ActualHeight); var d = new DrawingVisual(); using (var c = d.RenderOpen()) { c.DrawRectangle(Ui.Fondo, null, new Rect(0, 0, an, al)); c.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, an, al)); }
            var r = new RenderTargetBitmap(an, al, 96, 96, PixelFormats.Pbgra32); r.Render(d); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var s = File.Create(f)) p.Save(s);
        }
    }
}
