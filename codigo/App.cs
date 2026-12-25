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
[assembly: System.Reflection.AssemblyVersion("0.4.0.0")]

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
                do await Task.Delay(500); while (e.Ocupado); Foto(v, Path.Combine(carpeta, ++n + "-" + new string(p.Where(char.IsLetter).ToArray()) + ".png"));
            }
            v.VerMini(true); v.Mini.Left = -5000; await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini.png")); v.Mini.VerItem = true; await e.Evaluar(File.ReadAllText(Path.Combine(Estado.Base, "ejemplos", "item.txt"))); await Task.Delay(300); Foto(v.Mini, Path.Combine(carpeta, "mini-item.png"));
        }
        static void Foto(Window w, string f)
        {
            w.UpdateLayout(); var el = (FrameworkElement)w.Content; int an = (int)Math.Ceiling(el.ActualWidth), al = (int)Math.Ceiling(el.ActualHeight); var d = new DrawingVisual(); using (var c = d.RenderOpen()) { c.DrawRectangle(Ui.Fondo, null, new Rect(0, 0, an, al)); c.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, an, al)); }
            var r = new RenderTargetBitmap(an, al, 96, 96, PixelFormats.Pbgra32); r.Render(d); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var s = File.Create(f)) p.Save(s);
        }
    }
}
