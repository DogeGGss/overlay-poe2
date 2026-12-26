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
using Microsoft.Win32;

namespace OverlayPoE2
{
    /// <summary>Una build guardada con nombre, para cambiar entre leveling, mapas y final sin volver a pegar códigos.</summary>
    public class MetaGuardada { public string Nombre = "", Archivo = "", Etapa = ""; }

    public class Config
    {
        public string Origen = "archivo";       // "archivo" (PoB 2), "codigo" (pegado) o "cuenta" (GGG)
        public string ArchivoPob = "", Personaje = "", Log = "", MetaNombre = "";
        public bool AceptoRiesgo = false;
        public string TeclaVentana = "Ctrl+F6", TeclaActualizar = "Ctrl+F7", TeclaItem = "Ctrl+F8", TeclaMini = "Ctrl+F9";
        public string Penalizacion = "";
        public List<string> Cerradas = new List<string>();
        /// <summary>Etapa elegida de la meta en uso: número de árbol, equipo, gemas y configuración.</summary>
        public string Etapa = ""; public List<MetaGuardada> Metas = new List<MetaGuardada>(); public string MetaEnUso = ""; public bool VerStats = false;
        public double MiniX = 24, MiniY = 80, Opacidad = 0.94;
        public string UltimaActualizacion = "", VersionSaltada = ""; public bool BuscarVersiones = true;

