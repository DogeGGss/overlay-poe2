using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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

    /// <summary>Ejecuta Path of Building 2 dentro de la app, en un hilo propio.</summary>
    public class Motor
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

        readonly string raiz;
        readonly List<Action> cola = new List<Action>();
        readonly Fn inflar, desinflar; // se guardan para que .NET no los libere
        IntPtr lua;

        public Motor(string carpeta)
        {
            raiz = carpeta;
            inflar = s => Transformar(s, Inflar);
            desinflar = s => Transformar(s, Comprimir);
            var t = new Thread(Bucle, 64 * 1024 * 1024) { IsBackground = true, Name = "Motor PoB" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        void Bucle()
        {
            while (true)
            {
                Action a;
                lock (cola) { while (cola.Count == 0) Monitor.Wait(cola); a = cola[0]; cola.RemoveAt(0); }
                a();
            }
        }

        Task<T> Encolar<T>(Func<T> f)
        {
            var tcs = new TaskCompletionSource<T>();
            lock (cola) { cola.Add(() => { try { var r = f(); ThreadPool.QueueUserWorkItem(_ => tcs.SetResult(r)); } catch (Exception e) { ThreadPool.QueueUserWorkItem(_ => tcs.SetException(e)); } }); Monitor.Pulse(cola); }
            return tcs.Task;
        }

        public Task<bool> Iniciar(string puente)
        {
            return Encolar(() =>
            {
                string src = Path.Combine(raiz, "src"), run = Path.Combine(raiz, "runtime");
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
                return true;
            });
        }

        public Task<J> Pedir(string accion, string dato = "")
        {
            return Encolar(() =>
            {
                lua_getfield(lua, GLOBALS, "OV_call");
                Poner(accion); Poner(dato ?? "");
                string r;
                bool ok = lua_pcall(lua, 2, 1, 0) == 0;
                r = Texto(-1); lua_settop(lua, 0);
                if (!ok) throw new MotorError("Falló el motor de cálculo", r);
                var j = J.Parse(r);
                if (!j["ok"].B) throw new MotorError(j["error"].S, j["trace"].S);
                return j["data"];
            });
        }

        void Poner(string s) { byte[] b = Encoding.UTF8.GetBytes(s); lua_pushlstring(lua, b, (IntPtr)b.Length); }
        string Texto(int i) { return Encoding.UTF8.GetString(Bytes(lua, i)); }
        static byte[] Bytes(IntPtr s, int i) { IntPtr n; IntPtr p = lua_tolstring(s, i, out n); if (p == IntPtr.Zero) return new byte[0]; var b = new byte[(int)n]; Marshal.Copy(p, b, 0, b.Length); return b; }
        static int Transformar(IntPtr s, Func<byte[], byte[]> f) { byte[] r; try { r = f(Bytes(s, 1)); } catch { r = new byte[0]; } lua_pushlstring(s, r, (IntPtr)r.Length); return 1; }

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
}
