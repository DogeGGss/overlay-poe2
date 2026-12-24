using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace OverlayPoE2
{
    /// <summary>
    /// Busca versiones nuevas en el repositorio público, baja solo lo que cambió y lo instala.
    /// La descarga va a ".nueva", se verifica entera y recién ahí se reemplaza. Lo viejo queda en ".anterior".
    /// Nunca pisa ni borra las imágenes de "arte": solo agrega las que falten.
    /// </summary>
    public class Actualizador
    {
        public class Archivo { public string r = "", h = ""; public long t; }
        public class Version_ { public string version = "", tag = "", notas = ""; public List<Archivo> archivos = new List<Archivo>(); }
        public class Plan { public string version = ""; public List<string> poner = new List<string>(), quitar = new List<string>(), nuevos = new List<string>(); }

        const string NUEVA = ".nueva", ANTERIOR = ".anterior", MARCA = "en-curso";
        readonly string dir, origen;
        public Version_ Nueva; public string Progreso = "", Problema = ""; public bool Bajando;

        public Actualizador(string carpeta)
        {
            dir = Path.GetFullPath(carpeta).TrimEnd('\\'); origen = "";
            string prueba = Environment.GetEnvironmentVariable("OVERLAY_ACTUALIZAR") ?? "";
            if (Regex.IsMatch(prueba, @"^http://localhost:\d+$")) { origen = prueba; return; } // solo para pruebas en esta PC
            try { string r = File.ReadAllText(Path.Combine(dir, "repositorio.txt")).Trim(); if (Regex.IsMatch(r, @"^[\w-]+/[\w.-]+$")) origen = "https://raw.githubusercontent.com/" + r; } catch (IOException) { }
        }
        public bool Configurado { get { return origen != ""; } }
        public string Actual { get { try { return Leer(File.ReadAllText(Path.Combine(dir, "version.json"))).version; } catch { return "0.0"; } } }
        public string Previa { get { try { string p = Path.Combine(dir, ANTERIOR); return File.Exists(Path.Combine(p, MARCA)) ? "" : Leer(File.ReadAllText(Path.Combine(p, "version.json"))).version; } catch { return ""; } } }

        // ---------------------------------------------------------------- lista de archivos
        public static Version_ Leer(string json)
        {
            Version_ v; try { v = new JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<Version_>(json); } catch (Exception) { v = null; }
            System.Version x;
            if (v == null || v.archivos == null || v.archivos.Count == 0 || !System.Version.TryParse(v.version, out x) || !Regex.IsMatch(v.tag ?? "", @"^v[\d.]+$")) throw new AvisoException("La lista de la versión nueva está dañada");
            foreach (var a in v.archivos) if (!RutaSana(a.r) || !Regex.IsMatch(a.h ?? "", "^[0-9a-f]{64}$") || a.t < 0 || a.t > 104857600) throw new AvisoException("La lista de la versión nueva está dañada");
            return v;
        }
        /// <summary>Solo rutas dentro de la carpeta de la app.</summary>
        public static bool RutaSana(string r)
        {
            return !string.IsNullOrEmpty(r) && r.Length < 200 && r.IndexOfAny(Path.GetInvalidPathChars()) < 0 && r.IndexOfAny(new[] { '\\', ':', '*', '?' }) < 0 && r.Split('/').All(p => p != "" && p.Trim() == p && !p.EndsWith(".") && p != NUEVA && p != ANTERIOR);
        }
        string En(string b, string r) { return Path.Combine(b == "" ? dir : Path.Combine(dir, b), r.Replace('/', '\\')); }
        static bool EsArte(string r) { return r.StartsWith("arte/", StringComparison.OrdinalIgnoreCase); }
        static string Huella(string f) { using (var s = File.OpenRead(f)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }

        string Url(string rama, string r) { return origen + "/" + rama + "/" + string.Join("/", r.Split('/').Select(Uri.EscapeDataString).ToArray()); }
        WebClient Cliente() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 8; var w = new Cli { Encoding = Encoding.UTF8 }; w.Headers["User-Agent"] = "OverlayPoE2"; return w; }
        class Cli : WebClient { protected override WebRequest GetWebRequest(Uri u) { var q = base.GetWebRequest(u); q.Timeout = 20000; var h = q as HttpWebRequest; if (h != null) h.ReadWriteTimeout = 20000; return q; } }

        /// <summary>Devuelve true si hay una versión más nueva.</summary>
        public Task<bool> Buscar()
        {
            return Task.Run(() =>
            {
                if (!Configurado) throw new AvisoException("Todavía no hay un lugar de donde bajar versiones");
                string s; try { using (var w = Cliente()) s = w.DownloadString(Url("main", "version.json")); } catch (WebException) { throw new AvisoException("No se pudo buscar versiones nuevas. Prueba más tarde"); }
                var v = Leer(s); System.Version actual; if (!System.Version.TryParse(Actual, out actual)) actual = new System.Version(0, 0);
                Nueva = System.Version.Parse(v.version) > actual ? v : null; return Nueva != null;
            });
        }

        /// <summary>Baja y verifica lo que cambió. No toca nada de lo instalado.</summary>
        public Task Bajar(Action avance)
        {
            var v = Nueva; Bajando = true; Problema = ""; Progreso = "Comparando archivos…";
            return Task.Run(() =>
            {
                try
                {
                    string stage = Path.Combine(dir, NUEVA);
                    try { Directory.CreateDirectory(stage); File.WriteAllText(Path.Combine(stage, "x"), ""); File.Delete(Path.Combine(stage, "x")); File.Delete(Path.Combine(stage, "plan.json")); }
                    catch (UnauthorizedAccessException) { throw new AvisoException("Windows no deja escribir en la carpeta de la app. Muévela a otro lugar, por ejemplo Documentos"); }
                    if (v.archivos.Max(a => En(ANTERIOR + "\\viejo", a.r).Length) > 250) throw new AvisoException("La app está en una carpeta con una ruta muy larga. Muévela a otro lugar, por ejemplo Documentos");
                    var plan = new Plan { version = v.version }; var bajar = new List<Archivo>();
                    foreach (var a in v.archivos)
                    {
                        string f = En("", a.r); bool hay = File.Exists(f); if (hay && (EsArte(a.r) || new FileInfo(f).Length == a.t && Huella(f) == a.h)) continue;
                        plan.poner.Add(a.r); if (!hay) plan.nuevos.Add(a.r); string n = En(NUEVA, a.r);
                        if (!File.Exists(n) || Huella(n) != a.h) bajar.Add(a); // retoma una descarga cortada
                    }
                    try { var queda = new HashSet<string>(v.archivos.Select(a => a.r), StringComparer.OrdinalIgnoreCase); foreach (var a in Leer(File.ReadAllText(Path.Combine(dir, "version.json"))).archivos) if (!queda.Contains(a.r) && !EsArte(a.r) && File.Exists(En("", a.r))) plan.quitar.Add(a.r); } catch (IOException) { } catch (AvisoException) { }
                    long total = Math.Max(1, bajar.Sum(a => a.t)), van = 0; int ultimo = -1;
                    try
                    {
                        Parallel.ForEach(bajar, new ParallelOptions { MaxDegreeOfParallelism = 6 }, a =>
                        {
                            string n = En(NUEVA, a.r); Directory.CreateDirectory(Path.GetDirectoryName(n));
                            for (int i = 1; ; i++)
                                try { using (var w = Cliente()) w.DownloadFile(Url(v.tag, a.r), n + ".parte"); if (Huella(n + ".parte") != a.h) throw new AvisoException("Un archivo llegó dañado. No se instaló nada, prueba otra vez"); break; }
                                catch (WebException) { if (i == 3) throw new AvisoException("Se cortó la descarga. No se instaló nada, prueba otra vez"); Thread.Sleep(400 * i); }
                            File.Delete(n); File.Move(n + ".parte", n);
                            int p = (int)(Interlocked.Add(ref van, a.t) * 100 / total); if (Interlocked.Exchange(ref ultimo, p) != p) { Progreso = "Descargando " + p + "%"; avance(); }
                        });
                    }
                    catch (AggregateException e) { throw e.Flatten().InnerExceptions.FirstOrDefault(x => x is AvisoException) ?? e.InnerException; }
                    File.WriteAllText(Path.Combine(stage, "version.json"), new JavaScriptSerializer { MaxJsonLength = 20000000 }.Serialize(v));
                    File.WriteAllText(Path.Combine(stage, "plan.json"), new JavaScriptSerializer().Serialize(plan)); // con esto queda lista para instalar
                    Progreso = "Instalando…";
                }
                finally { Bajando = false; }
            });
        }

        // ---------------------------------------------------------------- instalar, desde un proceso aparte
        /// <summary>Copia el programa a la carpeta temporal y lo deja esperando a que la app se cierre.</summary>
        public void Lanzar(string modo)
        {
            string yo = Path.Combine(dir, "OverlayPoE2.exe"), copia = Path.Combine(Path.GetTempPath(), "OverlayPoE2-actualizador-" + Process.GetCurrentProcess().Id + ".exe");
            foreach (string v in Directory.GetFiles(Path.GetTempPath(), "OverlayPoE2-actualizador-*.exe")) try { File.Delete(v); } catch { }
            File.Copy(yo, copia, true);
            Process.Start(new ProcessStartInfo(copia, modo + " " + Process.GetCurrentProcess().Id + " \"" + dir + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }
        static void Insistir(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException) || i >= 40) throw; Thread.Sleep(250); } } // el antivirus puede retener un archivo
        static void Mover(string de, string a) { Directory.CreateDirectory(Path.GetDirectoryName(a)); Insistir(() => { if (File.Exists(a)) File.Delete(a); File.Move(de, a); }); }
        void Borrar(string sub) { string p = Path.Combine(dir, sub); Insistir(() => { if (Directory.Exists(p)) Directory.Delete(p, true); }); }
        static Plan LeerPlan(string f) { var p = new JavaScriptSerializer().Deserialize<Plan>(File.ReadAllText(f)); if (p == null || p.poner.Concat(p.quitar).Concat(p.nuevos).Any(r => !RutaSana(r))) throw new AvisoException("La actualización está dañada"); return p; }

        public void Instalar()
        {
            string fp = Path.Combine(dir, NUEVA, "plan.json"); var p = LeerPlan(fp); foreach (string r in p.poner) if (!File.Exists(En(NUEVA, r))) throw new AvisoException("Falta un archivo de la actualización");
            Borrar(ANTERIOR); Directory.CreateDirectory(Path.Combine(dir, ANTERIOR)); File.WriteAllText(En(ANTERIOR, MARCA), ""); File.Copy(fp, En(ANTERIOR, "plan.json"));
            if (File.Exists(En("", "version.json"))) File.Copy(En("", "version.json"), En(ANTERIOR, "version.json"));
            try
            {
                foreach (string r in p.poner.OrderBy(r => r.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))) { if (File.Exists(En("", r))) Mover(En("", r), En(ANTERIOR, "viejo/" + r)); Mover(En(NUEVA, r), En("", r)); }
                foreach (string r in p.quitar) if (File.Exists(En("", r))) Mover(En("", r), En(ANTERIOR, "viejo/" + r));
                Mover(En(NUEVA, "version.json"), En("", "version.json")); File.Delete(En(ANTERIOR, MARCA));
            }
            catch { Volver(); throw; }
            try { Borrar(NUEVA); } catch (Exception e) { Registro.Error(e); }
        }
        /// <summary>Deja la app como estaba antes de la última actualización. Se puede repetir si se corta.</summary>
        public void Volver()
        {
            var p = LeerPlan(En(ANTERIOR, "plan.json")); File.WriteAllText(En(ANTERIOR, MARCA), "");
            foreach (string r in p.poner.Concat(p.quitar)) if (File.Exists(En(ANTERIOR, "viejo/" + r))) Mover(En(ANTERIOR, "viejo/" + r), En("", r)); else if (p.nuevos.Contains(r) && !EsArte(r)) { string f = En("", r); Insistir(() => File.Delete(f)); }
            if (File.Exists(En(ANTERIOR, "version.json"))) { string v = En("", "version.json"); Insistir(() => File.Copy(En(ANTERIOR, "version.json"), v, true)); }
            Borrar(ANTERIOR); Borrar(NUEVA);
        }
        public bool Cortada { get { return File.Exists(En(ANTERIOR, MARCA)); } }
        public string Arranque { get { return Path.Combine(Config.Carpeta, "arranque-ok"); } }

        /// <summary>Lo que hace el proceso aparte: espera, instala, abre la app y vuelve atrás si no arranca.</summary>
        public static int Ayudante(string modo, int pid, string carpeta)
        {
            var a = new Actualizador(carpeta); string exe = Path.Combine(a.dir, "OverlayPoE2.exe"), extra = "";
            if (!File.Exists(exe) && !a.Cortada) return 1;
            try { using (var p = Process.GetProcessById(pid)) if (!p.WaitForExit(30000)) return 1; } catch (ArgumentException) { }
            try { if (modo == "--instalar") { a.Instalar(); extra = "--recien-actualizada"; } else { string mala = a.Actual; a.Volver(); extra = "--volvio " + mala; } }
            catch (Exception e) { Registro.Error(e); extra = "--fallo-actualizar"; }
            Config.En(""); File.Delete(a.Arranque);
            var n = Process.Start(new ProcessStartInfo(exe, extra) { UseShellExecute = false, WorkingDirectory = a.dir });
            if (extra != "--recien-actualizada") return 0;
            for (int i = 0; i < 480 && !File.Exists(a.Arranque); i++) if (n.WaitForExit(250))
            {
                if (File.Exists(a.Arranque) || n.ExitCode == 0) return 0; // la cerró el jugador
                string mala = a.Actual; try { a.Volver(); } catch (Exception e) { Registro.Error(e); return 1; }
                Process.Start(new ProcessStartInfo(exe, "--volvio " + mala) { UseShellExecute = false, WorkingDirectory = a.dir }); return 0;
            }
            return 0;
        }
    }
}