        public static string Carpeta = Environment.GetEnvironmentVariable("OVERLAY_DATOS") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OverlayPoE2");
        public static string En(string archivo) { Directory.CreateDirectory(Carpeta); return Path.Combine(Carpeta, archivo); }
        public static Config Leer() { try { return new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(En("config.json"))) ?? new Config(); } catch { return new Config(); } }
        public void Guardar() { try { File.WriteAllText(En("config.json"), new JavaScriptSerializer().Serialize(this)); } catch (Exception e) { Registro.Error(e); } }
    }

    public static class Registro
    {
        static readonly object candado = new object();
        public static void Error(Exception e)
        {
            var m = e as MotorError;
            Linea(e.GetType().Name + ": " + e.Message + (m != null ? "\r\n" + m.Detalle : "\r\n" + e.StackTrace));
        }
        public static void Linea(string s) { lock (candado) try { string f = Config.En("errores.txt"); if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch { } }
    }

    public class AvisoException : Exception { public AvisoException(string m) : base(m) { } }

    /// <summary>Descarga el personaje desde la API oficial de GGG. Solo consulta cuando el jugador aprieta el botón.</summary>
    public class CuentaGGG
    {
        public static int EsperaMinima = 60; // segundos entre actualizaciones
        const string Cliente = "pob";       // permiso de Path of Building: zona gris, se avisa antes de usarlo
        const string Agente = "OverlayPoE2/0.1 (uso personal, no oficial)";
        readonly string web, api, archivo;
        string acceso, renovacion; DateTime vence;
        public DateTime BloqueadoHasta = DateTime.MinValue;

        public CuentaGGG(string web = "https://www.pathofexile.com", string api = "https://api.pathofexile.com", string archivo = null)
        {
            this.web = web; this.api = api; this.archivo = archivo ?? Config.En("acceso.bin");
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            try
            {
                var j = J.Parse(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(this.archivo), null, DataProtectionScope.CurrentUser)));
                acceso = j["a"].S; renovacion = j["r"].S; vence = new DateTime(long.Parse(j["v"].S), DateTimeKind.Utc);
            }
            catch { }
        }
        public bool Conectada { get { return !string.IsNullOrEmpty(renovacion); } }
        public void Olvidar() { acceso = renovacion = null; try { File.Delete(archivo); } catch { } }

        void Guardar(J t)
        {
            if (t["access_token"].S == "") throw new AvisoException("GGG no devolvió un acceso válido");
            acceso = t["access_token"].S; if (t["refresh_token"].S != "") renovacion = t["refresh_token"].S;
            vence = DateTime.UtcNow.AddSeconds(Math.Max(60, t["expires_in"].D) - 60);
            string s = new JavaScriptSerializer().Serialize(new Dictionary<string, string> { { "a", acceso }, { "r", renovacion }, { "v", vence.Ticks.ToString() } });
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            File.WriteAllBytes(archivo, ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
        }

        static string B64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        static byte[] Azar(int n) { var b = new byte[n]; using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b); return b; }

        /// <summary>Abre la web de GGG para autorizar y espera la respuesta en esta PC.</summary>
        public Task Autorizar(Action<string> abrir, CancellationToken cancelar)
        {
            return Task.Run(() =>
            {
                HttpListener oyente = null; int puerto = 0;
                foreach (int p in new[] { 49082, 49083, 49084 })
                    try { oyente = new HttpListener(); oyente.Prefixes.Add("http://localhost:" + p + "/"); oyente.Start(); puerto = p; break; } catch { oyente = null; }
                if (oyente == null) throw new AvisoException("Los puertos 49082 a 49084 están ocupados. Cierra Path of Building y prueba otra vez");
                using (oyente)
                {
                    string secreto = B64(Azar(32)), estado = B64(Azar(16)), vuelta = "http://localhost:" + puerto, alcance = "account:profile account:characters", reto;
                    using (var h = SHA256.Create()) reto = B64(h.ComputeHash(Encoding.ASCII.GetBytes(secreto)));
                    abrir(web + "/oauth/authorize?client_id=" + Cliente + "&response_type=code&scope=" + Uri.EscapeDataString(alcance) + "&state=" + estado + "&code_challenge=" + reto + "&code_challenge_method=S256&redirect_uri=" + Uri.EscapeDataString(vuelta));
                    DateTime fin = DateTime.UtcNow.AddMinutes(5);
                    while (true)
                    {
                        var espera = oyente.BeginGetContext(null, null);
                        while (!espera.AsyncWaitHandle.WaitOne(250))
                        {
                            if (cancelar.IsCancellationRequested) throw new AvisoException("Autorización cancelada");
                            if (DateTime.UtcNow > fin) throw new AvisoException("Se acabó el tiempo para autorizar. Prueba otra vez");
                        }
                        var c = oyente.EndGetContext(espera);
                        string codigo = c.Request.QueryString["code"], error = c.Request.QueryString["error"];
                        bool valido = c.Request.QueryString["state"] == estado;
                        bool listo = valido && !string.IsNullOrEmpty(codigo);
                        byte[] pagina = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Overlay PoE 2</title><body style='font:20px Segoe UI;background:#1b1114;color:#efe6d8;padding:60px'>" + (listo ? "Listo. Ya puedes cerrar esta pestaña y volver a la app." : "No se completó la autorización."));
                        c.Response.StatusCode = codigo == null && error == null ? 404 : 200; c.Response.ContentType = "text/html; charset=utf-8";
                        c.Response.OutputStream.Write(pagina, 0, pagina.Length); c.Response.Close();
                        if (valido && error != null) throw new AvisoException("No se dio la autorización");
                        if (!listo) continue;
                        Guardar(J.Parse(Enviar(web + "/oauth/token", "client_id=" + Cliente + "&grant_type=authorization_code&code=" + Uri.EscapeDataString(codigo) + "&redirect_uri=" + Uri.EscapeDataString(vuelta) + "&scope=" + Uri.EscapeDataString(alcance) + "&code_verifier=" + secreto, false)));
                        return;
                    }
                }
            });
        }

        void Renovar()
        {
            try { Guardar(J.Parse(Enviar(web + "/oauth/token", "client_id=" + Cliente + "&grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(renovacion), false))); }
            catch (WebException e) { var r = e.Response as HttpWebResponse; if (r != null && ((int)r.StatusCode == 400 || (int)r.StatusCode == 401)) { Olvidar(); throw new AvisoException("La autorización venció. Vuelve a conectar tu cuenta"); } throw; }
        }

        string Enviar(string url, string cuerpo, bool conAcceso)
        {
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = Agente; q.Timeout = 20000; q.ReadWriteTimeout = 20000; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; q.Accept = "application/json"; q.AllowAutoRedirect = false;
            if (conAcceso) q.Headers["Authorization"] = "Bearer " + acceso;
            if (cuerpo != null) { q.Method = "POST"; q.ContentType = "application/x-www-form-urlencoded"; var b = Encoding.UTF8.GetBytes(cuerpo); using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length); }
            try { using (var r = (HttpWebResponse)q.GetResponse()) { Limites(r); using (var l = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return l.ReadToEnd(); } }
            catch (WebException e) { var r = e.Response as HttpWebResponse; if (r != null) Limites(r); throw; }
        }

        // Respeta los límites que informa GGG en cada respuesta
        void Limites(HttpWebResponse r)
        {
            int espera; if (int.TryParse(r.Headers["Retry-After"], out espera)) Bloquear(espera);
            else if ((int)r.StatusCode == 429) Bloquear(300);
            foreach (string regla in (r.Headers["X-Rate-Limit-Rules"] ?? "").Split(','))
            {
                string n = regla.Trim(); if (n == "") continue;
                string[] max = (r.Headers["X-Rate-Limit-" + n] ?? "").Split(','), est = (r.Headers["X-Rate-Limit-" + n + "-State"] ?? "").Split(',');
                for (int i = 0; i < est.Length && i < max.Length; i++)
                {
                    string[] a = max[i].Split(':'), b = est[i].Split(':'); int usados, tope, periodo, activo;
                    if (a.Length < 3 || b.Length < 3 || !int.TryParse(b[0], out usados) || !int.TryParse(a[0], out tope) || !int.TryParse(a[1], out periodo) || !int.TryParse(b[2], out activo)) continue;
                    if (activo > 0) Bloquear(activo); else if (usados >= tope) Bloquear(periodo);
                }
            }
        }
        void Bloquear(int s) { var h = DateTime.UtcNow.AddSeconds(s); if (h > BloqueadoHasta) BloqueadoHasta = h; }

        string Pedir(string ruta)
        {
            if (!Conectada) throw new AvisoException("Primero conecta tu cuenta");
            if (DateTime.UtcNow < BloqueadoHasta) throw new AvisoException("GGG pidió esperar. Prueba en " + Math.Ceiling((BloqueadoHasta - DateTime.UtcNow).TotalSeconds) + " s");
            if (DateTime.UtcNow >= vence) Renovar();
            for (int i = 0; ; i++)
                try { return Enviar(api + ruta, null, true); }
                catch (WebException e)
                {
                    var r = e.Response as HttpWebResponse; int c = r == null ? 0 : (int)r.StatusCode;
                    if (c == 401 && i == 0) { Renovar(); continue; }
                    if (c == 0) throw new AvisoException("No hay conexión con GGG");
                    if (c == 401 || c == 403) throw new AvisoException("GGG rechazó el acceso (" + c + "). Vuelve a conectar tu cuenta");
                    if (c == 404) throw new AvisoException("GGG no encontró ese personaje");
                    if (c == 429) throw new AvisoException("GGG pidió esperar. Prueba en " + Math.Ceiling((BloqueadoHasta - DateTime.UtcNow).TotalSeconds) + " s");
                    throw new AvisoException("GGG respondió con el error " + c + ". Prueba más tarde");
                }
        }
        public Task<List<J>> Personajes() { return Task.Run(() => J.Parse(Pedir("/character/poe2"))["characters"].L); }
        public Task<string> Personaje(string nombre) { return Task.Run(() => Pedir("/character/poe2/" + Uri.EscapeDataString(nombre))); }
    }

    /// <summary>Convierte un código, enlace o archivo en el XML de Path of Building 2.</summary>
    public static class Builds
    {
        public static string CarpetaPob { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Path of Building (PoE2)", "Builds"); } }
        static readonly string[][] sitios = {
            new[] { @"^https://pobb\.in/([\w-]+)", "https://pobb.in/pob/{0}" },
            new[] { @"^https://maxroll\.gg/poe2/pob/([\w-]+)", "https://maxroll.gg/poe2/api/pob/{0}" },
            new[] { @"^https://pob\.codes/b/([\w-]+)", "https://api.pob.codes/{0}/raw" },
            new[] { @"^https://poe\.ninja/poe2/pob/([\w-]+)", "https://poe.ninja/poe2/pob/raw/{0}" },
            new[] { @"^https://poe2db\.tw/pob/([\w-]+)", "https://poe2db.tw/pob/{0}/raw" },
            new[] { @"^https://pastebin\.com/(\w+)", "https://pastebin.com/raw/{0}" },
            new[] { @"^https://rentry\.co/(\w+)", "https://rentry.co/paste/{0}/raw" } };

        public static string Direccion(string enlace) { foreach (var s in sitios) { var m = Regex.Match(enlace, s[0]); if (m.Success) return string.Format(s[1], m.Groups[1].Value); } return null; }
        public static Task<string> Leer(string texto)
        {
            return Task.Run(() =>
            {
                texto = (texto ?? "").Trim();
                if (texto == "") throw new AvisoException("Pega un código o enlace de Path of Building 2");
                if (texto.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    string d = Direccion(texto.Replace("http://", "https://").Replace("https://www.", "https://"));
                    if (d == null) throw new AvisoException("No conozco ese sitio. Abre el enlace, copia el código de PoB y pégalo aquí");
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    try { using (var w = new WebClient { Encoding = Encoding.UTF8 }) { w.Headers["User-Agent"] = "OverlayPoE2/0.1"; texto = w.DownloadString(d).Trim(); } }
                    catch (WebException) { throw new AvisoException("No se pudo abrir el enlace. Copia el código de PoB y pégalo aquí"); }
                }
                return Decodificar(texto);
            });
        }
        public static string Decodificar(string texto)
        {
            if (texto.Contains("<PathOfBuilding2")) return texto;
            if (texto.Contains("<PathOfBuilding")) throw new AvisoException("Esta build es de PoE 1. Hace falta una de PoE 2");
            try
            {
                string b = Regex.Replace(texto, @"\s", "").Replace('-', '+').Replace('_', '/').TrimEnd('='); b += new string('=', (4 - b.Length % 4) % 4);
                string xml = Encoding.UTF8.GetString(Motor.Inflar(Convert.FromBase64String(b)));
                if (xml.Contains("<PathOfBuilding2")) return xml;
                if (xml.Contains("<PathOfBuilding")) throw new AvisoException("Esta build es de PoE 1. Hace falta una de PoE 2");
            }
            catch (FormatException) { } catch (InvalidDataException) { }
            throw new AvisoException("Eso no es un código válido de Path of Building 2");
        }
    }

    /// <summary>Lee Client.txt solo para saber zona, nivel y pasivas. Ignora el chat.</summary>
    public class LogJuego
    {
        public int Nivel, NivelZona, Pasivas; public string Zona = "", Nombre = "";
        public string Seguir = "";
        public event Action Cambio;
        readonly string ruta; long pos; Timer reloj; bool leyendo;
        static readonly Regex rNivel = new Regex(@"\] : (\S+) \(([^)]+)\) .*?(\d{1,3})\s*$"), rZona = new Regex("\\] Generating level (\\d+) area \"([^\"]+)\""), rPasiva = new Regex(@"\] Successfully (un)?allocated passive skill id: ([^,]+), name: (.+)$");

        public LogJuego(string ruta) { this.ruta = ruta; }
        public void Iniciar() { try { pos = Math.Max(0, new FileInfo(ruta).Length - 262144); Leer(); Pasivas = 0; } catch (Exception e) { Registro.Error(e); } reloj = new Timer(_ => { if (Leer() && Cambio != null) Cambio(); }, null, 2000, 2000); }
        public void Parar() { if (reloj != null) reloj.Dispose(); }
        public bool Linea(string l)
        {
            var m = rPasiva.Match(l); if (m.Success) { Pasivas++; return true; }
            m = rZona.Match(l); if (m.Success) { NivelZona = int.Parse(m.Groups[1].Value); Zona = m.Groups[2].Value; return true; }
            m = rNivel.Match(l);
            if (m.Success)
            {
                int n = int.Parse(m.Groups[3].Value);
                if (n < 1 || n > 100 || (Seguir != "" && !string.Equals(Seguir, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))) return false;
                Nombre = m.Groups[1].Value; Nivel = n; return true;
            }
            return false;
        }
        bool Leer()
        {
            if (leyendo) return false; leyendo = true; bool algo = false;
            try
            {
                using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Length < pos) pos = 0;
                    if (f.Length == pos) return false;
                    f.Position = pos; var b = new byte[Math.Min(f.Length - pos, 4194304)]; int n = f.Read(b, 0, b.Length);
                    int fin = Array.LastIndexOf(b, (byte)10, n - 1); if (fin < 0) return false; // espera a que la línea termine
                    pos += fin + 1;
                    foreach (string l in Encoding.UTF8.GetString(b, 0, fin).Split('\n')) algo |= Linea(l.TrimEnd('\r'));
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            finally { leyendo = false; }
            return algo;
        }

        public static string Buscar()
        {
            var bases = new List<string>();
            foreach (string n in new[] { "PathOfExile_x64Steam", "PathOfExileSteam", "PathOfExile_x64", "PathOfExile", "PathOfExile_x64EGS" })
                foreach (var p in Process.GetProcessesByName(n)) try { bases.Add(Path.GetDirectoryName(p.MainModule.FileName)); } catch { }
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam != null)
            {
                bases.Add(Path.Combine(steam, @"steamapps\common\Path of Exile 2"));
                try { foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(steam, @"steamapps\libraryfolders.vdf")), "\"path\"\\s+\"([^\"]+)\"")) bases.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), @"steamapps\common\Path of Exile 2")); } catch { }
            }
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
                foreach (string s in new[] { @"Program Files (x86)\Grinding Gear Games\Path of Exile 2", @"Program Files\Epic Games\PathOfExile2", @"Program Files\Epic Games\Path of Exile 2", @"SteamLibrary\steamapps\common\Path of Exile 2", @"Grinding Gear Games\Path of Exile 2", @"Games\Path of Exile 2" }) bases.Add(Path.Combine(d.RootDirectory.FullName, s));
            foreach (string b in bases) { string f = Path.Combine(b, "logs", "Client.txt"); if (b.IndexOf("Exile", StringComparison.OrdinalIgnoreCase) >= 0 && File.Exists(f) && (b.Contains("2") || File.Exists(f))) return Path.GetFullPath(f); }
            return "";
        }
        /// <summary>Líneas útiles para un diagnóstico, sin chat ni nombres.</summary>
        public static List<string> Utiles(string ruta, int max)
        {
            var r = new List<string>();
            try
            {
                using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    f.Position = Math.Max(0, f.Length - 1048576);
                    using (var l = new StreamReader(f, Encoding.UTF8)) { string s; while ((s = l.ReadLine()) != null) if (rNivel.IsMatch(s)) r.Add(rNivel.Replace(s, m => m.Value.Replace(m.Groups[1].Value, "PERSONAJE"))); else if (rZona.IsMatch(s) || rPasiva.IsMatch(s)) r.Add(s); }
                }
            }
            catch (Exception e) { r.Add("No se pudo leer: " + e.Message); }
            return r.Skip(Math.Max(0, r.Count - max)).ToList();
        }
    }
}
