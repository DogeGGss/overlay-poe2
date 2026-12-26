using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OverlayPoE2;

/// <summary>Prueba conexión, log, códigos y guardado contra un servidor de GGG simulado en esta PC.</summary>
static class Pruebas
{
    static int bien, mal; static readonly List<string> pedidos = new List<string>(); static string modo = "ok", ultimoAcceso = "A1", desafio = ""; static int tokens;
    static void V(string n, bool ok, string x = "") { if (ok) bien++; else mal++; Console.WriteLine((ok ? "ok    " : "FALLA ") + n + (x == "" ? "" : "  " + x)); }
    static string Error(Func<Task> f) { try { f().Wait(); return ""; } catch (AggregateException e) { var x = e.InnerException; return x is AvisoException || x is MotorError ? x.Message : "INESPERADO " + x; } }
    static string Personaje;

    static void Servidor()
    {
        var h = new HttpListener(); h.Prefixes.Add("http://localhost:49555/"); h.Start();
        new Thread(() =>
        {
            while (true)
            {
                var c = h.GetContext(); string ruta = c.Request.Url.AbsolutePath, cuerpo = new StreamReader(c.Request.InputStream).ReadToEnd(), r = "{}"; int cod = 200;
                lock (pedidos) pedidos.Add(c.Request.HttpMethod + " " + ruta + "|" + c.Request.UserAgent + "|" + c.Request.Headers["Authorization"] + "|" + cuerpo);
                if (ruta == "/oauth/token")
                {
                    tokens++; var q = System.Web.HttpUtility.ParseQueryString(cuerpo); bool valido = q["client_id"] == "pob";
                    if (q["grant_type"] == "authorization_code") using (var s = System.Security.Cryptography.SHA256.Create()) valido &= q["code"] == "COD" && desafio == Convert.ToBase64String(s.ComputeHash(Encoding.ASCII.GetBytes(q["code_verifier"]))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                    else valido &= q["refresh_token"] == "R1" && modo != "vencido";
                    if (valido) { ultimoAcceso = "A" + (tokens + 1); r = "{\"access_token\":\"" + ultimoAcceso + "\",\"expires_in\":36000,\"refresh_token\":\"R1\",\"token_type\":\"bearer\"}"; } else { cod = 400; r = "{\"error\":\"invalid_grant\"}"; }
                }
                else if (c.Request.Headers["Authorization"] != "Bearer " + ultimoAcceso || modo == "401") cod = 401;
                else if (modo == "429") { cod = 429; c.Response.Headers["Retry-After"] = "120"; }
                else if (modo == "500") cod = 500;
                else if (modo == "html") r = "<html>mantenimiento</html>";
                else if (ruta == "/character/poe2") r = "{\"characters\":[{\"name\":\"Prueba\",\"class\":\"Invoker\",\"level\":62},{\"name\":\"Ñandú\",\"class\":\"Ranger\",\"level\":3}]}";
                else if (ruta == "/character/poe2/Prueba") { r = Personaje; if (modo == "tope") { c.Response.Headers["X-Rate-Limit-Rules"] = "Account"; c.Response.Headers["X-Rate-Limit-Account"] = "5:10:60,10:300:300"; c.Response.Headers["X-Rate-Limit-Account-State"] = "1:10:0,10:300:0"; } }
                else cod = 404;
                var b = Encoding.UTF8.GetBytes(r); c.Response.StatusCode = cod; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
            }
        }) { IsBackground = true }.Start();
    }
    // Hace de navegador: el jugador autoriza y GGG redirige a la app
    static void Navegador(string url, bool acepta, bool ataque)
    {
        var q = System.Web.HttpUtility.ParseQueryString(new Uri(url).Query); desafio = q["code_challenge"]; string v = q["redirect_uri"] + "/?";
        ThreadPool.QueueUserWorkItem(_ => { using (var w = new WebClient()) { try { w.DownloadString(q["redirect_uri"] + "/favicon.ico"); } catch { } if (ataque) try { w.DownloadString(v + "code=MALO&state=otro"); } catch { } try { w.DownloadString(v + (acepta ? "code=COD" : "error=access_denied") + "&state=" + q["state"]); } catch { } } });
    }

    // Texto con las claves ordenadas, para comparar respuestas
    static string Plano(J j) { var v = typeof(J).GetField("v", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(j); return Plano(v); }
    static bool sinOrden; static string Plano(object v) { var d = v as Dictionary<string, object>; if (d != null) return "{" + string.Join(",", d.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + ":" + Plano(x.Value)).ToArray()) + "}"; var l = v as object[]; if (l != null) return "[" + string.Join(",", (sinOrden ? l.Select(Plano).OrderBy(x => x, StringComparer.Ordinal) : l.Select(Plano)).ToArray()) + "]"; return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); }
    static string Difiere(string a, string b) { int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; return " en " + i + ": " + a.Substring(Math.Max(0, i - 80), Math.Min(160, a.Length - Math.Max(0, i - 80))) + " ||| " + b.Substring(Math.Max(0, i - 20), Math.Min(100, b.Length - Math.Max(0, i - 20))); }

