using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace OverlayPoE2
{
    /// <summary>Lectura cómoda de JSON: devuelve valores vacíos en vez de fallar.</summary>
    public class J
    {
        readonly object v;
        public J(object value) { v = value; }
        public static J Parse(string s) { return new J(new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(s)); }
        public J this[string k] { get { var d = v as Dictionary<string, object>; object r; return new J(d != null && d.TryGetValue(k, out r) ? r : null); } }
        public bool Nulo { get { return v == null; } }
        public string S { get { return v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); } }
        public bool B { get { return v is bool && (bool)v; } }
        public double? N { get { if (v == null || v is bool || v is string) return null; try { return Convert.ToDouble(v); } catch { return null; } } }
        public double D { get { return N ?? 0; } }
        public int I { get { return (int)D; } }
        public List<J> L { get { var r = new List<J>(); var a = v as object[]; if (a != null) foreach (var x in a) r.Add(new J(x)); return r; } }
    }

    public class MotorError : Exception { public string Detalle; public MotorError(string m, string d) : base(m) { Detalle = d; } }

    /// <summary>
    /// Path of Building 2 en un proceso aparte. Se abre cuando hace falta un cálculo y se cierra solo al rato: es lo que más memoria usa.
    /// Recuerda qué había cargado, así al volver a abrirse queda igual que antes.
    /// </summary>
    public class Motor
    {
        /// <summary>Segundos sin uso antes de cerrarse: con la app a un lado, con la app en primer plano y en modo juego.</summary>
        public static int Reposo = Segundos("OVERLAY_REPOSO", 120), ReposoAlFrente = 600, ReposoJuego = 15;
        static int Segundos(string v, int x) { int n; return int.TryParse(Environment.GetEnvironmentVariable(v), out n) && n > 0 ? n : x; }
        class Orden { public string Accion, Dato; public bool EsArbol { get { return Accion.StartsWith("tree"); } } }

        readonly string raiz; readonly List<Action> cola = new List<Action>(); List<Orden> hecho = new List<Orden>();
        Process proceso; BinaryWriter a; BinaryReader de; int uso = Environment.TickCount; bool cerrado, dormirYa;
        public volatile bool AlFrente, Juego; public Action Abriendo; public int Aperturas;
        /// <summary>La última respuesta tal como llegó, para guardarla.</summary>
        public string Cruda = "";
        public bool Dormido { get { return proceso == null; } }
        public int Proceso { get { var p = proceso; try { return p == null ? 0 : p.Id; } catch (InvalidOperationException) { return 0; } } }

        public Motor(string carpeta) { raiz = carpeta; new Thread(Bucle) { IsBackground = true, Name = "Motor PoB" }.Start(); }

        void Bucle()
        {
            while (true)
            {
                Action x = null;
                lock (cola)
                {
                    if (cola.Count == 0 && !cerrado) Monitor.Wait(cola, proceso == null ? Timeout.Infinite : 1000);
                    if (cerrado) { Matar(); return; }
                    if (cola.Count > 0) { x = cola[0]; cola.RemoveAt(0); }
                }
                if (x != null) { x(); uso = Environment.TickCount; continue; }
                if (proceso != null && (dormirYa || unchecked(Environment.TickCount - uso) > 1000 * (Juego ? ReposoJuego : AlFrente ? ReposoAlFrente : Reposo))) Matar();
                dormirYa = false;
            }
        }
        Task<T> Encolar<T>(Func<T> f)
        {
            var tcs = new TaskCompletionSource<T>();
            lock (cola) { cola.Add(() => { try { var r = f(); ThreadPool.QueueUserWorkItem(_ => tcs.SetResult(r)); } catch (Exception e) { ThreadPool.QueueUserWorkItem(_ => tcs.SetException(e)); } }); Monitor.Pulse(cola); }
            return tcs.Task;
        }
        /// <summary>Lo cierra apenas termine lo pendiente. Vuelve solo con el próximo pedido.</summary>
        public void Dormir() { lock (cola) { dormirYa = true; Monitor.Pulse(cola); } }
        /// <summary>Al salir de la app.</summary>
        public void Cerrar() { lock (cola) { cerrado = true; Monitor.Pulse(cola); } var p = proceso; if (p != null) try { p.Kill(); } catch (Exception) { } }
        void Matar()
        {
            var p = proceso; proceso = null; if (p == null) return;
            try { p.Kill(); } catch (Exception) { }
            foreach (IDisposable x in new IDisposable[] { a, de, p }) try { x.Dispose(); } catch (IOException) { }
            a = null; de = null;
        }

        // ---------------------------------------------------------------- lo cargado, para repetirlo al reabrir
        /// <summary>Lista de lo que hay que repetir después de esta orden, sin lo que ya no cuenta. Null si la orden no cambia nada.</summary>
        static List<Orden> Anotar(List<Orden> l, string accion, string dato)
        {
            Func<string, bool> es = s => (" " + s + " ").Contains(" " + accion + " "); Func<Orden, string, bool> de = (o, s) => (" " + s + " ").Contains(" " + o.Accion + " ");
            if (!es("goal clearGoal currentXml currentChar clearCurrent skill penalty config loadout stage treeClick treeReset")) return null;
            Func<Orden, string> lado = o => o.Accion != "treeClick" ? "" : J.Parse(o.Dato)["side"].S; IEnumerable<Orden> r = l;
            if (es("goal clearGoal")) r = l.Where(o => !de(o, "goal clearGoal loadout stage skill") && lado(o) != "goal");
            else if (es("currentXml currentChar clearCurrent")) r = l.Where(o => !de(o, "currentXml currentChar clearCurrent" + (accion == "clearCurrent" ? " skill" : "")) && lado(o) == "goal" == (o.Accion == "treeClick"));
            else if (es("penalty config skill")) r = l.Where(o => o.Accion != accion);
            else if (es("loadout stage")) r = l.Where(o => o.Accion != "skill");
            else if (accion == "treeReset") { int i = l.FindIndex(o => o.EsArbol); if (i < 0) return l; if (!l.Skip(i).Any(o => de(o, "loadout stage"))) return l.Where(o => !o.EsArbol).ToList(); } // sin cambios de etapa en el medio, es como no haber probado nada
            var n = r.ToList(); if (!es("clearGoal clearCurrent") && !(es("skill penalty") && dato == "") && !(accion == "config" && dato == "1")) n.Add(new Orden { Accion = accion, Dato = dato }); return n;
        }
        /// <summary>Deja anotado lo cargado sin abrir el motor. Se usa cuando la última foto todavía sirve.</summary>
        public void Recordar(IEnumerable<string[]> ordenes) { var l = new List<Orden>(); foreach (var o in ordenes) l = Anotar(l, o[0], o[1]) ?? l; hecho = l; }
        /// <summary>¿Lo cargado es exactamente esto, sin pruebas ni elecciones encima? El orden entre meta y personaje no cambia el resultado.</summary>
        public bool Tiene(string meta, string personaje)
        {
            var l = hecho; return l.All(o => o.Accion == "goal" ? o.Dato == meta : o.Accion.StartsWith("current") ? o.Dato == personaje : o.Accion == "penalty" || o.Accion == "stage" || o.Accion == "loadout")
                && l.Any(o => o.Accion == "goal") == (meta != null) && l.Any(o => o.Accion.StartsWith("current")) == (personaje != null);
        }

        // ---------------------------------------------------------------- pedidos
        public Task<bool> Iniciar() { return Encolar(() => { if (proceso == null) Abrir(hecho); return true; }); }

        public Task<J> Pedir(string accion, string dato = "")
        {
            return Encolar(() =>
            {
                dato = dato ?? ""; var despues = Anotar(hecho, accion, dato); bool falta = false; string r = null;
                for (int vez = 1; r == null; vez++)
                    try
                    {
                        // Si la orden reemplaza algo, no tiene sentido volver a cargar lo viejo
                        if (proceso == null) { var antes = despues == null ? hecho : hecho.Where(despues.Contains).ToList(); falta = antes.Count < hecho.Count; Abrir(antes); }
                        r = Mandar(accion, dato);
                    }
                    catch (IOException e) { Matar(); if (vez == 2) throw new MotorError("El motor de cálculo se cerró. Prueba otra vez", e.Message); }
                var j = J.Parse(r);
                if (!j["ok"].B) { if (falta) Matar(); throw new MotorError(j["error"].S, j["trace"].S); } // no quedó cargado lo de antes: se repite la próxima vez
                if (despues != null || accion == "snapshot") Cruda = r; if (despues != null) hecho = despues; return j["data"];
            });
        }

        void Abrir(List<Orden> ordenes)
        {
            var f = Abriendo; if (f != null) f(); Aperturas++;
            string exe = Path.Combine(Path.GetDirectoryName(raiz.TrimEnd('\\', '/')), "OverlayPoE2.exe"); if (!File.Exists(exe)) exe = typeof(Motor).Assembly.Location;
            var ida = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.Inheritable); var vuelta = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
            a = new BinaryWriter(ida); de = new BinaryReader(vuelta);
            try
            {
                proceso = Process.Start(new ProcessStartInfo(exe, "--motor " + ida.GetClientHandleAsString() + " " + vuelta.GetClientHandleAsString() + " \"" + raiz + "\"") { UseShellExecute = false, CreateNoWindow = true });
                try { proceso.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { } // el juego va primero
            }
            finally { ida.DisposeLocalCopyOfClientHandle(); vuelta.DisposeLocalCopyOfClientHandle(); if (proceso == null) { a = null; de = null; ida.Dispose(); vuelta.Dispose(); } }
            try
            {
                Leer();
                foreach (var o in ordenes) { var j = J.Parse(Mandar("silent", o.Accion + "\n" + o.Dato)); if (!j["ok"].B) throw new MotorError(j["error"].S, j["trace"].S); }
            }
            catch { Matar(); throw; }
        }
        string Mandar(string accion, string dato) { Escribir(a, accion); Escribir(a, dato); a.Flush(); return Leer(); }
        string Leer() { bool bien; string s; try { bien = de.ReadBoolean(); s = Texto(de); } catch (EndOfStreamException) { throw new IOException("el proceso terminó"); } if (bien) return s; int i = s.IndexOf('\n'); throw new MotorError(s.Substring(0, i), s.Substring(i + 1)); }
        static void Escribir(BinaryWriter w, string s) { byte[] b = Encoding.UTF8.GetBytes(s); w.Write(b.Length); w.Write(b); }
        static string Texto(BinaryReader r) { int n = r.ReadInt32(); byte[] b = r.ReadBytes(n); if (b.Length < n) throw new EndOfStreamException(); return Encoding.UTF8.GetString(b); }

        /// <summary>Lo que hace el proceso aparte: abre PoB y contesta pedidos hasta que la app lo cierre.</summary>
        public static int Atender(string entrada, string salida, string carpeta)
        {
            int r = 0;
            var t = new Thread(() =>
            {
                try
                {
                    using (var de = new BinaryReader(new AnonymousPipeClientStream(PipeDirection.In, entrada))) using (var a = new BinaryWriter(new AnonymousPipeClientStream(PipeDirection.Out, salida)))
                    {
                        Action<bool, string> dar = (ok, s) => { a.Write(ok); Escribir(a, s); a.Flush(); }; Lua lua;
                        try { lua = new Lua(carpeta); } catch (Exception e) { var m = e as MotorError; dar(false, e.Message.Replace("\n", " ") + "\n" + (m != null ? m.Detalle : e.ToString())); r = 1; return; }
                        dar(true, "");
                        while (true)
                        {
                            string accion, dato; try { accion = Texto(de); dato = Texto(de); } catch (EndOfStreamException) { return; }
                            try { dar(true, lua.Llamar(accion, dato)); } catch (MotorError e) { dar(false, e.Message + "\n" + e.Detalle); }
                        }
                    }
                }
                catch (IOException) { } // la app se cerró
            }, 64 * 1024 * 1024);
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return r;
        }

        public static byte[] Inflar(byte[] b)
        {
            int salto = b.Length > 2 && (b[0] & 0x0f) == 8 && ((b[0] << 8) + b[1]) % 31 == 0 ? 2 : 0;
            bool gz = b.Length > 2 && b[0] == 0x1f && b[1] == 0x8b;
            using (var i = new MemoryStream(b, salto, b.Length - salto))
            using (Stream z = gz ? (Stream)new GZipStream(i, CompressionMode.Decompress) : new DeflateStream(i, CompressionMode.Decompress))
            using (var o = new MemoryStream()) { z.CopyTo(o); return o.ToArray(); }
        }
        public static byte[] Comprimir(byte[] b)
        {
            using (var o = new MemoryStream())
            {
                o.WriteByte(0x78); o.WriteByte(0x9c);
                using (var z = new DeflateStream(o, CompressionMode.Compress, true)) z.Write(b, 0, b.Length);
                uint x = 1, y = 0; foreach (byte c in b) { x = (x + c) % 65521; y = (y + x) % 65521; }
                uint a = (y << 16) | x; o.WriteByte((byte)(a >> 24)); o.WriteByte((byte)(a >> 16)); o.WriteByte((byte)(a >> 8)); o.WriteByte((byte)a);
                return o.ToArray();
            }
        }
    }

    /// <summary>El Lua de Path of Building, dentro del proceso del motor.</summary>
    class Lua
    {
        const string DLL = "lua51";
        const int GLOBALS = -10002;
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string p);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string p);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr luaL_newstate();
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void luaL_openlibs(IntPtr s);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern int luaL_loadbuffer(IntPtr s, byte[] b, IntPtr n, string name);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern int lua_pcall(IntPtr s, int a, int r, int e);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr lua_tolstring(IntPtr s, int i, out IntPtr n);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void lua_settop(IntPtr s, int i);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void lua_getfield(IntPtr s, int i, string k);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void lua_setfield(IntPtr s, int i, string k);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void lua_pushlstring(IntPtr s, byte[] b, IntPtr n);
        [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void lua_pushcclosure(IntPtr s, Fn f, int n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Fn(IntPtr s);


        readonly Fn inflar, desinflar; // se guardan para que .NET no los libere
        readonly IntPtr lua;

        public Lua(string raiz)
        {
            inflar = s => Transformar(s, Motor.Inflar);
            desinflar = s => Transformar(s, Motor.Comprimir);
            string src = Path.Combine(raiz, "src"), run = Path.Combine(raiz, "runtime"), puente = Path.Combine(raiz, "puente.lua");
            if (!File.Exists(Path.Combine(src, "HeadlessWrapper.lua"))) throw new MotorError("Falta la carpeta \"motor\" junto a la app", src);
            SetDllDirectory(run);
            if (LoadLibrary(Path.Combine(run, "lua51.dll")) == IntPtr.Zero) throw new MotorError("No se pudo abrir lua51.dll", run);
            Environment.CurrentDirectory = src; // PoB usa rutas relativas
            lua = luaL_newstate();
            luaL_openlibs(lua);
            lua_pushcclosure(lua, inflar, 0); lua_setfield(lua, GLOBALS, "OV_Inflate");
            lua_pushcclosure(lua, desinflar, 0); lua_setfield(lua, GLOBALS, "OV_Deflate");
            byte[] b = File.ReadAllBytes(puente);
            if (luaL_loadbuffer(lua, b, (IntPtr)b.Length, "@puente.lua") != 0 || lua_pcall(lua, 0, 0, 0) != 0) { string m = Texto(-1); lua_settop(lua, 0); throw new MotorError("El motor de Path of Building no arrancó", m); }
        }
        public string Llamar(string accion, string dato)
        {
            lua_getfield(lua, GLOBALS, "OV_call");
            Poner(accion); Poner(dato);
            bool ok = lua_pcall(lua, 2, 1, 0) == 0; string r = Texto(-1); lua_settop(lua, 0);
            if (!ok) throw new MotorError("Falló el motor de cálculo", r);
            return r;
        }

        void Poner(string s) { byte[] b = Encoding.UTF8.GetBytes(s); lua_pushlstring(lua, b, (IntPtr)b.Length); }
        string Texto(int i) { return Encoding.UTF8.GetString(Bytes(lua, i)); }
        static byte[] Bytes(IntPtr s, int i) { IntPtr n; IntPtr p = lua_tolstring(s, i, out n); if (p == IntPtr.Zero) return new byte[0]; var b = new byte[(int)n]; Marshal.Copy(p, b, 0, b.Length); return b; }
        static int Transformar(IntPtr s, Func<byte[], byte[]> f) { byte[] r; try { r = f(Bytes(s, 1)); } catch { r = new byte[0]; } lua_pushlstring(s, r, (IntPtr)r.Length); return 1; }
    }
}
