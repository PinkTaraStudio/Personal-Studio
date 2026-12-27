using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IconStudio
{
    /// <summary>Las texturas y las joyas que van junto al programa. Cada una se lee una vez.</summary>
    public static class Jewels
    {
        static readonly Dictionary<string, BitmapSource> _have = new Dictionary<string, BitmapSource>();
        static string Dir(string what) => Path.Combine(AppContext.BaseDirectory, what);

        public static BitmapSource Get(string folder, string name, int wide = 0)
        {
            if (string.IsNullOrEmpty(name) || name == "Ninguna") return null;
            string key = folder + "|" + name + "|" + wide;
            if (_have.TryGetValue(key, out var b)) return b;
            try
            {
                string file = new[] { ".png", ".jpg" }.Select(x => Path.Combine(Dir(folder), Path.GetFileName(name) + x)).FirstOrDefault(File.Exists);
                if (file != null)
                {
                    var i = new BitmapImage();
                    i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(file); if (wide > 0) i.DecodePixelWidth = wide; i.EndInit();
                    i.Freeze(); b = i;
                }
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is NotSupportedException || ex is FileFormatException || ex is ArgumentException || ex is System.Runtime.InteropServices.COMException) { }
            return _have[key] = b;
        }

        static string[] _papers, _charms;
        static string[] Names(string folder, string only = "*") { try { return Directory.GetFiles(Dir(folder), only).Select(Path.GetFileNameWithoutExtension).OrderBy(x => x, StringComparer.CurrentCulture).ToArray(); } catch (Exception ex) when (Packs.IsFileError(ex)) { return Array.Empty<string>(); } }
        public static string[] Papers => _papers ??= new[] { "Ninguna" }.Concat(Names("Texturas")).ToArray();
        public static string[] Charms => _charms ??= new[] { "Ninguna" }.Concat(Names("Joyas", "fig *.png").Select(x => x[4..])).ToArray();
        public static readonly string[] Frames = { "Ninguno", "Piedras", "Brillantes", "Cristales", "Perlas", "Cordón", "Luna", "Metal" };
        public static readonly string[] Stones = { "rubi", "esmeralda", "zafiro", "amatista", "rosa", "diamante", "topacio", "aguamarina", "onix" };

        public static FontFamily Font(string name) => new FontFamily(new Uri(Dir("Letras") + Path.DirectorySeparatorChar), "./#" + name + ", Tahoma");
    }

    /// <summary>El marco de un widget: metal con piedras, cristales, perlas… Se dibuja una vez y se queda guardado.</summary>
    public sealed class JewelFrame : FrameworkElement
    {
        readonly WidgetLook _k; readonly double _in, _r, _s; readonly int _seed; readonly bool _behind; readonly int _moon;
        bool Silver => _k.Metal == "Plata";
        string Tail => Silver ? "-plata" : "-oro";
        BitmapSource J(string n) => Jewels.Get("Joyas", n);
        BitmapSource Stone(string shape, int i) { var s = (_k.Stones ?? "diamante").Split(','); return J(shape + "-" + s[((i % s.Length) + s.Length) % s.Length].Trim() + Tail); }

        /// <param name="inset">Por dónde va el centro del marco.</param><param name="size">Tamaño de una piedra.</param>
        public JewelFrame(WidgetLook k, double inset, double round, double size, int seed, bool behind, int moon = 0)
        {
            _k = k; _in = inset; _r = round; _s = size; _seed = seed; _behind = behind; _moon = moon;
            IsHitTestVisible = false; SnapsToDevicePixels = false;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        /// <summary>Lo que ocupa el marco por cada lado, el tamaño de la piedra y por dónde va.</summary>
        public static (double line, double size, double body) Measure(WidgetLook k, double w, double h)
        {
            double m = Math.Min(w, h);
            switch (k.Frame)
            {
                case "Piedras": { double s = Math.Clamp(m * .098, 14, 34); return (s * .62 + 2, s, s * 1.12 + 11); }
                case "Brillantes": { double s = Math.Clamp(m * .055, 8.5, 18); return (s * .8 + 2, s, s * 1.5 + 12); }
                case "Cristales": { double s = Math.Clamp(m * .25, 34, 84); return (s * .5, s, s * .5 + 12); }
                case "Perlas": { double s = Math.Clamp(m * .062, 9, 21); return (s * .62 + 2, s, s * 1.2 + 11); }
                case "Cordón": { double s = Math.Clamp(m * .036, 5.5, 13); return (s + 3, s, s * 1.7 + 12); }
                case "Luna": return (12, Math.Clamp(m * .3, 38, 120), 25);
                case "Metal": return (9, 6, 24);
                default: return (8, 0, 23);
            }
        }

        // ---------- El camino: un rectángulo de esquinas redondas ----------

        double _w, _h, _cr;
        double Side(double d) => Math.Max(0, d - 2 * _in - 2 * _cr);
        double Turn => Math.PI / 2 * _cr;
        double Total => 2 * Side(_w) + 2 * Side(_h) + 4 * Turn;
        /// <summary>El punto a esa distancia, empezando arriba a la izquierda, y hacia dónde mira (0 = arriba).</summary>
        (Point p, double angle) At(double d)
        {
            double t = Total; d = ((d % t) + t) % t;
            double sw = Side(_w), sh = Side(_h), l = _in, u = _in, r = _w - _in, b = _h - _in;
            (Point, double) Arc(double cx, double cy, double from, double x) { double a = from + 90 * x / Math.Max(.001, Turn), q = a * Math.PI / 180; return (new Point(cx + Math.Sin(q) * _cr, cy - Math.Cos(q) * _cr), a); }
            if (d < sw) return (new Point(l + _cr + d, u), 0); d -= sw;
            if (d < Turn) return Arc(r - _cr, u + _cr, 0, d); d -= Turn;
            if (d < sh) return (new Point(r, u + _cr + d), 90); d -= sh;
            if (d < Turn) return Arc(r - _cr, b - _cr, 90, d); d -= Turn;
            if (d < sw) return (new Point(r - _cr - d, b), 180); d -= sw;
            if (d < Turn) return Arc(l + _cr, b - _cr, 180, d); d -= Turn;
            if (d < sh) return (new Point(l, b - _cr - d), 270); d -= sh;
            return Arc(l + _cr, u + _cr, 270, d);
        }

        static void Put(DrawingContext c, ImageSource i, Point p, double size, double turn = 0, double grow = 1)
        {
            if (i == null) return;
            c.PushTransform(new TranslateTransform(p.X, p.Y)); c.PushTransform(new RotateTransform(turn));
            c.DrawImage(i, new Rect(-size / 2, -size / 2 * grow, size, size * grow));
            c.Pop(); c.Pop();
        }
        static Brush Dim(double a) { var b = new SolidColorBrush(Color.FromArgb((byte)(a * 255), 0, 0, 0)); b.Freeze(); return b; }
        static Color C(string c) => (Color)ColorConverter.ConvertFromString(c);
        Brush Shine()
        {
            var tones = Silver ? new[] { "#FFFFFF", "#8E94A8", "#F4F6FF", "#6C7288", "#E6EAF8", "#9BA2B8", "#FFFFFF" } : _k.Metal == "Oro rosa" ? new[] { "#FFE9E0", "#B9685C", "#FFD2C4", "#94493F", "#FFC3B2", "#B9685C", "#FFEFE8" } : new[] { "#FFF3C4", "#B9801F", "#FFE08A", "#8F5A10", "#FFD25E", "#B9801F", "#FFF6D0" };
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            for (int i = 0; i < tones.Length; i++) g.GradientStops.Add(new GradientStop(C(tones[i]), i / (double)(tones.Length - 1)));
            g.Freeze(); return g;
        }
        Brush Deep => new SolidColorBrush(C(Silver ? "#3A3F50" : _k.Metal == "Oro rosa" ? "#5A2620" : "#4A2C06"));
        void Band(DrawingContext c, double inset, double wide, bool glow = false)
        {
            double r = Math.Max(0, _r - (inset - _in) );
            var box = new Rect(inset, inset, Math.Max(1, _w - 2 * inset), Math.Max(1, _h - 2 * inset));
            c.DrawRoundedRectangle(null, new Pen(Dim(.35), wide + 3), new Rect(box.X + .6, box.Y + 1.6, box.Width, box.Height), r, r);
            c.DrawRoundedRectangle(null, new Pen(Deep, wide), box, r, r);
            c.DrawRoundedRectangle(null, new Pen(Shine(), wide * .74), box, r, r);
            if (wide > 3) c.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Math.Max(.6, wide * .1)), new Rect(box.X - wide * .16, box.Y - wide * .16, box.Width, box.Height), r, r);
        }
        void Halo(DrawingContext c, double inset, double wide)
        {
            var a = C(_k.Accent);
            for (int i = 4; i >= 1; i--) { var b = new SolidColorBrush(Color.FromArgb((byte)(26 * _k.Glow * 1.6 + 6), a.R, a.G, a.B)); c.DrawRoundedRectangle(null, new Pen(b, wide + i * 3.2), new Rect(inset, inset, Math.Max(1, _w - 2 * inset), Math.Max(1, _h - 2 * inset)), _r, _r); }
        }
        /// <summary>Repartidas iguales en cada lado, de esquina a esquina y con el centro siempre ocupado.</summary>
        IEnumerable<(double at, int n, int of)> Even(double from, double length, double step)
        {
            int n = Math.Max(1, (int)Math.Round(length / step)); if (n % 2 == 1) n++;
            for (int i = 1; i < n; i++) yield return (from + length * i / n, i, n);
        }

        protected override void OnRender(DrawingContext c)
        {
            _w = ActualWidth; _h = ActualHeight; _cr = Math.Min(_r, Math.Min(_w, _h) / 2 - _in); if (_w < 20 || _h < 20 || _cr < 0) return;
            double sw = Side(_w), sh = Side(_h);
            var corner = new[] { -Turn / 2, sw + Turn / 2, sw + Turn * 1.5 + sh, 2 * sw + sh + Turn * 2.5 };            // arriba izq., arriba der., abajo der., abajo izq.
            var span = new[] { sw + Turn, sh + Turn, sw + Turn, sh + Turn };
            bool ring = Math.Abs(_w - _h) < 1 && sw < 4;
            switch (_k.Frame)
            {
                case "Piedras" when !_behind:
                    Halo(c, _in, _s * .4); Band(c, _in, _s * .5);
                    for (int k = 0; k < 4; k++) foreach (var (at, i, n) in Even(corner[k], span[k], _s * .98))
                    {
                        var (p, a) = At(at);
                        if (i == n / 2) Put(c, Stone("talla", k), p, _s * 1.42, a + 90);
                        else if (i % 2 == 1) Put(c, J("redonda-diamante" + Tail), p, _s * .52, a);
                        else Put(c, Stone(i % 4 == 2 ? "redonda" : "gota", i / 2 + k), p, _s * (i % 4 == 2 ? .84 : .98), a);
                    }
                    for (int k = 0; k < 4; k++) { var (p, a) = At(corner[k]); Put(c, Stone("redonda", k), p, _s * 1.36, a); }
                    break;
                case "Brillantes" when !_behind:
                    Halo(c, _in, _s); Band(c, _in, _s * .9);
                    { int n = Math.Max(8, (int)(Total / (_s * .96))); for (int i = 0; i < n; i++) { var (p, a) = At(Total * i / n); Put(c, i % 6 == 3 ? Stone("redonda", i / 6) : J("redonda-diamante" + Tail), p, _s, a); } }
                    for (int k = 0; k < 4 && !ring; k++) { var (p, a) = At(corner[k]); Put(c, Stone("gota", k), p, _s * 2.3, a); }
                    break;
                case "Cristales" when _behind:
                    {
                        // Una geoda: asoman por detrás, grandes en las esquinas.
                        var rn = new Random(_seed); var col = (_k.Stones ?? "blanco").Split(',');
                        void Bush(double at, double size) { var (p, a) = At(at); string s = (rn.Next(2) == 0 ? "mata1-" : "mata5-") + col[rn.Next(col.Length)].Trim(); double q = a * Math.PI / 180; Put(c, J(s), new Point(p.X + Math.Sin(q) * size * .1, p.Y - Math.Cos(q) * size * .1), size * 1.35, a + rn.Next(-9, 10)); }
                        double step = _s * .46; int n = Math.Max(12, (int)(Total / step));
                        for (int i = 0; i < n; i++) Bush(Total * i / n, _s * (.66 + .5 * rn.NextDouble()));
                        for (int k = 0; k < 4; k++) foreach (double d in new[] { -.42, .42, 0 }) Bush(corner[k] + d * _s, _s * (d == 0 ? 1.62 : 1.3));
                    }
                    break;
                case "Cristales":
                    Halo(c, _in, 1.6); Band(c, _in, 2.6); break;
                case "Perlas" when !_behind:
                    Halo(c, _in, _s * .5); Band(c, _in, 2);
                    { var pearl = J("perla-" + (_k.Pearl ?? "blanca")); int n = Math.Max(8, (int)(Total / (_s * .97))); for (int i = 0; i < n; i++) { var (p, _) = At(Total * i / n); c.DrawEllipse(Dim(.3), null, new Point(p.X + .6, p.Y + 1.6), _s * .54, _s * .54); Put(c, pearl, p, _s); } }
                    for (int k = 0; k < 4 && !ring; k++) { var (p, a) = At(corner[k]); Put(c, Stone("redonda", k), p, _s * 2.1, a); }
                    foreach (int k in new[] { 0, 2 }) { var (p, a) = At(corner[k] + span[k] / 2); Put(c, Stone("talla", k + 1), p, _s * 2.1, a + 90); }
                    break;
                case "Cordón" when !_behind:
                    Halo(c, _in, _s * .5); Band(c, _in + _s * .85, 1.8); Band(c, _in - _s * .85, 1.8);
                    { var bead = J("perla-" + (Silver ? "plata" : "oro")); int n = Math.Max(8, (int)(Total / (_s * 1.02))); for (int i = 0; i < n; i++) Put(c, bead, At(Total * i / n).p, _s); }
                    for (int k = 0; k < 4 && !ring; k++) { var (p, a) = At(corner[k]); Put(c, Stone("redonda", k), p, _s * 3.1, a); }
                    break;
                case "Luna" when !_behind:
                    Halo(c, _in, 2); Band(c, _in, 2.4);
                    {
                        var rn = new Random(_seed); var star = WidgetFace.Shape("Estrellas"); var b = new SolidColorBrush(C(_k.Accent2));
                        int n = (int)(Total / 34);
                        // 0 arriba a la izquierda, 1 arriba a la derecha, 2 abajo a la derecha.
                        var m = new Point(_moon == 0 ? _s * .5 + 1 : _w - _s * .5 - 1, _moon == 2 ? _h - _s * .5 - 1 : _s * .5 + 1);
                        for (int i = 0; i < n; i++)
                        {
                            var (p, _) = At(Total * (i + rn.NextDouble() * .6) / n); if (Math.Abs(p.X - m.X) < _s * .7 && Math.Abs(p.Y - m.Y) < _s * .7) continue;
                            double z = 4 + rn.NextDouble() * 9; if (rn.Next(5) == 0) { Put(c, J("redonda-diamante-plata"), p, z + 2); continue; }
                            c.PushTransform(new TranslateTransform(p.X - z / 2 + rn.Next(-3, 4), p.Y - z / 2 + rn.Next(-3, 4))); c.PushTransform(new ScaleTransform(z / 24, z / 24)); c.DrawGeometry(rn.Next(2) == 0 ? Brushes.White : b, null, star); c.Pop(); c.Pop();
                        }
                        var a = C(_k.Accent2);
                        c.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B)), null, m, _s * .78, _s * .78);
                        Put(c, J(_k.Pearl == "rosa" ? "luna rosa" : "luna"), m, _s);
                    }
                    break;
                case "Metal" when !_behind:
                    Halo(c, _in, 5); Band(c, _in, 5.5); break;
            }
        }
    }
}