    /// <summary>El motor en su proceso: se cierra, vuelve y queda igual. Va aparte para correr en paralelo con el resto.</summary>
    static int ProbarMotor(bool deCuenta, string datos, string bas, string xmlA, string xmlB)
    {
        Func<Estado> nuevo = () => new Estado(new CuentaGGG("http://localhost:1", "http://localhost:1", Path.Combine(datos, "acceso.bin"))); string pob = Path.Combine(datos, "mio.xml"); File.WriteAllText(pob, xmlA); File.WriteAllText(Path.Combine(datos, "meta.xml"), xmlB); File.WriteAllText(Path.Combine(datos, deCuenta ? "actual.json" : "actual.xml"), deCuenta ? Personaje : xmlA); new Config { ArchivoPob = pob }.Guardar();
        var e = nuevo(); e.Iniciar(false).Wait(); V("inicio con datos guardados", e.Listo && !e.AvisoMalo && e.Motor.Aperturas == 1, e.Aviso);
        // --- motor aparte: se cierra, vuelve y queda igual
        Func<J, string> txt = j => Plano(j); Func<string> arbol = () => { sinOrden = true; try { return Plano(e.Motor.Pedir("treeState").Result); } finally { sinOrden = false; } }; // PoB no lista las pasivas siempre en el mismo orden
        Func<string, string, J> pide = (ac, da) => e.Motor.Pedir(ac, da).Result; Func<bool> espera = () => { for (int i = 0; i < 100 && !e.Motor.Dormido; i++) Thread.Sleep(50); return e.Motor.Dormido; };
        foreach (var caso in new[] { "como quedó", "con otra habilidad", "con pasivas probadas", "sin la configuración de la meta" })
        {
            if (caso == "con otra habilidad") e.Elegir("skill", "Ice Strike").Wait(); if (caso == "sin la configuración de la meta") e.Elegir("config", "0").Wait();
            if (caso == "con pasivas probadas") { int quitar = pide("treeState", "")["cur"]["alloc"].L.Select(x => x.L[0].I).Where(x => x > 0).DefaultIfEmpty(0).Last(); e.ProbarArbol("treeClick", "{\"side\":\"cur\",\"id\":" + quitar + "}").Wait(); V("se probó una pasiva", quitar > 0 && !e.AvisoMalo, e.Aviso + " " + quitar); }
            string f1 = txt(pide("snapshot", "")), a1 = arbol(), i1 = txt(pide("item", File.ReadAllText(Path.Combine(bas, "ejemplos", "item.txt")))), d1 = txt(pide("detail", "FireResist")); int viejo = e.Motor.Proceso; e.Motor.Dormir(); bool se = espera(); bool muerto = false; try { using (var p = System.Diagnostics.Process.GetProcessById(viejo)) muerto = p.WaitForExit(3000); } catch (ArgumentException) { muerto = true; }
            var reloj = System.Diagnostics.Stopwatch.StartNew(); string f2 = txt(pide("snapshot", "")); long ms = reloj.ElapsedMilliseconds; string a2 = arbol(), i2 = txt(pide("item", File.ReadAllText(Path.Combine(bas, "ejemplos", "item.txt")))), d2 = txt(pide("detail", "FireResist"));
            V("motor cerrado y reabierto, " + caso + ": igual", se && muerto && f1 == f2 && a1 == a2 && i1 == i2 && d1 == d2, ms + " ms" + (f1 == f2 ? "" : " foto" + Difiere(f1, f2)) + (a1 == a2 ? "" : " árbol" + Difiere(a1, a2)) + (i1 == i2 ? "" : " ítem" + Difiere(i1, i2)) + (d1 == d2 ? "" : " detalle" + Difiere(d1, d2)));
        }
        e.ProbarArbol("treeReset", "").Wait(); e.Elegir("config", "1").Wait(); using (var p = System.Diagnostics.Process.GetProcessById(e.Motor.Proceso)) { p.Kill(); p.WaitForExit(); } e.Elegir("skill", "").Wait(); V("si el motor se corta, se recupera solo", !e.AvisoMalo && e.Foto["hasCur"].B && e.Foto["hasGoal"].B, e.Aviso);
        e.Motor.Dormir(); espera(); e.Actualizar().Wait(); V("actualizar con el motor cerrado", !e.AvisoMalo && e.Foto["cur"]["level"].I == 62, e.Aviso); e.Motor.Dormir(); espera(); string mal2 = Error(() => e.Motor.Pedir("currentChar", "{}")); V("un personaje roto con el motor cerrado no pierde el que estaba", mal2.StartsWith("GGG no devolvió") && pide("snapshot", "")["cur"]["level"].I == 62, mal2);
        Motor.Reposo = 1; pide("snapshot", ""); V("se cierra solo sin uso", espera()); Motor.Reposo = 120;
        // --- abrir con la última foto, sin motor
        e.Penalizar("-50").Wait(); string ff = txt(e.Foto); var e3 = nuevo(); e3.Iniciar(false).Wait(); V("al abrir muestra los últimos números sin abrir el motor", e3.Listo && !e3.AvisoMalo && e3.Motor.Aperturas == 0 && txt(e3.Foto) == ff, e3.Aviso + " " + e3.Motor.Aperturas); V("y al pedir algo, el motor carga lo mismo", txt(e3.Motor.Pedir("snapshot").Result) == ff && e3.Motor.Aperturas == 1); e3.Motor.Cerrar();
        var cf = Config.Leer(); cf.Penalizacion = "-30"; cf.Guardar(); var e4 = nuevo(); e4.Iniciar(false).Wait(); V("si algo cambió, vuelve a calcular", e4.Motor.Aperturas == 1 && e4.Foto["penalty"].D == -30, e4.Aviso); int ultimo = e4.Motor.Proceso; e4.Motor.Cerrar(); Thread.Sleep(500); bool queda = true; try { using (var p = System.Diagnostics.Process.GetProcessById(ultimo)) queda = !p.HasExited; } catch (ArgumentException) { queda = false; } V("al salir no queda el motor abierto", !queda);
        e.Motor.Cerrar(); foreach (var x in new[] { e3, e4 }) if (x.Log != null) x.Log.Parar();
        Console.WriteLine("TOTAL motor " + (deCuenta ? "(cuenta) " : "") +  + bien + " bien, " + mal + " mal"); return mal;
    }

