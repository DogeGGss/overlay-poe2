using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OverlayPoE2
{
    /// <summary>Une el motor, los datos guardados y las acciones de la app. La interfaz solo lo consulta.</summary>
    public class Estado
    {
        public static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
        public readonly Config Config = Config.Leer();
        public readonly CuentaGGG Cuenta;
        public readonly Actualizador Act = new Actualizador(Base);
        public Motor Motor; public LogJuego Log;
        public J Foto, Mejoras, Item, ArbolEstado; public string Aviso = "", ErrorItem = "";
        public bool AvisoMalo, Ocupado, Listo, Ejemplo;
        public int Version;
        public readonly Dictionary<string, J> Extras = new Dictionary<string, J>();
        public event Action Cambio;
        DateTime ultima = DateTime.MinValue;

        public Estado(CuentaGGG cuenta = null) { Cuenta = cuenta ?? new CuentaGGG(); }
        public void Avisar() { if (Cambio != null) Cambio(); }

        // ---- versiones nuevas
        public string AvisoVersion = "";
        public async Task BuscarVersion(bool pedido)
        {
            if (Act.Bajando || !pedido && (!Act.Configurado || !Config.BuscarVersiones)) return;
            if (pedido) { AvisoVersion = "Buscando…"; Avisar(); }
            try { bool hay = await Act.Buscar(); if (hay && !pedido && Act.Nueva.version == Config.VersionSaltada) Act.Nueva = null; AvisoVersion = hay ? "" : "Tienes la última versión"; }
            catch (Exception x) { AvisoVersion = pedido ? x is AvisoException ? x.Message : "No se pudo buscar versiones nuevas" : ""; if (!(x is AvisoException)) Registro.Error(x); }
            Avisar();
        }
        /// <summary>Baja la versión nueva y deja al ayudante esperando. Devuelve true si la app se tiene que cerrar.</summary>
        public async Task<bool> ActualizarApp()
        {
            if (Act.Nueva == null || Act.Bajando) return false; var sc = SynchronizationContext.Current;
            try { var t = Act.Bajar(() => { if (sc != null) sc.Post(_ => Avisar(), null); }); Avisar(); await t; Act.Lanzar("--instalar"); return true; }
            catch (Exception x) { Act.Problema = x is AvisoException ? x.Message : "No se pudo actualizar. La app sigue igual"; if (!(x is AvisoException)) Registro.Error(x); Avisar(); return false; }
        }

        /// <summary>Corre una acción a la vez y muestra el error en la app, nunca en silencio.</summary>
        public async Task Hacer(string mientras, Func<Task<string>> accion)
        {
            if (Ocupado) return;
            Ocupado = true; Aviso = mientras; AvisoMalo = false; Avisar();
            try { Aviso = await accion() ?? ""; }
            catch (Exception e) { AvisoMalo = true; Aviso = e is AvisoException || e is MotorError ? e.Message : "Algo falló: " + e.Message; if (!(e is AvisoException)) Registro.Error(e); }
            GuardarFoto(); Ocupado = false; Avisar();
        }
        void Nueva(J foto) { Foto = foto; Mejoras = null; Extras.Clear(); ArbolEstado = null; Item = null; ErrorItem = ""; Version++; }

        public Task Iniciar(bool ejemplo)
        {
            return Hacer("Iniciando el motor de Path of Building…", async () =>
            {
                Motor = new Motor(Path.Combine(Base, "motor")); var sc = SynchronizationContext.Current;
                if (sc != null) Motor.Abriendo = () => { if (Listo) sc.Post(_ => { if (Ocupado) { Aviso = "Abriendo el motor de cálculo, tarda unos segundos…"; Avisar(); } }, null); };
                if (!ejemplo) { var guardada = FotoGuardada(); if (guardada != null) { Nueva(guardada); Listo = true; AbrirLog(); return Config.UltimaActualizacion; } }
                await Motor.Iniciar();
                Listo = true;
                if (ejemplo) return await CargarEjemplo();
                AbrirLog();
                string fallo = null;
                if (Config.Penalizacion != "") await Motor.Pedir("penalty", Config.Penalizacion);
                foreach (var p in new[] { new[] { "meta.xml", "goal" }, new[] { "actual.xml", "currentXml" }, new[] { "actual.json", "currentChar" } })
                    if (File.Exists(Config.En(p[0]))) try { Nueva(await Motor.Pedir(p[1], File.ReadAllText(Config.En(p[0])))); } catch (MotorError e) { Registro.Error(e); fallo = p[0] == "meta.xml" ? "No se pudo abrir la meta guardada" : "No se pudo abrir el personaje guardado"; }
                if (Config.Etapa != "" && Foto != null && Foto["hasGoal"].B) Nueva(await Motor.Pedir("stage", Config.Etapa));
                if (fallo != null) throw new AvisoException(fallo + ". Cárgala otra vez");
                return Foto == null ? "Carga tu personaje y la build a seguir" : Config.UltimaActualizacion;
            });
        }

        // ---- la última foto, para abrir sin encender el motor
        /// <summary>Identifica de qué sale la foto: versión de la app, del puente, y todo lo cargado. Si algo cambia, se vuelve a calcular.</summary>
        string Sello(string meta, string actual)
        {
            string puente = Path.Combine(Base, "motor", "puente.lua"); var t = string.Join("\n\n", new[] { Act.Actual, typeof(Estado).Assembly.GetName().Version.ToString(), File.ReadAllText(puente), Config.Penalizacion, Config.Etapa, meta ?? "-", actual ?? "-" });
            using (var h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(t)));
        }
        static string Texto(string archivo) { string f = Config.En(archivo); return File.Exists(f) ? File.ReadAllText(f) : null; }
        J FotoGuardada()
        {
            try
            {
                string f = Config.En("ultima-foto.json"), meta = Texto("meta.xml"), xml = Texto("actual.xml"), json = Texto("actual.json"); if (!File.Exists(f) || meta == null && xml == null && json == null || xml != null && json != null) return null;
                string s = File.ReadAllText(f); int i = s.IndexOf('\n'); if (i < 0 || s.Substring(0, i) != Sello(meta, xml ?? json)) return null; var foto = J.Parse(s.Substring(i + 1))["data"]; if (foto["hasCur"].B != (meta == null || xml != null || json != null) || foto["hasGoal"].B != (meta != null)) return null;
                var o = new List<string[]>(); if (Config.Penalizacion != "") o.Add(new[] { "penalty", Config.Penalizacion }); if (meta != null) o.Add(new[] { "goal", meta }); if (xml != null) o.Add(new[] { "currentXml", xml }); if (json != null) o.Add(new[] { "currentChar", json });
                if (meta != null && Config.Etapa != "") o.Add(new[] { "stage", Config.Etapa }); Motor.Recordar(o); return foto;
            }
            catch (Exception e) { Registro.Error(e); return null; }
        }
        void GuardarFoto()
        {
            string c = Motor == null ? "" : Motor.Cruda; if (c == "" || Foto == null) return; Motor.Cruda = "";
            try
            {
                string meta = Texto("meta.xml"), actual = Texto("actual.json") ?? Texto("actual.xml");
                if (!Ejemplo && Motor.Tiene(meta, actual)) File.WriteAllText(Config.En("ultima-foto.json"), Sello(meta, actual) + "\n" + c);
            }
            catch (Exception e) { Registro.Error(e); }
        }
        async Task<string> CargarEjemplo()
        {
            Nueva(await Motor.Pedir("goal", File.ReadAllText(Path.Combine(Base, "ejemplos", "meta.xml"))));
            Nueva(await Motor.Pedir("currentXml", File.ReadAllText(Path.Combine(Base, "ejemplos", "actual.xml"))));
            Ejemplo = true; return "Estás viendo un ejemplo";
        }
        public Task VerEjemplo() { return Hacer("Cargando el ejemplo…", CargarEjemplo); }

        // Un ejemplo no se mezcla con los datos reales
        async Task SalirDelEjemplo(string conservar)
        {
            if (!Ejemplo) return;
            string otro = conservar == "goal" ? (File.Exists(Config.En("actual.json")) ? "actual.json" : "actual.xml") : "meta.xml";
            if (File.Exists(Config.En(otro))) Nueva(await Motor.Pedir(otro == "meta.xml" ? "goal" : otro == "actual.json" ? "currentChar" : "currentXml", File.ReadAllText(Config.En(otro))));
            else Nueva(await Motor.Pedir(conservar == "goal" ? "clearCurrent" : "clearGoal"));
            Ejemplo = false;
        }

        public Task CargarMeta(string texto)
        {
            return Hacer("Leyendo la build…", async () =>
            {
                string xml = await Builds.Leer(texto);
                await Motor.Pedir("goal", xml);
                File.WriteAllText(Config.En("meta.xml"), xml); Config.Etapa = Config.MetaEnUso = ""; Config.Guardar();
                await SalirDelEjemplo("goal"); Nueva(await Motor.Pedir("snapshot"));
                return "Meta cargada";
            });
        }

        // ---- etapas de una build y metas guardadas
        public static readonly string[] Partes = { "tree", "items", "skills", "config" };
        public static string EtapaDe(J foto) { return string.Join(",", Partes.Select(p => Math.Max(1, foto["stages"][p]["sel"].I).ToString()).ToArray()); }
        /// <summary>¿La build trae algo para elegir?</summary>
        public bool TieneEtapas { get { return Foto != null && Partes.Take(3).Any(p => Foto["stages"][p]["list"].L.Count > 1); } }
        public Task ElegirEtapa(string accion, string valor)
        {
            return Hacer("Cambiando de etapa…", async () =>
            {
                Nueva(await Motor.Pedir(accion, valor)); if (Ejemplo) return "Estás viendo un ejemplo"; Config.Etapa = EtapaDe(Foto);
                var g = Config.Metas.FirstOrDefault(x => x.Nombre == Config.MetaEnUso); if (g != null) g.Etapa = Config.Etapa; Config.Guardar(); return Config.UltimaActualizacion;
            });
        }
        public Task GuardarMeta(string nombre)
        {
            return Hacer("Guardando la meta…", () =>
            {
                nombre = (nombre ?? "").Trim(); if (nombre == "") throw new AvisoException("Ponle un nombre a la meta para guardarla");
                if (Ejemplo || !File.Exists(Config.En("meta.xml"))) throw new AvisoException("Primero carga la build a seguir");
                var g = Config.Metas.FirstOrDefault(x => string.Equals(x.Nombre, nombre, StringComparison.CurrentCultureIgnoreCase)); if (g == null) Config.Metas.Add(g = new MetaGuardada { Archivo = "meta-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xml" });
                File.Copy(Config.En("meta.xml"), Config.En(g.Archivo), true); g.Nombre = nombre; g.Etapa = EtapaDe(Foto); Config.MetaEnUso = nombre; Config.Guardar(); return Task.FromResult("Meta guardada: " + nombre);
            });
        }
        public Task UsarMeta(string nombre)
        {
            return Hacer("Cambiando de meta…", async () =>
            {
                var g = Config.Metas.FirstOrDefault(x => x.Nombre == nombre); if (g == null) throw new AvisoException("Esa meta ya no está guardada"); if (!File.Exists(Config.En(g.Archivo))) throw new AvisoException("No se encontró el archivo de esa meta. Cárgala otra vez");
                string xml = File.ReadAllText(Config.En(g.Archivo)); await Motor.Pedir("goal", xml); if (g.Etapa != "") await Motor.Pedir("stage", g.Etapa);
                File.WriteAllText(Config.En("meta.xml"), xml); Config.Etapa = g.Etapa; Config.MetaEnUso = nombre; Config.Guardar(); await SalirDelEjemplo("goal"); Nueva(await Motor.Pedir("snapshot")); return "Meta en uso: " + nombre;
            });
        }
        public void BorrarMeta(string nombre) { var g = Config.Metas.FirstOrDefault(x => x.Nombre == nombre); if (g == null) return; Config.Metas.Remove(g); if (Config.MetaEnUso == nombre) Config.MetaEnUso = ""; Config.Guardar(); try { File.Delete(Config.En(g.Archivo)); } catch (Exception e) { Registro.Error(e); } }

        public int Espera { get { return Config.Origen == "cuenta" ? Math.Max(0, (int)Math.Ceiling(CuentaGGG.EsperaMinima - (DateTime.UtcNow - ultima).TotalSeconds)) : 0; } }
        public Task Actualizar()
        {
            return Hacer("Actualizando tu personaje…", async () =>
            {
                if (!Listo) throw new AvisoException("El motor todavía está iniciando");
                string dato, accion, guardado, otro;
                if (Config.Origen == "cuenta")
                {
                    if (!Cuenta.Conectada || Config.Personaje == "") throw new AvisoException("Conecta tu cuenta y elige un personaje en Cargar");
                    if (Espera > 0) throw new AvisoException("Espera " + Espera + " s para volver a actualizar");
                    ultima = DateTime.UtcNow;
                    dato = await Cuenta.Personaje(Config.Personaje); accion = "currentChar"; guardado = "actual.json"; otro = "actual.xml";
                }
                else if (Config.Origen == "codigo") throw new AvisoException("Este personaje vino de un código. Para actualizarlo, pega uno nuevo en Cargar");
                else
                {
                    if (Config.ArchivoPob == "") throw new AvisoException("Elige en Cargar el archivo de tu personaje");
                    if (!File.Exists(Config.ArchivoPob)) throw new AvisoException("Ya no existe el archivo " + Path.GetFileName(Config.ArchivoPob));
                    dato = File.ReadAllText(Config.ArchivoPob); accion = "currentXml"; guardado = "actual.xml"; otro = "actual.json";
                }
                return await PonerPersonaje(accion, dato, guardado, otro);
            });
        }
        async Task<string> PonerPersonaje(string accion, string dato, string guardado, string otro)
        {
            await Motor.Pedir(accion, dato);
            File.WriteAllText(Config.En(guardado), dato); File.Delete(Config.En(otro));
            await SalirDelEjemplo("cur"); Nueva(await Motor.Pedir("snapshot"));
            if (Log != null) Log.Pasivas = 0;
            Config.UltimaActualizacion = "Actualizado el " + DateTime.Now.ToString("d/M 'a las' HH:mm"); Config.Guardar();
            return Config.UltimaActualizacion;
        }
        /// <summary>El personaje sale de un código o enlace pegado, por ejemplo el que da poe.ninja. Si falla, queda el que estaba.</summary>
        public Task CargarPersonaje(string texto)
        {
            return Hacer("Leyendo el personaje…", async () =>
            {
                string xml = await Builds.Leer(texto), antes = Config.Origen; Config.Origen = "codigo";
                try { return await PonerPersonaje("currentXml", xml, "actual.xml", "actual.json"); } catch { Config.Origen = antes; throw; }
            });
        }

        public Task Elegir(string accion, string valor) { return Hacer("Calculando…", async () => { Nueva(await Motor.Pedir(accion, valor)); return Ejemplo ? "Estás viendo un ejemplo" : Config.UltimaActualizacion; }); }
        /// <summary>Prueba pasivas sobre el árbol cargado. No cambia nada en el juego ni en lo guardado.</summary>
        public Task ProbarArbol(string accion, string dato) { return Hacer("Calculando…", async () => { var r = await Motor.Pedir(accion, dato); Nueva(r["photo"]); ArbolEstado = r["state"]; if (!ArbolEstado["cur"]["trial"].Nulo || !ArbolEstado["goal"]["trial"].Nulo) return "Estás probando cambios en el árbol"; return Ejemplo ? "Estás viendo un ejemplo" : Config.UltimaActualizacion; }); }
        /// <summary>El personaje de hoy pasa a ser la meta. La anterior queda guardada para poder volver.</summary>
        public bool HayMetaAnterior { get { return File.Exists(Config.En("meta-anterior.xml")); } }
        public Task GuardarComoMeta()
        {
            return Hacer("Guardando tu personaje como meta…", async () =>
            {
                if (Foto == null || !Foto["hasCur"].B) throw new AvisoException("Primero carga tu personaje");
                if (Ejemplo) throw new AvisoException("Estás viendo el ejemplo. Carga tu personaje para guardarlo como meta");
                string xml = (await Motor.Pedir("saveAsGoal"))["xml"].S; await Motor.Pedir("goal", xml);
                if (File.Exists(Config.En("meta.xml"))) File.Copy(Config.En("meta.xml"), Config.En("meta-anterior.xml"), true);
                File.WriteAllText(Config.En("meta.xml"), xml); Config.Etapa = Config.MetaEnUso = ""; Config.Guardar(); Nueva(await Motor.Pedir("snapshot")); return "Tu personaje de hoy es ahora la meta";
            });
        }
        public Task VolverMetaAnterior()
        {
            return Hacer("Volviendo a la meta anterior…", async () =>
            {
                string xml = File.ReadAllText(Config.En("meta-anterior.xml")); await Motor.Pedir("goal", xml);
                string ahora = File.Exists(Config.En("meta.xml")) ? File.ReadAllText(Config.En("meta.xml")) : null; File.WriteAllText(Config.En("meta.xml"), xml);
                if (ahora != null) File.WriteAllText(Config.En("meta-anterior.xml"), ahora); else File.Delete(Config.En("meta-anterior.xml"));
                Config.Etapa = Config.MetaEnUso = ""; Config.Guardar(); Nueva(await Motor.Pedir("snapshot")); return "Volviste a la meta anterior";
            });
        }
        public Task Penalizar(string v) { Config.Penalizacion = v; Config.Guardar(); return Elegir("penalty", v); }
        public Task CalcularMejoras() { return Hacer("Probando cada cambio en tu personaje…", async () => { Mejoras = await Motor.Pedir("upgrades"); return Ejemplo ? "Estás viendo un ejemplo" : Config.UltimaActualizacion; }); }
        public Task CalcularExtra(string accion, string mientras) { return Hacer(mientras, async () => { Extras[accion] = await Motor.Pedir(accion); return Ejemplo ? "Estás viendo un ejemplo" : Config.UltimaActualizacion; }); }
        public Task Evaluar(string texto)
        {
            return Hacer("Probando el ítem…", async () =>
            {
                ErrorItem = ""; Item = null;
                try { if (Motor == null || !Listo) throw new AvisoException("El motor todavía está iniciando"); Item = await Motor.Pedir("item", texto ?? ""); }
                catch (MotorError e) { ErrorItem = e.Message; throw; }
                return "Ítem probado en tu personaje";
            });
        }

        public void AbrirLog()
        {
            if (Log != null) Log.Parar(); Log = null;
            if (Config.Log == "" || !File.Exists(Config.Log)) { Config.Log = LogJuego.Buscar(); Config.Guardar(); }
            if (Config.Log == "") return;
            Log = new LogJuego(Config.Log) { Seguir = Config.Personaje }; var sc = SynchronizationContext.Current;
            Log.Cambio += () => { if (sc != null) sc.Post(_ => Avisar(), null); };
            Log.Iniciar();
        }
        /// <summary>Motivo para actualizar, según lo que pasó en el juego.</summary>
        public string Conviene
        {
            get
            {
                if (Log == null || Foto == null || Ejemplo || !Foto["hasCur"].B) return "";
                int n = Foto["cur"]["level"].I;
                if (Log.Nivel > n && (Config.Personaje != "" || Log.Nivel <= n + 10)) return "Subiste a nivel " + Log.Nivel + ". Conviene actualizar";
                if (Log.Pasivas > 0) return "Cambiaste " + Log.Pasivas + (Log.Pasivas == 1 ? " pasiva" : " pasivas") + ". Conviene actualizar";
                return "";
            }
        }

        public static string Anonimo(string json, string personaje)
        {
            json = Regex.Replace(json, "\"(id|icon|socketedIcon|artFilename|account|league|note|forum_note)\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\"", m => "\"" + m.Groups[1].Value + "\":\"\"");
            // El nombre puede venir con acentos escapados (\u00f1)
            return Regex.Replace(json, "\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", m => { string n = m.Groups[1].Value; try { n = Regex.Unescape(n); } catch (ArgumentException) { } return personaje != "" && n == personaje ? "\"name\":\"PERSONAJE\"" : m.Value; });
        }
        public string Diagnostico()
        {
            var l = new List<string> { "Overlay PoE 2, versión " + Act.Actual, "Windows: " + Environment.OSVersion.Version + ", .NET " + Environment.Version, "Motor PoB 2: " + (Foto == null ? "sin datos" : Foto["engine"].S), "Origen: " + Config.Origen, "Cuenta conectada: " + (Cuenta.Conectada ? "sí" : "no"), "Client.txt encontrado: " + (Config.Log != "" ? "sí" : "no"), "", "Líneas del log que la app entiende (sin chat ni nombres):" };
            if (Config.Log != "") l.AddRange(LogJuego.Utiles(Config.Log, 40));
            l.Add(""); l.Add("Errores:");
            try { var e = File.ReadAllLines(Config.En("errores.txt")); for (int i = Math.Max(0, e.Length - 120); i < e.Length; i++) l.Add(e[i]); } catch { l.Add("Ninguno"); }
            if (File.Exists(Config.En("actual.json")))
            {
                // Sin nombre ni identificadores: alcanza para repetir la lectura del personaje
                l.Add(""); l.Add("Lo que mandó GGG:"); l.Add(Anonimo(File.ReadAllText(Config.En("actual.json")), Config.Personaje));
            }
            string t = string.Join("\r\n", l.ToArray()).Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");
            if (Config.Personaje != "") t = t.Replace(Config.Personaje, "PERSONAJE");
            return t;
        }
    }
}
