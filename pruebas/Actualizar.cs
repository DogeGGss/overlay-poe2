using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using OverlayPoE2;

/// <summary>Prueba el actualizador con carpetas chicas y un servidor simulado.</summary>
static class PruebasActualizar
{
    static int bien, mal, pedidos; static string raiz, modo = "ok"; static readonly Dictionary<string, byte[]> web = new Dictionary<string, byte[]>(); static List<string> vistos = new List<string>();
    static void V(string n, bool ok, string x = "") { if (ok) bien++; else mal++; Console.WriteLine((ok ? "ok    " : "FALLA ") + n + (x == "" ? "" : "  " + x)); }
    static string Err(Action a) { try { a(); return ""; } catch (AggregateException e) { var x = e.Flatten().InnerException; return x is AvisoException ? x.Message : "INESPERADO " + x; } catch (AvisoException e) { return e.Message; } catch (Exception e) { return "INESPERADO " + e; } }
    static byte[] B(string s) { return Encoding.UTF8.GetBytes(s); }
    static string H(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLower(); }
    static string Json(string v, Dictionary<string, string> f) { return new JavaScriptSerializer().Serialize(new { version = v, tag = "v" + v, notas = "prueba", archivos = f.Select(x => new { r = x.Key, h = H(B(x.Value)), t = B(x.Value).Length }).ToArray() }); }
    static void Publicar(string v, Dictionary<string, string> f) { web.Clear(); web["/main/version.json"] = B(Json(v, f)); foreach (var x in f) web["/v" + v + "/" + x.Key] = B(x.Value); }
    static Dictionary<string, string> D(params string[] p) { var d = new Dictionary<string, string>(); for (int i = 0; i < p.Length; i += 2) d[p[i]] = p[i + 1]; return d; }
    static string Carpeta(string n, Dictionary<string, string> f, string v) { string c = Path.Combine(raiz, n); foreach (var x in f) { string p = Path.Combine(c, x.Key); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, B(x.Value)); } File.WriteAllText(Path.Combine(c, "version.json"), Json(v, f)); return c; }
    static string Foto(string c) { return string.Join("|", Directory.GetFiles(c, "*", SearchOption.AllDirectories).Where(f => !f.Contains("\\.anterior\\") && !f.Contains("\\.nueva\\")).OrderBy(f => f, StringComparer.Ordinal).Select(f => f.Substring(c.Length) + "=" + File.ReadAllText(f)).ToArray()); }
    static string L(string c, string r) { string p = Path.Combine(c, r); return File.Exists(p) ? File.ReadAllText(p) : null; }

    static int Main(string[] a)
    {
        raiz = a[0]; if (Directory.Exists(raiz)) Directory.Delete(raiz, true); Directory.CreateDirectory(raiz); Environment.SetEnvironmentVariable("OVERLAY_DATOS", Path.Combine(raiz, "datos")); Environment.SetEnvironmentVariable("OVERLAY_ACTUALIZAR", "http://localhost:8377");
        var h = new HttpListener(); h.Prefixes.Add("http://localhost:8377/"); h.Start();
        new Thread(() => { while (true) { var c = h.GetContext(); string p = Uri.UnescapeDataString(c.Request.Url.AbsolutePath); lock (vistos) { vistos.Add(p); pedidos++; } byte[] b; if (!web.TryGetValue(p, out b) || modo == "corte" && p.EndsWith("dos.lua")) { c.Response.StatusCode = 404; b = B("no"); } else if (modo == "daño" && p.EndsWith("dos.lua")) b = B("basura"); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } }) { IsBackground = true }.Start();

        var v1 = D("OverlayPoE2.exe", "exe1", "motor/uno.lua", "1", "motor/con espacio ñ.lua", "x", "motor/viejo.lua", "v", "arte/fondo.png", "arte1");
        var v2 = D("OverlayPoE2.exe", "exe2", "motor/uno.lua", "1", "motor/con espacio ñ.lua", "y", "motor/sub/dos.lua", "2", "arte/fondo.png", "arte2", "arte/logo.png", "logo2");
        string c1 = Carpeta("app", v1, "0.2.0"); File.WriteAllText(Path.Combine(c1, "arte", "fondo.png"), "MI IMAGEN"); File.WriteAllText(Path.Combine(c1, "mio.txt"), "mio"); string antes = Foto(c1);
        var x1 = new Actualizador(c1); Publicar("0.2.0", v1); V("misma versión, nada que hacer", !x1.Buscar().Result && x1.Nueva == null); Publicar("0.1.9", v1); V("no baja a una versión vieja", !x1.Buscar().Result);
        Publicar("0.10.0", v2); V("0.10 es más nueva que 0.2", x1.Buscar().Result && x1.Nueva.version == "0.10.0");
        modo = "corte"; string er = Err(() => x1.Bajar(() => { }).Wait()); V("descarga cortada: avisa y no toca nada", er.StartsWith("Se cortó") && Foto(c1) == antes, er); V("sin descarga completa no se instala", Err(() => x1.Instalar()) != "" && Foto(c1) == antes);
        modo = "daño"; er = Err(() => x1.Bajar(() => { }).Wait()); V("archivo dañado: avisa y no toca nada", er.StartsWith("Un archivo llegó dañado") && Foto(c1) == antes, er);
        modo = "ok"; vistos.Clear(); er = Err(() => x1.Bajar(() => { }).Wait()); V("retoma sin bajar todo de nuevo", er == "" && vistos.Count == 1 && vistos[0].EndsWith("dos.lua"), er + string.Join(",", vistos.ToArray())); V("bajar no toca lo instalado", Foto(c1) == antes);
        er = Err(() => x1.Instalar()); V("instala", er == "" && L(c1, "OverlayPoE2.exe") == "exe2" && L(c1, "motor\\con espacio ñ.lua") == "y" && L(c1, "motor\\sub\\dos.lua") == "2" && L(c1, "motor\\viejo.lua") == null && x1.Actual == "0.10.0", er);
        V("no pisa tus imágenes y agrega las que faltan", L(c1, "arte\\fondo.png") == "MI IMAGEN" && L(c1, "arte\\logo.png") == "logo2"); V("no toca archivos ajenos", L(c1, "mio.txt") == "mio"); V("no deja restos", !Directory.Exists(Path.Combine(c1, ".nueva")) && !x1.Cortada);
        V("ofrece volver", x1.Previa == "0.2.0"); File.WriteAllText(Path.Combine(c1, "arte", "logo.png"), "MI LOGO"); x1.Volver(); V("volver deja todo como antes", Foto(c1).Replace("\\arte\\logo.png=MI LOGO|", "") == antes && x1.Previa == "" && L(c1, "arte\\logo.png") == "MI LOGO");

        // un archivo en uso a mitad de la instalación
        string c2 = Carpeta("trabado", v1, "0.2.0"); antes = Foto(c2); var x2 = new Actualizador(c2); x2.Buscar().Wait(); x2.Bajar(() => { }).Wait(); using (new FileStream(Path.Combine(c2, "OverlayPoE2.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) er = Err(() => x2.Instalar()); V("archivo en uso: vuelve todo atrás", er != "" && Foto(c2).Replace("\\arte\\logo.png=logo2|", "") == antes && !x2.Cortada, Foto(c2) + " <> " + antes);
        // apagón a mitad de camino: se simula dejando la marca y parte de los archivos cambiados
        string c3 = Carpeta("apagon", v1, "0.2.0"); antes = Foto(c3); var x3 = new Actualizador(c3); x3.Buscar().Wait(); x3.Bajar(() => { }).Wait(); x3.Instalar(); File.WriteAllText(Path.Combine(c3, ".anterior", "en-curso"), ""); File.Copy(Path.Combine(c3, ".anterior", "viejo", "motor", "viejo.lua"), Path.Combine(c3, "motor", "viejo.lua")); File.Delete(Path.Combine(c3, ".anterior", "viejo", "motor", "viejo.lua")); V("apagón detectado", x3.Cortada); x3.Volver(); V("apagón: se recupera", Foto(c3).Replace("\\arte\\logo.png=logo2|", "") == antes && !x3.Cortada);
        // listas maliciosas o rotas
        foreach (string r in new[] { "../fuera.txt", "a/../../b", "C:/x", "/x", "a\\b", "a//b", ".nueva/x", "a/b.", "", " a" }) V("ruta rechazada: " + r, !Actualizador.RutaSana(r)); foreach (string j in new[] { "", "{}", "<html>", "{\"version\":\"9\"}", Json("0.9.0", v2).Replace("motor/uno.lua", "../uno.lua"), Json("0.9.0", v2).Replace("v0.9.0", "main/../x") }) { string z = j; V("lista rota rechazada", Err(() => Actualizador.Leer(z)).StartsWith("La lista")); }
        web.Clear(); V("sin version.json avisa", Err(() => { x1.Buscar().Wait(); }).StartsWith("No se pudo buscar"));
        Environment.SetEnvironmentVariable("OVERLAY_ACTUALIZAR", "http://otro.sitio"); V("no acepta otro servidor", !new Actualizador(c1).Configurado); File.WriteAllText(Path.Combine(c1, "repositorio.txt"), "alguien/repo\r\n"); V("lee el repositorio", new Actualizador(c1).Configurado); File.WriteAllText(Path.Combine(c1, "repositorio.txt"), "http://malo/x"); V("repositorio inválido", !new Actualizador(c1).Configurado);
        Console.WriteLine("TOTAL " + bien + " bien, " + mal + " mal"); return mal;
    }
}
