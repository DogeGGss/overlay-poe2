using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace OverlayPoE2
{
    /// <summary>Ventana chica que queda sobre el juego sin quitarle el foco.</summary>
    public class Mini : Window
    {
        [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32")] static extern int SetWindowLong(IntPtr h, int i, int v);
        readonly Estado e; readonly Action abrir; readonly StackPanel cuerpo = new StackPanel(); public bool VerItem;

        public Mini(Estado estado, Action alAbrir)
        {
            e = estado; abrir = alAbrir;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
            Title = "Mini overlay PoE 2"; Width = 372; SizeToContent = SizeToContent.Height; FontFamily = Ui.Cuerpo; Opacity = e.Config.Opacidad;
            Left = e.Config.MiniX; Top = e.Config.MiniY;
            if (Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 || Left < SystemParameters.VirtualScreenLeft - 200) Left = 24;
            if (Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60 || Top < SystemParameters.VirtualScreenTop) Top = 80;
            var caja = Ui.Caja(cuerpo, Ui.Fondo, 14); Content = Ui.Marco(caja, "mini_fondo", 44, 26);
            MouseLeftButtonDown += (s, a) => { if (a.ClickCount == 2) { abrir(); return; } DragMove(); e.Config.MiniX = Left; e.Config.MiniY = Top; e.Config.Guardar(); };
            SourceInitialized += (s, a) => { IntPtr h = new WindowInteropHelper(this).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80); };
            e.Cambio += Pintar; Closed += (s, a) => e.Cambio -= Pintar; Pintar();
        }

        void Pintar()
        {
            cuerpo.Children.Clear();
            var f = e.Foto; string aviso = e.Ocupado || e.AvisoMalo ? e.Aviso : e.Conviene != "" ? e.Conviene : e.Aviso;
            cuerpo.Children.Add(Ui.Cols(-1, 0, 0, 0).Mas(Tira(aviso), Chico("Actualizar", "Traer tu personaje de hoy", () => { var _ = e.Actualizar(); }, e.Listo && !e.Ocupado).En(1), Chico("Abrir", "Volver a la ventana completa", abrir, true).En(2), Equis().En(3)));
            if (VerItem && (e.Item != null || e.ErrorItem != "")) { PintarItem(); return; }
            if (f == null) return;
            var res = Ui.Cols(-1, -1, -1, -1); int i = 0;
            foreach (var r in f["resist"].L)
            {
                var a = f["hasCur"].B ? r["cur"] : r["goal"]; var c = Ui.Elemento(r["id"].S);
                bool falta = !a["immune"].B && a["val"].D < a["max"].D;
                res.Children.Add(Ui.Pila(false, Ui.Pila(true, Ui.Icono("res_" + r["label"].S.ToLower(), 20, c), Ui.T(r["label"].S, 12, Ui.Suave).M(5)), Ui.T(Ui.TextoRes(a), 23, falta ? Ui.Malo : Ui.Texto, Ui.Num, true), Ui.T(a["immune"].B ? "" : falta ? "faltan " + Ui.F(a["max"].D - a["val"].D) : "al tope", 12, Ui.Suave)).En(i++));
            }
            cuerpo.Children.Add(res.M(0, 10, 0, 8));
            var d = Ui.Dano(f); if (!d.Nulo) Fila(d["label"].S, d, f);
            foreach (string s in new[] { "TotalEHP", "Life", "EnergyShield" }) { var x = Ui.Stat(f, s); if (!x.Nulo) Fila(x["label"].S, x, f); }
            var golpe = f["stats"].L.Where(x => x["stat"].S.EndsWith("MaximumHitTaken") && x["cur"].D > 0).OrderBy(x => x["cur"].D).FirstOrDefault();
            if (golpe != null) Fila(golpe["label"].S, golpe, f);
        }
        TextBlock Tira(string s) { var t = Ui.T(s == "" ? "Overlay PoE 2" : s, 13, e.AvisoMalo && !e.Ocupado ? Ui.Malo : e.Conviene != "" ? Ui.Meta : Ui.Suave); t.TextWrapping = TextWrapping.Wrap; return t; }
        UIElement Chico(string t, string ayuda, Action al, bool puede) { var b = Ui.B(t, al); b.FontSize = 12.5; b.Padding = new Thickness(8, 3, 8, 3); b.ToolTip = ayuda; b.IsEnabled = puede; return b.M(6); }
        UIElement Equis()
        {
            var b = Ui.B("×", () => { if (VerItem) { VerItem = false; Pintar(); } else Hide(); }); b.Padding = new Thickness(8, 0, 8, 2); b.FontSize = 17; b.ToolTip = VerItem ? "Volver a los números" : "Ocultar. Vuelve con " + e.Config.TeclaMini; return b.M(6);
        }
        void Fila(string n, J x, J f)
        {
            bool dos = f["hasCur"].B && f["hasGoal"].B; double d = x["cur"].D - x["goal"].D; int dec = x["cur"].D > 100 || x["goal"].D > 100 ? 0 : x["dec"].I; string suf = x["suffix"].S;
            cuerpo.Children.Add(Ui.Cols(-1, 78, 78).Mas(Ui.T(n, 13, Ui.Suave), Ui.T(Ui.F(f["hasCur"].B ? x["cur"].N : null, dec, suf), 16, dos ? (d < 0) != x["lower"].B && Math.Abs(d) > 1e-9 ? Ui.Malo : Ui.Bien : Ui.Texto, Ui.Num, true).Derecha().En(1), Ui.T(f["hasGoal"].B ? Ui.F(x["goal"].N, dec, suf) : "", 14, Ui.Meta, Ui.Num).Derecha().En(2)).M(0, 3));
        }
        void PintarItem()
        {
            if (e.Item == null) { cuerpo.Children.Add(Ui.Parrafo(e.ErrorItem, 14, Ui.Malo).M(0, 8)); return; }
            var it = e.Item["item"]; cuerpo.Children.Add(Ui.T(it["name"].S, 17, Ui.Rareza(it["rarity"].S), Ui.Titulo, true).M(0, 8));
            var ranuras = e.Item["slots"].L.OrderByDescending(x => x["effect"]["dps"].D + x["effect"]["ehp"].D).ToList();
            foreach (var s in ranuras.Take(2)) cuerpo.Children.Add(Ui.Pila(false, Ui.T("En " + s["label"].S.ToLower() + (s["cur"].Nulo ? " (vacío)" : ", en lugar de " + s["cur"]["name"].S), 13, Ui.Texto, null, true), Ui.Cambios(s, ranuras.Count > 1 ? 6 : 10, 13)).M(0, 9));
        }
    }
}