    static int Main(string[] a)
    {
        Environment.SetEnvironmentVariable("OVERLAY_DATOS", a[0]); string datos = a[0]; if (Directory.Exists(datos)) foreach (var f in Directory.GetFiles(datos)) File.Delete(f);
        string bas = AppDomain.CurrentDomain.BaseDirectory; Personaje = File.ReadAllText(Path.Combine(bas, "pruebas", "personaje.json")); string xmlA = File.ReadAllText(Path.Combine(bas, "ejemplos", "actual.xml")), xmlB = File.ReadAllText(Path.Combine(bas, "ejemplos", "meta.xml"));
        if (a.Length > 1 && a[1].StartsWith("motor")) return ProbarMotor(a[1] == "motor-cuenta", datos, bas, xmlA, xmlB);
        Servidor(); const string web = "http://localhost:49555"; Func<CuentaGGG> cuenta = () => new CuentaGGG(web, web, Path.Combine(datos, "acceso.bin"));

        // --- cuenta
        var c = cuenta(); V("sin conectar no hace pedidos", Error(() => c.Personajes()).StartsWith("Primero conecta") && pedidos.Count == 0);
        V("rechazar el permiso avisa", Error(() => c.Autorizar(u => Navegador(u, false, false), CancellationToken.None)).StartsWith("No se dio") && !c.Conectada);
        var can = new CancellationTokenSource(300); V("cancelar la autorización", Error(() => c.Autorizar(u => { }, can.Token)).Contains("cancelada"));
        string er = Error(() => c.Autorizar(u => Navegador(u, true, true), CancellationToken.None)); V("autorizar, ignorando un código ajeno", er == "" && c.Conectada, er);
        V("lista de personajes", c.Personajes().Result.Count == 2); V("personaje", c.Personaje("Prueba").Result == Personaje); V("personaje con ñ inexistente", Error(() => c.Personaje("Ñandú")).Contains("no encontró"));
        V("se presenta con su nombre", pedidos.All(p => p.Contains("|OverlayPoE2/0.1"))); V("acceso guardado cifrado", !Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(datos, "acceso.bin"))).Contains("R1")); V("sigue conectada al reabrir", cuenta().Personajes().Result.Count == 2);
        ultimoAcceso = "OTRO"; V("renueva el acceso vencido sola", c.Personajes().Result.Count == 2);
        modo = "500"; V("error 500 avisa", Error(() => c.Personajes()).Contains("500")); modo = "ok"; V("servidor apagado avisa", Error(() => new CuentaGGG("http://localhost:49556", "http://localhost:49556", Path.Combine(datos, "acceso.bin")).Personajes()).Contains("No hay conexión"));
        modo = "tope"; c.Personaje("Prueba").Wait(); modo = "ok"; int antes = pedidos.Count; V("frena al llegar al tope de GGG", Error(() => c.Personajes()).Contains("pidió esperar") && pedidos.Count == antes);
        c = cuenta(); modo = "429"; V("429 avisa", Error(() => c.Personajes()).Contains("pidió esperar")); modo = "ok"; antes = pedidos.Count; V("tras un 429 no insiste", Error(() => c.Personajes()).Contains("pidió esperar") && pedidos.Count == antes);
        c = cuenta(); modo = "401"; antes = pedidos.Count; V("rechazo total avisa y no insiste", Error(() => c.Personajes()).Contains("Vuelve a conectar") && pedidos.Count - antes <= 3); modo = "vencido"; ultimoAcceso = "X"; V("permiso vencido pide reconectar", Error(() => c.Personajes()).Contains("venció") && !c.Conectada); modo = "ok";

        // --- builds
        string cod = Convert.ToBase64String(Motor.Comprimir(Encoding.UTF8.GetBytes(xmlB))).Replace('+', '-').Replace('/', '_');
        V("código PoB ida y vuelta", Builds.Decodificar(cod) == xmlB && Builds.Decodificar(cod.TrimEnd('=')) == xmlB); V("código cortado en líneas", Builds.Decodificar(cod.Insert(500, "\r\n")) == xmlB); V("XML directo", Builds.Decodificar(xmlB) == xmlB);
        foreach (string m in new[] { "", "hola", "AAAA", cod.Substring(0, 300), "https://ejemplo.com/x", Convert.ToBase64String(Motor.Comprimir(Encoding.UTF8.GetBytes("<PathOfBuilding>"))) }) { string x = Error(() => Builds.Leer(m)); V("build inválida avisa", x != "" && !x.StartsWith("INESPERADO"), x); }
        foreach (var p in new[] { "https://pobb.in/AbC-1_x|https://pobb.in/pob/AbC-1_x", "https://maxroll.gg/poe2/pob/abc12|https://maxroll.gg/poe2/api/pob/abc12", "https://poe.ninja/poe2/pob/1a2b|https://poe.ninja/poe2/pob/raw/1a2b", "https://pastebin.com/xYz9|https://pastebin.com/raw/xYz9" }) V("enlace " + p.Split('|')[0].Substring(8), Builds.Direccion(p.Split('|')[0]) == p.Split('|')[1]);

        // --- log
        string log = Path.Combine(datos, "Client.txt"), pre = "2026/12/24 21:00:00 123 abc [INFO Client 99] "; File.WriteAllText(log, pre + ": Prueba (Invoker) is now level 61\r\n" + pre + "@From Pepe: Pepe (Monk) is now level 99\r\n" + pre + "#Pepe: hola 88\r\n");
        var l = new LogJuego(log) { Seguir = "Prueba" }; int cambios = 0; l.Cambio += () => cambios++; l.Iniciar(); V("nivel desde el log", l.Nivel == 61, l.Nivel.ToString());
        using (var f = new FileStream(log, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { var b = Encoding.UTF8.GetBytes(pre + ": Prueba (Invoker) is now level 63\r\n" + pre + "[DEBUG] x\r\n2026/12/24 21:00:00 1 a [DEBUG Client 9] Generating level 65 area \"MapX\" with seed 1\r\n" + pre + "Successfully allocated passive skill id: a1, name: Fuerza\r\n" + pre + ": Otro (Monk) is now level 70\r\n" + pre + ": Prueba (Invoker) is now lev"); f.Write(b, 0, b.Length); f.Flush(); Thread.Sleep(2600); V("nivel, zona y pasiva mientras se juega", l.Nivel == 63 && l.NivelZona == 65 && l.Pasivas == 1 && cambios == 1, l.Nivel + " " + l.NivelZona + " " + l.Pasivas + " " + cambios); b = Encoding.UTF8.GetBytes("el 64\r\n"); f.Write(b, 0, b.Length); f.Flush(); }
        Thread.Sleep(2400); V("línea escrita a medias", l.Nivel == 64); V("log en español", l.Linea(pre + ": Prueba (Invocadora) ahora es de nivel 65") && l.Nivel == 65); File.WriteAllText(log, pre + ": Prueba (Invoker) is now level 66\r\n"); Thread.Sleep(2400); V("log reiniciado", l.Nivel == 66); l.Parar();
        File.WriteAllText(log, pre + "@From Pepe: mi clave es 1234\r\n" + pre + ": Prueba (Invoker) is now level 66\r\n"); string ut = string.Join("\n", LogJuego.Utiles(log, 9).ToArray()); V("diagnóstico sin chat ni nombre", !ut.Contains("Pepe") && !ut.Contains("Prueba") && ut.Contains("66"));

        // --- app completa, sin ventana
        foreach (var f in Directory.GetFiles(datos)) File.Delete(f); modo = "ok"; string pob = Path.Combine(datos, "mio.xml"); File.WriteAllText(pob, xmlA); File.WriteAllText(log, pre + ": Prueba (Invoker) is now level 64\r\n"); new Config { Log = log, ArchivoPob = pob }.Guardar();
        var e = new Estado(cuenta()); e.Iniciar(false).Wait(); V("primer inicio", e.Listo && e.Foto == null && !e.AvisoMalo, e.Aviso); if (!e.Listo) return 1;
        e.CargarMeta("hola").Wait(); V("meta mala avisa", e.AvisoMalo && e.Foto == null); e.VerEjemplo().Wait(); V("ejemplo", e.Ejemplo && e.Foto["hasCur"].B && !File.Exists(Path.Combine(datos, "meta.xml")), e.Aviso + " " + e.Ejemplo + " " + File.Exists(Path.Combine(datos, "meta.xml")));
        e.CargarMeta(cod).Wait(); V("la meta real reemplaza el ejemplo", !e.Ejemplo && e.Foto["hasGoal"].B && !e.Foto["hasCur"].B, e.Aviso); e.Actualizar().Wait(); V("actualizar desde PoB", e.Foto["cur"]["level"].I == 62 && !e.AvisoMalo, e.Aviso); V("avisa que conviene actualizar", e.Conviene.Contains("64"), e.Conviene);
        File.WriteAllText(pob, xmlA.Replace("level=\"62\"", "level=\"64\"")); e.Actualizar().Wait(); V("relee el archivo cambiado", e.Foto["cur"]["level"].I == 64 && e.Conviene == "", e.Conviene); File.WriteAllText(pob, "roto"); e.Actualizar().Wait(); V("archivo roto avisa y conserva los números", e.AvisoMalo && e.Foto["cur"]["level"].I == 64, e.Aviso);
        e.Cuenta.Autorizar(u => Navegador(u, true, false), CancellationToken.None).Wait(); e.Config.Origen = "cuenta"; e.Config.Personaje = "Prueba"; e.Actualizar().Wait(); V("actualizar desde la cuenta", !e.AvisoMalo && e.Foto["cur"]["level"].I == 62, e.Aviso); V("muestra la penalización estimada", e.Foto["penalty"].D == -20);
        antes = pedidos.Count; e.Actualizar().Wait(); V("espera mínima entre pedidos", e.AvisoMalo && pedidos.Count == antes, e.Aviso); e.Penalizar("-60").Wait(); V("corregir la penalización", e.Foto["penalty"].D == -60 && e.Foto["resist"].L[0]["cur"]["val"].D == -14);
        CuentaGGG.EsperaMinima = 0; modo = "html"; e.Actualizar().Wait(); V("GGG en mantenimiento avisa y conserva", e.AvisoMalo && !e.Aviso.StartsWith("Algo") && e.Foto["cur"]["level"].I == 62, e.Aviso); modo = "ok";
        e.Evaluar(File.ReadAllText(Path.Combine(bas, "ejemplos", "item.txt"))).Wait(); V("ítem copiado", e.Item != null && e.Item["slots"].L.Count == 2); e.Evaluar("nada").Wait(); V("texto que no es ítem", e.Item == null && e.ErrorItem != ""); e.CalcularMejoras().Wait(); V("mejoras", e.Mejoras["list"].L.Count > 10);
        string ma = File.ReadAllText(Path.Combine(datos, "meta.xml")); e.GuardarComoMeta().Wait(); V("guardar personaje como meta", !e.AvisoMalo && e.Foto["tree"]["missing"].L.Count == 0 && e.Foto["goal"]["level"].I == e.Foto["cur"]["level"].I && File.ReadAllText(Path.Combine(datos, "meta.xml")) != ma, e.Aviso);
        V("la meta anterior queda guardada", e.HayMetaAnterior && File.ReadAllText(Path.Combine(datos, "meta-anterior.xml")) == ma); e.VolverMetaAnterior().Wait(); V("volver a la meta anterior", !e.AvisoMalo && File.ReadAllText(Path.Combine(datos, "meta.xml")) == ma && e.HayMetaAnterior, e.Aviso);
        string codA = Convert.ToBase64String(Motor.Comprimir(Encoding.UTF8.GetBytes(xmlA))).Replace('+', '-').Replace('/', '_'); int nivel = e.Foto["cur"]["level"].I; string guardadoAntes = File.ReadAllText(Path.Combine(datos, "actual.json"));
        e.CargarPersonaje("hola").Wait(); V("código de personaje malo: avisa y conserva todo", e.AvisoMalo && e.Config.Origen == "cuenta" && e.Foto["cur"]["level"].I == nivel && File.ReadAllText(Path.Combine(datos, "actual.json")) == guardadoAntes, e.Aviso);
        e.CargarPersonaje("https://poe.ninja/poe2/profile/alguien/character/X").Wait(); V("enlace de perfil: explica qué pegar", e.AvisoMalo && e.Aviso.Contains("copia el código"), e.Aviso);
        antes = pedidos.Count; e.CargarPersonaje(" " + codA.Insert(400, "\r\n") + " ").Wait(); V("personaje desde un código", !e.AvisoMalo && e.Foto["cur"]["level"].I == 62 && e.Foto["hasGoal"].B && e.Config.Origen == "codigo" && pedidos.Count == antes, e.Aviso);
        V("el personaje del código queda guardado", File.ReadAllText(Path.Combine(datos, "actual.xml")) == xmlA && !File.Exists(Path.Combine(datos, "actual.json")) && new Estado(cuenta()).Config.Origen == "codigo");
        e.Actualizar().Wait(); V("actualizar con código pide uno nuevo", e.AvisoMalo && e.Aviso.Contains("pega uno nuevo") && e.Foto["hasCur"].B, e.Aviso);
        e.VerEjemplo().Wait(); e.CargarPersonaje(codA).Wait(); V("un código reemplaza al ejemplo y conserva la meta", !e.AvisoMalo && !e.Ejemplo && e.Foto["hasGoal"].B, e.Aviso);
        e.Config.Origen = "cuenta"; e.Config.Guardar(); CuentaGGG.EsperaMinima = 0; e.Actualizar().Wait(); V("volver a la cuenta después de un código", !e.AvisoMalo && File.Exists(Path.Combine(datos, "actual.json")), e.Aviso);
        string an = Estado.Anonimo("{\"id\":\"abc123\",\"name\":\"\\u00d1and\u00fa\",\"league\":\"Liga de Pepe\",\"equipment\":[{\"id\":\"zz9\",\"name\":\"Mist Coat\",\"explicitMods\":[\"+31% to Cold Resistance\"]}]}", "Ñandú"); V("diagnóstico anónimo", !an.Contains("abc123") && !an.Contains("zz9") && !an.Contains("Pepe") && !an.Contains("and\\u") && !an.Contains("and\u00fa") && an.Contains("PERSONAJE") && an.Contains("Mist Coat") && an.Contains("+31%"), an);
        string d = e.Diagnostico(); V("diagnóstico sin datos privados", !d.Contains("Prueba") && !d.Contains(ultimoAcceso + "\"") && !d.Contains("R1") && !d.Contains(Environment.UserName), "");
        var e2 = new Estado(cuenta()); V("ajustes guardados", e2.Config.Personaje == "Prueba" && e2.Config.Penalizacion == "-60");

        e.Motor.Cerrar();
        if (e.Log != null) e.Log.Parar(); Console.WriteLine("TOTAL " + bien + " bien, " + mal + " mal"); return mal;
    }
}
