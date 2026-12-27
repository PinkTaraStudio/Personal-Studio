using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace IconStudio
{
    /// <summary>Lo de lujo: textura, marco de joyas, y otra forma de contar la agenda, el agua, el ánimo, la batería e internet.</summary>
    public sealed partial class WidgetFace
    {
        int Seed => _w.Kind.Aggregate(17, (a, c) => a * 31 + c & 0xFFFF);

        void Luxury(double line, double stone, double round)
        {
            var paper = Jewels.Get("Texturas", _k.Paper, _demo ? 560 : 0);
            double w = Math.Max(1, _w.W - 2 * line), h = Math.Max(1, _w.H - 2 * line);
            if (paper != null)
            {
                // Cada widget enseña un trozo distinto de la misma piedra.
                double pw = paper.PixelWidth, ph = paper.PixelHeight, k = Math.Min(1, Math.Max(Math.Max(w * 1.75 / pw, h * 1.75 / ph), .5));
                double cw = Math.Min(pw, pw * k), ch = cw * h / w; if (ch > ph) { ch = ph; cw = ch * w / h; }
                var at = new Random(Seed);
                _tint.Background = new ImageBrush(paper) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect((1 - cw / pw) * at.NextDouble(), (1 - ch / ph) * at.NextDouble(), cw / pw, ch / ph), Opacity = Math.Clamp(_k.Solid, .02, 1) };
            }
            RenderOptions.SetBitmapScalingMode(_tint, BitmapScalingMode.HighQuality);
            Children.Add(new JewelFrame(_k, line, round, stone, Seed, true));
            Children.Add(_glass); Children.Add(_tint);
            var a = C(_k.Fill);
            Color V(double x) => Color.FromArgb((byte)(255 * Math.Clamp(x, 0, 1)), a.R, a.G, a.B);
            var veil = new RadialGradientBrush { RadiusX = .74, RadiusY = .8 };
            veil.GradientStops.Add(new GradientStop(V(_k.Veil * 1.45), 0)); veil.GradientStops.Add(new GradientStop(V(_k.Veil * 1.3), .55)); veil.GradientStops.Add(new GradientStop(V(_k.Veil * .55), 1)); veil.Freeze();
            Children.Add(new Border { CornerRadius = new CornerRadius(round), Margin = new Thickness(line), Background = veil, IsHitTestVisible = false });
            // Un reflejo arriba, como en la piedra pulida.
            var shine = new LinearGradientBrush(Color.FromArgb(46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), new Point(.2, 0), new Point(.42, .75)); shine.Freeze();
            Children.Add(new Border { CornerRadius = new CornerRadius(round), Margin = new Thickness(line), Background = shine, IsHitTestVisible = false });
            Children.Add(new JewelFrame(_k, line, round, _k.Frame == "Luna" && (_w.Kind is "calendario" or "discos" or "mundo") ? Math.Min(stone, 46) : stone, Seed, false, _w.Kind switch { "animo" or "luna" or "discos" => 1, "calendario" => 0, "reloj" or "agujas" or "frase" or "cuenta" or "bateria" or "internet" or "agua" or "crono" or "webs" or "carpetas" or "accesos" or "spotify" or "pomodoro" => 0, _ => 2 }));
        }

        /// <summary>La figura de la esquina: la flor, la taza, la pantera…</summary>
        void Figure(double line)
        {
            if (string.IsNullOrEmpty(_k.Charm) || _k.Charm == "Ninguna" || _w.Kind is "agujas" or "calculadora" or "calendario" or "mundo" or "habitos" or "discos" or "paleta") return;
            double s = Math.Clamp(Math.Min(_w.W, _w.H) * .33, 38, 150);
            var pic = Jewels.Get("Joyas", "fig " + _k.Charm, 220);
            if (pic == null) return;
            var i = new Image { Source = pic, Width = s, Height = s, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            // Con luz del color del estilo por detrás: las figuras negras se verían mal sobre negro.
            i.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Color = C(_k.Accent), Opacity = .95 };
            bool up = _w.Kind is "animo" or "luna"; if (up) i.Width = i.Height = s * .85;
            Children.Add(M(At(i, HorizontalAlignment.Right, up ? VerticalAlignment.Top : VerticalAlignment.Bottom), 0, 1, 2, 2));
        }

        FrameworkElement Gem(double size, int which = 0, string shape = "redonda")
        {
            if (!_k.Rich) return null;
            var s = (_k.Stones ?? "diamante").Split(',').Select(x => x.Trim()).Where(x => Jewels.Stones.Contains(x)).ToArray();
            string one = s.Length > 0 ? s[which % s.Length] : (_k.Stones ?? "").Split(',')[0].Trim() switch { "morado" => "amatista", "azul" => "zafiro", "cian" => "aguamarina", "verde" => "esmeralda", "oro" => "topacio", "rojo" => "rubi", "humo" => "onix", _ => "diamante" };
            var pic = Jewels.Get("Joyas", shape + "-" + one + (_k.Metal == "Plata" ? "-plata" : "-oro"));
            if (pic == null) return null;
            var i = new Image { Source = pic, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            return i;
        }

        bool Fancy()
        {
            switch (_w.Kind)
            {
                case "internet": Dials(); return true;
                case "agua": Jug(); return true;
                case "animo": Sky(); return true;
                case "bateria": Vials(); return true;
                case "agenda": Thread(); return true;
                default: return false;
            }
        }

        static Point On(double c, double r, double degrees) { double a = degrees * Math.PI / 180; return new Point(c + Math.Sin(a) * r, c - Math.Cos(a) * r); }
        static Geometry Bow(double c, double r, double from, double to)
        {
            var g = new StreamGeometry();
            using (var x = g.Open()) { x.BeginFigure(On(c, r, from), false, false); x.ArcTo(On(c, r, to), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true, false); }
            g.Freeze(); return g;
        }
        Path Stroke(Geometry g, Brush b, double wide, bool round = true) => new Path { Data = g, Stroke = b, StrokeThickness = wide, StrokeStartLineCap = round ? PenLineCap.Round : PenLineCap.Flat, StrokeEndLineCap = round ? PenLineCap.Round : PenLineCap.Flat };
        static Brush Stops(double angle, params (string c, double at)[] all) { var g = new LinearGradientBrush { StartPoint = angle == 90 ? new Point(0, 0) : new Point(0, 0), EndPoint = angle == 90 ? new Point(0, 1) : new Point(1, 0) }; foreach (var (c, at) in all) g.GradientStops.Add(new GradientStop(C(c), at)); g.Freeze(); return g; }

        // ---------- Internet: dos relojes de velocidad ----------

        void Dials()
        {
            const double S = 116, c0 = S / 2, R = 48;
            (Grid g, Action<double> set) Dial(string name, string a, string b, string from, string to)
            {
                var c = new Canvas { Width = S, Height = S };
                c.Children.Add(new Ellipse { Width = S - 4, Height = S - 4, Margin = new Thickness(2), Fill = new RadialGradientBrush(C("#30FFFFFF"), C("#66000000")), Stroke = B(_k.Ink, .22), StrokeThickness = 1 });
                for (int i = 0; i <= 24; i++) { double q = -120 + i * 10; var p = On(c0, R - 7.5, q); var p2 = On(c0, R - (i % 6 == 0 ? 15 : 11.5), q); c.Children.Add(new System.Windows.Shapes.Line { X1 = p.X, Y1 = p.Y, X2 = p2.X, Y2 = p2.Y, Stroke = B(_k.Ink, i % 6 == 0 ? .8 : .35), StrokeThickness = i % 6 == 0 ? 1.6 : 1 }); }
                c.Children.Add(Stroke(Bow(c0, R, -120, 120), B(_k.Ink, .14), 7));
                var fill = Stroke(Bow(c0, R, -120, -119), G(from, to, 0), 7); c.Children.Add(fill);
                var hand = new Polygon { Points = new PointCollection { new Point(c0 - 2.6, c0 + 8), new Point(c0, c0 - 35), new Point(c0 + 2.6, c0 + 8) }, Fill = Ink, RenderTransform = new RotateTransform(-120, c0, c0) }; c.Children.Add(hand);
                var pin = Gem(19) ?? new Ellipse { Width = 12, Height = 12, Fill = Main }; Canvas.SetLeft(pin, c0 - 9.5); Canvas.SetTop(pin, c0 - 9.5); c.Children.Add(pin);
                var num = T("0", 16, null, true); var unit = T("KB/s", 9.5, Soft); num.TextWrapping = TextWrapping.NoWrap;
                var g = new Grid { Width = S + 6 };
                g.Children.Add(At(c, HorizontalAlignment.Center, VerticalAlignment.Top));
                g.Children.Add(M(At(W(new StackPanel(), At(num, HorizontalAlignment.Center, VerticalAlignment.Center), M(At(unit, HorizontalAlignment.Center, VerticalAlignment.Center), 0, -3, 0, 0), M(At(T(name, 12, B(from), true), HorizontalAlignment.Center, VerticalAlignment.Center), 0, 1, 0, 0)), HorizontalAlignment.Center, VerticalAlignment.Top), 0, 74, 0, 0));
                return (g, v =>
                {
                    bool m = v >= 1048576; num.Text = m ? (v / 1048576).ToString(v >= 104857600 ? "0" : "0.0", Es) : (v / 1024).ToString("0", Es); unit.Text = m ? "MB/s" : "KB/s";
                    // De 0 a 100 MB/s a saltos que se noten también cuando va flojo.
                    double x = Math.Clamp(Math.Log10(1 + v / 10240) / Math.Log10(1 + 104857600d / 10240), 0, 1), q = -120 + 240 * x;
                    fill.Data = Bow(c0, R, -120, Math.Max(-119, q)); ((RotateTransform)hand.RenderTransform).Angle = q;
                });
            }
            var (d, down) = Dial("↓ Bajada", null, null, _k.Accent, _k.Accent2);
            var (u, up) = Dial("↑ Subida", null, null, _k.Accent2, _k.Accent);
            _body.Children.Add(Mid(new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Child = W(new StackPanel { Orientation = Orientation.Horizontal }, M(d, 0, 0, 5, 0), M(u, 5, 0, 0, 0)) }));
            if (_demo) { down(8.4 * 1048576); up(1.2 * 1048576); return; }
            down(0); up(0);
            long r0 = -1, s0 = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); double t0 = 0;
            Every(TimeSpan.FromSeconds(2), () =>
            {
                long r = 0, s = 0;
                try
                {
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) && n.GetIPProperties().GatewayAddresses.Count > 0))
                    { var i = n.GetIPStatistics(); r += i.BytesReceived; s += i.BytesSent; }
                }
                catch (Exception ex) when (ex is NetworkInformationException || ex is PlatformNotSupportedException) { return; }
                double t = clock.Elapsed.TotalSeconds;
                if (r0 >= 0 && r >= r0 && s >= s0 && t > t0 && !WidgetRest.On) { down((r - r0) / (t - t0)); up((s - s0) / (t - t0)); }
                r0 = r; s0 = s; t0 = t;
            });
        }

        // ---------- Agua: una jarra que se llena ----------

        void Jug()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            int goal = Math.Clamp((int)Minutes("vasos", 8), 1, 16), n = _demo ? 5 : _w.Get("dia") == today ? (int)Long(_w.Get("van")) : 0;
            void Drink(int k) { Keep("dia", today); Keep("van", Math.Clamp(k, 0, goal).ToString()); Again(); }
            // El agua, de agua: solo toma el color del estilo si es azul, morado o rosa.
            var tone = C(_k.Accent); bool cool = tone.B > tone.R * .72 && tone.B >= tone.G - 12 && Math.Max(tone.R, tone.B) - tone.G > 60; string wet = cool ? _k.Accent : "#4AA8FF", wet2 = !cool ? "#A6ECFF" : C(_k.Accent2).B > C(_k.Accent2).R * .9 ? _k.Accent2 : "#F3E6FF";
            const double Wd = 96, Hd = 104;
            var glass = Geometry.Parse("M8,8 C8,3 88,3 88,8 L80,92 C79,101 17,101 16,92 Z");
            var c = new Canvas { Width = Wd, Height = Hd };
            c.Children.Add(new Path { Data = glass, Fill = Stops(0, ("#40FFFFFF", 0), ("#10FFFFFF", .25), ("#08FFFFFF", .7), ("#38FFFFFF", 1)) });
            double part = Math.Clamp(n / (double)goal, 0, 1), top = 95 - 80 * part;
            if (n > 0)
            {
                var water = new Canvas { Width = Wd, Height = Hd, Clip = Geometry.Parse("M11,10 L85,10 L77.4,91 C76,98 20,98 18.6,91 Z") };
                string y(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
                water.Children.Add(new Path { Data = Geometry.Parse($"M0,{y(top)} C16,{y(top - 7)} 30,{y(top + 6)} 48,{y(top - 1)} S80,{y(top - 6)} 96,{y(top + 2)} L96,104 L0,104 Z"), Fill = G(wet2, wet, 90), Opacity = .45 });
                water.Children.Add(new Path { Data = Geometry.Parse($"M0,{y(top + 4)} C18,{y(top + 11)} 30,{y(top - 3)} 50,{y(top + 4)} S82,{y(top + 9)} 96,{y(top + 2)} L96,104 L0,104 Z"), Fill = G(wet2, wet, 75), Opacity = .9 });
                var rn = new Random(n * 7 + 3);
                for (int i = 0; i < 4 + n; i++) { double z = 2 + rn.NextDouble() * 5, yy = top + 12 + rn.NextDouble() * Math.Max(1, 84 - top); var e = new Ellipse { Width = z, Height = z, Stroke = B("#FFFFFF", .75), StrokeThickness = .8, Fill = B("#FFFFFF", .22) }; Canvas.SetLeft(e, 20 + rn.NextDouble() * 52); Canvas.SetTop(e, yy); water.Children.Add(e); }
                c.Children.Add(water);
            }
            c.Children.Add(new Path { Data = glass, Stroke = B("#FFFFFF", .75), StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round });
            c.Children.Add(new Path { Data = Geometry.Parse("M17,16 L22,82"), Stroke = B("#FFFFFF", .55), StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            c.Children.Add(new Path { Data = Geometry.Parse("M80,18 L77,46"), Stroke = B("#FFFFFF", .3), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            var jar = Tap(c, () => Drink(n >= goal ? n : n + 1), "Un vaso más");
            var big = W(new StackPanel { Orientation = Orientation.Horizontal }, T(n.ToString(), 38, G(_k.Accent, _k.Accent2, 0), true), M(T("/ " + goal, 17, Soft, true), 5, 10, 0, 0));
            var drops = new WrapPanel { Width = 150, Margin = new Thickness(0, 3, 0, 6) };
            for (int i = 0; i < goal; i++) { int k = i; drops.Children.Add(Tap(new Path { Data = Geometry.Parse("M6,0 C9,5 12,7.6 12,11 A6,6 0 0 1 0,11 C0,7.6 3,5 6,0 Z"), Stretch = Stretch.Uniform, Width = 11, Height = 15, Margin = new Thickness(1.5), Fill = i < n ? G(wet2, wet, 90) : B(_k.Ink, .18) }, () => Drink(k + 1 == n ? k : k + 1))); }
            var side = W(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) }, T(n >= goal ? "¡Conseguido!" : "Agua de hoy", 13, n >= goal ? Main : Ink, true), M(big, 0, -5, 0, -2), drops, W(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-3, 0, 0, 0) }, Pill("− 1", () => Drink(n - 1), false, 11.5), Pill("+ 1 vaso", () => Drink(n + 1), true, 11.5)));
            _body.Children.Add(Mid(new Viewbox { Stretch = Stretch.Uniform, Child = W(new StackPanel { Orientation = Orientation.Horizontal }, jar, side) }));
            if (!_demo) Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today.ToString("yyyy-MM-dd") != today) Dispatcher.BeginInvoke(new Action(Again)); });
        }

        // ---------- Ánimo: el cielo de cada día ----------

        static readonly string[] Skies = { "Radiante", "Con sol", "Tranquila", "Con lluvia", "Con tormenta" };

        FrameworkElement Weathered(int mood, double size, bool face)
        {
            var c = new Canvas { Width = 60, Height = 60 };
            void Add(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            void SunAt(double x, double y, double r)
            {
                for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6, q = i % 2 == 0 ? 1.62 : 1.42; c.Children.Add(new System.Windows.Shapes.Line { X1 = x + Math.Cos(a) * r * 1.2, Y1 = y + Math.Sin(a) * r * 1.2, X2 = x + Math.Cos(a) * r * q, Y2 = y + Math.Sin(a) * r * q, Stroke = B("#FFD45A"), StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); }
                Add(new Ellipse { Width = r * 2, Height = r * 2, Fill = new RadialGradientBrush { GradientOrigin = new Point(.35, .3), GradientStops = { new GradientStop(C("#FFF8C8"), 0), new GradientStop(C("#FFD24A"), .6), new GradientStop(C("#FF9E3D"), 1) } } }, x - r, y - r);
            }
            void Cloud(string a, string b, double dy) => Add(new Path { Data = Geometry.Parse("M13,34 A9,9 0 0 1 12,16 A13,13 0 0 1 36,10 A11,11 0 0 1 47,34 Z"), Fill = G(a, b, 90), Stroke = B("#FFFFFF", .5), StrokeThickness = 1 }, 1, dy);
            double fy = 30;
            if (mood == 0) { SunAt(30, 30, 16); fy = 30; }
            else if (mood == 1) { SunAt(39, 21, 12); Cloud("#FFFFFF", "#D9E4FF", 15); fy = 39; }
            else if (mood == 2) { Cloud("#FFFFFF", "#C6D0EA", 9); fy = 34; }
            else if (mood == 3) { Cloud("#DCE6FA", "#8FA3CC", 3); foreach (var (x, y) in new[] { (15d, 41d), (27, 46), (39, 41) }) Add(new Path { Data = Geometry.Parse("M4,0 C6,4 8,6 8,9 A4,4 0 0 1 0,9 C0,6 2,4 4,0 Z"), Fill = G("#A8E0FF", "#4A9BFF", 90) }, x, y); fy = 28; }
            else { Cloud("#A9A6C8", "#5A5580", 3); Add(new Path { Data = Geometry.Parse("M10,0 L0,13 L7,13 L4,25 L17,9 L9,9 L14,0 Z"), Fill = G("#FFF3A0", "#FFB52A", 90), Stroke = B("#7A4A00", .5), StrokeThickness = .6 }, 22, 35); fy = 27; }
            if (face)
            {
                var ink = B(mood == 4 ? "#FFFFFF" : "#4A2A45"); double cx = mood == 0 ? 30 : 29;
                foreach (double x in new[] { -6.5, 6.5 })
                {
                    if (mood == 0) Add(new Path { Data = Geometry.Parse("M0,3 Q2.4,-1 4.8,3"), Stroke = ink, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, cx + x - 2.4, fy - 4);
                    else Add(new Ellipse { Width = 3.6, Height = 4.4, Fill = ink }, cx + x - 1.8, fy - 4);
                    Add(new Ellipse { Width = 5, Height = 3, Fill = B("#FF8FAE", .8) }, cx + x * 1.65 - 2.5, fy + 1.4);
                }
                Add(new Path { Data = Geometry.Parse(mood switch { 0 => "M0,0 Q5,7 10,0 Z", 1 => "M0,0 Q5,5 10,0", 2 => "M1,1 L9,1", 3 => "M1,3 Q5,-1 9,3", _ => "M1,4 Q5,-2 9,4" }), Stroke = ink, Fill = mood == 0 ? ink : null, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }, cx - 5, fy + 1.6);
            }
            return new Viewbox { Width = size, Height = size, Child = c };
        }

        void Sky()
        {
            var today = _demo ? new DateTime(2026, 12, 24) : DateTime.Today;
            string K(DateTime d) => d.ToString("yyyy-MM-dd");
            int Of(DateTime d) { if (_demo) return new[] { 0, 1, 3, 2, 1, 4, 1 }[(int)(today - d).TotalDays % 7]; var l = _w.Lines.FirstOrDefault(x => x.Text.StartsWith(K(d) + "=")); return l == null ? -1 : Math.Clamp((int)Long(l.Text[11..]), 0, 4); }
            int now = Of(today);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < 5; i++)
            {
                int m = i;
                var one = new Border { CornerRadius = new CornerRadius(13), Padding = new Thickness(3), Margin = new Thickness(1.5, 0, 1.5, 0), Background = i == now ? B(_k.Accent, .34) : B(_k.Ink, .07), BorderBrush = i == now ? Main : Brushes.Transparent, BorderThickness = new Thickness(1.4), Child = Weathered(i, 31, false), Opacity = i == now || now < 0 ? 1 : .78 };
                row.Children.Add(Tap(one, () => Lines(a => { a.RemoveAll(x => x.Text.StartsWith(K(today) + "=")); a.Add(new WidgetLine { Text = K(today) + "=" + m }); if (a.Count > 400) a.RemoveAt(0); }), Moods[i]));
            }
            var top = W(new StackPanel { Orientation = Orientation.Horizontal }, Weathered(now < 0 ? 2 : now, 84, true), M(W(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, T(now < 0 ? "¿Cómo está tu cielo?" : "Hoy", 12.5, Soft), M(T(now < 0 ? "Elige uno" : Skies[now], 21, G(_k.Accent, _k.Accent2, 0), true), 0, -2, 0, 7), row), 10, 0, 0, 0));
            // La semana, como una línea que sube y baja.
            const double Wd = 306, H = 56;
            var c = new Canvas { Width = Wd, Height = H + 17, Margin = new Thickness(0, 6, 0, 0) };
            var dots = Enumerable.Range(0, 7).Select(i => (x: 22 + i * (Wd - 44) / 6, d: today.AddDays(i - 6), m: Of(today.AddDays(i - 6)))).ToList();
            var has = dots.Where(p => p.m >= 0).Select(p => new Point(p.x, 10 + p.m * (H - 20) / 4)).ToList();
            if (has.Count > 1)
            {
                var f = new PathFigure { StartPoint = has[0] };
                for (int i = 1; i < has.Count; i++) { double mid = (has[i - 1].X + has[i].X) / 2; f.Segments.Add(new BezierSegment(new Point(mid, has[i - 1].Y), new Point(mid, has[i].Y), has[i], true)); }
                c.Children.Add(Stroke(new PathGeometry(new[] { f }), G(_k.Accent, _k.Accent2, 0), 3));
            }
            int g = 0;
            foreach (var p in dots)
            {
                var word = T(L.Week()[((int)p.d.DayOfWeek + 6) % 7], 11, p.d == today ? Main : Soft, true); word.Width = 20; word.TextAlignment = TextAlignment.Center; Canvas.SetLeft(word, p.x - 10); Canvas.SetTop(word, H + 1); c.Children.Add(word);
                FrameworkElement e = p.m < 0 ? new Ellipse { Width = 5, Height = 5, Fill = B(_k.Ink, .3) } : Gem(p.d == today ? 21 : 16, g++) ?? new Ellipse { Width = 11, Height = 11, Fill = Main };
                double r = e.Width / 2; Canvas.SetLeft(e, p.x - r); Canvas.SetTop(e, (p.m < 0 ? H / 2 : 10 + p.m * (H - 20) / 4) - r); c.Children.Add(e);
            }
            _body.Children.Add(Mid(new Viewbox { Stretch = Stretch.Uniform, Child = W(new StackPanel(), Mid(top), c) }));
            if (!_demo && _tick == null) Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today != today) Dispatcher.BeginInvoke(new Action(Again)); });
        }

        // ---------- Batería: frasquitos de líquido ----------

        void Vials()
        {
            void Show(List<(string name, int percent, bool plug)> all, string empty)
            {
                _body.Children.Clear();
                if (all.Count == 0) { var t = T(empty, 13, Soft); t.TextAlignment = TextAlignment.Center; _body.Children.Add(Mid(t)); return; }
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var (name, percent, plug) in all.Take(5))
                {
                    bool low = percent <= 15 && !plug; string a = low ? "#FF8A8A" : _k.Accent, b = low ? "#E0203A" : _k.Accent2;
                    const double H = 78; double fill = (H - 8) * Math.Clamp(percent, 4, 100) / 100;
                    var g = new Grid { Width = 42, Height = H + 10 };
                    g.Children.Add(At(new Border { Width = 18, Height = 9, CornerRadius = new CornerRadius(4, 4, 1, 1), Background = _k.Metal == "Plata" ? Stops(0, ("#8E94A8", 0), ("#FFFFFF", .4), ("#6C7288", 1)) : Stops(0, ("#8F5A10", 0), ("#FFF3C4", .4), ("#8F5A10", 1)) }, HorizontalAlignment.Center, VerticalAlignment.Top));
                    g.Children.Add(At(new Border { Width = 40, Height = H, CornerRadius = new CornerRadius(17), Background = Stops(0, ("#44FFFFFF", 0), ("#10FFFFFF", .35), ("#30FFFFFF", 1)) }, HorizontalAlignment.Center, VerticalAlignment.Bottom));
                    var well = new Grid { Width = 34, Height = H - 6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3), Clip = new RectangleGeometry(new Rect(0, 0, 34, H - 6), 14, 14) };
                    well.Children.Add(At(new Border { Height = fill, Background = G(a, b, 90) }, HorizontalAlignment.Stretch, VerticalAlignment.Bottom));
                    well.Children.Add(M(At(new Ellipse { Height = 9, Fill = B("#FFFFFF", .5) }, HorizontalAlignment.Stretch, VerticalAlignment.Bottom), 1, 0, 1, Math.Max(0, fill - 5)));
                    foreach (var (x, y, z) in new[] { (9d, .2, 4d), (21, .42, 5.5), (12, .62, 3.2) }) if (fill > 24) well.Children.Add(M(At(new Ellipse { Width = z, Height = z, Fill = B("#FFFFFF", .4) }, HorizontalAlignment.Left, VerticalAlignment.Bottom), x, 0, 0, fill * y));
                    g.Children.Add(well);
                    g.Children.Add(At(new Border { Width = 40, Height = H, CornerRadius = new CornerRadius(17), BorderBrush = B("#FFFFFF", .7), BorderThickness = new Thickness(1.6) }, HorizontalAlignment.Center, VerticalAlignment.Bottom));
                    g.Children.Add(M(At(new Border { Width = 4, Height = H * .6, CornerRadius = new CornerRadius(2), Background = B("#FFFFFF", .6) }, HorizontalAlignment.Left, VerticalAlignment.Center), 8, 6, 0, 0));
                    if (plug) g.Children.Add(M(Mid(new Path { Data = Geometry.Parse("M7,0 L0,9 L5,9 L3,16 L11,6 L6,6 Z"), Fill = Brushes.White, Stretch = Stretch.Uniform, Height = 26, Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = .7 } }), 0, 10, 0, 0));
                    var label = T(name, 11.5, Soft); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis; label.MaxWidth = 84; label.ToolTip = name;
                    row.Children.Add(W(new StackPanel { Margin = new Thickness(11, 0, 11, 0) }, At(g, HorizontalAlignment.Center, VerticalAlignment.Center), M(At(T(percent + " %", 17, B(a), true), HorizontalAlignment.Center, VerticalAlignment.Center), 0, 3, 0, -1), At(label, HorizontalAlignment.Center, VerticalAlignment.Center)));
                }
                _body.Children.Add(Mid(new Viewbox { Stretch = Stretch.Uniform, Child = row }));
            }
            if (_demo) { Show(new List<(string, int, bool)> { ("Portátil", 82, true), ("Auriculares", 45, false), ("Ratón", 68, false) }, ""); return; }
            bool asking = false;
            async void Look()
            {
                if (asking) return;
                asking = true;
                List<(string, int, bool)> all = null;
                try
                {
                    all = await Task.Run(() =>
                    {
                        var l = new List<(string, int, bool)>();
                        if (GetSystemPowerStatus(out var p) && p.Percent <= 100 && (p.Flag & 128) == 0) l.Add((L.T("Este equipo"), p.Percent, p.Line == 1));
                        l.AddRange(Gadgets.Batteries());
                        return l;
                    });
                }
                catch (Exception ex) when (ex is ExternalException || ex is DllNotFoundException || ex is EntryPointNotFoundException) { all = new List<(string, int, bool)>(); }
                finally { asking = false; }
                Show(all, "Este PC va enchufado y no veo aparatos que digan su batería. Salen los Bluetooth y los mandos de Xbox.");
            }
            Every(TimeSpan.FromMinutes(2), Look);
        }

        // ---------- Agenda: un collar con una piedra por cita ----------

        void Thread()
        {
            var now = _demo ? new DateTime(2026, 12, 24, 11, 0, 0) : DateTime.Now;
            var items = _demo ? new List<WidgetLine> { new WidgetLine { Text = "Desayuno con amigas", When = now.Date.AddHours(9.5) }, new WidgetLine { Text = "Dentista", When = now.Date.AddHours(12) }, new WidgetLine { Text = "Cena en familia", When = now.Date.AddHours(21) } }
                : _w.Lines.Where(l => l.When?.Date >= now.Date).OrderBy(l => l.When).Take(14).ToList();
            var next = items.FirstOrDefault(l => l.When >= now);
            var list = new StackPanel();
            int n = 0;
            foreach (var l in items)
            {
                bool past = l.When < now, star = l == next;
                var when = l.When.Value; string day = when.Date == now.Date ? "" : when.Date == now.Date.AddDays(1) ? L.T("Mañana") + " · " : when.ToString("d MMM", Es) + " · ";
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(new Border { Width = 2.4, HorizontalAlignment = HorizontalAlignment.Center, Background = _k.Metal == "Plata" ? B("#C9CEDE", .8) : B("#E8B84A", .85), Margin = new Thickness(0, n == 0 ? 18 : 0, 0, n == items.Count - 1 ? 18 : 0) });
                var bead = Gem(star ? 27 : 19, n, star ? "talla" : "redonda") ?? new Ellipse { Width = 13, Height = 13, Fill = Main }; bead.HorizontalAlignment = HorizontalAlignment.Center; bead.Opacity = past ? .5 : 1; g.Children.Add(bead);
                string left = ""; if (star) { var t = when - now; left = "  ·  " + (t.TotalMinutes < 60 ? L.F("en {0} min", Math.Max(1, (int)Math.Ceiling(t.TotalMinutes))) : t.TotalHours < 24 ? L.F("en {0} h", (int)Math.Round(t.TotalHours)) : L.F("en {0} días", (int)Math.Round(t.TotalDays))); }
                var words = W(new StackPanel(), T(day + when.ToString("H:mm") + left, 11.5, past ? Soft : Main, true), T(l.Text, star ? 16 : 14, past ? Soft : Ink, star));
                var x = Tap(M(T("×", 14, B(_k.Ink, .45)), 8, 0, 0, 0), () => Lines(a => a.Remove(l)), "Quitar"); DockPanel.SetDock(x, Dock.Right);
                var box = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(11, 5, 9, 6), Margin = new Thickness(4, 3, 0, 3), Background = star ? B(_k.Accent, .24) : B(_k.Ink, .07), BorderBrush = star ? B(_k.Accent, .8) : Brushes.Transparent, BorderThickness = new Thickness(1), Child = W(new DockPanel(), x, words) };
                SetColumn(box, 1); g.Children.Add(box); list.Children.Add(g); n++;
            }
            if (items.Count == 0) list.Children.Add(T("Nada para hoy. Pulsa + y escribe, por ejemplo:\n17:00 Peluquería\n28/12 12:00 Médico", 13, Soft));
            Listed(Up(now.ToString(L.T("dddd d 'de' MMMM"), Es)), list, () => Ask(list, "Hora y qué: 17:00 Peluquería. Otro día: 28/12 12:00 Médico", s =>
            {
                var l = Parse(s, DateTime.Now);
                if (l.When == null) l.When = DateTime.Today.AddHours(DateTime.Now.Hour).AddMinutes(DateTime.Now.Minute);
                Lines(a => { a.RemoveAll(o => o.When < DateTime.Today.AddDays(-30)); a.Add(l); });
            }));
            if (!_demo && _tick == null) { var made = DateTime.Now; Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Now - made < TimeSpan.FromMinutes(5) || _body.IsKeyboardFocusWithin) return; made = DateTime.Now; _body.Children.Clear(); Draw(); }); }
        }

        // ---------- Reloj gigante, sin nada detrás ----------

        public static readonly string[] ClockShapes = { "Todo seguido", "Hora arriba, minutos abajo", "Escrito a mano" };
        public static readonly string[] ClockColours = { "Blanco", "Crema", "Los del estilo", "Rosa", "Lila", "Dorado", "Negro" };
        public static readonly string[] ClockDates = { "Entera", "Con números", "Sin fecha" };

        void Giant()
        {
            string shape = _w.Get("forma", ClockShapes[0]), dates = _w.Get("fecha", ClockDates[0]); bool secs = _w.Get("segundos") == "Sí", hand = shape == ClockShapes[2], two = shape == ClockShapes[1];
            var (a, b) = _w.Get("color", ClockColours[0]) switch { "Crema" => ("#FFF8E1", "#F3E7C6"), "Los del estilo" => (_k.Accent, _k.Accent2), "Rosa" => ("#FF9CCB", "#FF5FA8"), "Lila" => ("#D9C2FF", "#A884FF"), "Dorado" => ("#FFEBA8", "#E0A83A"), "Negro" => ("#1A1620", "#000000"), _ => ("#FFFFFF", "#E6E6EE") };
            var font = Jewels.Font(hand ? "PS Mano" : "PS Numeros");
            TextBlock N(double size, double fade = 1) { var t = new TextBlock { FontFamily = font, FontSize = size, Foreground = hand ? B(a, fade) : new LinearGradientBrush(C(a), C(b), 90) { Opacity = fade }, TextWrapping = TextWrapping.NoWrap, HorizontalAlignment = HorizontalAlignment.Center, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }; return t; }
            FrameworkElement all; Action<DateTime> set;
            string Day(DateTime n) => dates == ClockDates[1] ? n.ToString("dd/MM/yy", CultureInfo.InvariantCulture) : L.Culture.TwoLetterISOLanguageName == "es" ? n.ToString("d 'de' MMMM 'del' yyyy", Es) : n.ToString("D", Es);
            if (hand)
            {
                var day = N(92); var time = N(150); var sec = N(62); sec.VerticalAlignment = VerticalAlignment.Bottom; var date = N(44);
                day.LineHeight = 84; time.LineHeight = 132; date.LineHeight = 52; day.HorizontalAlignment = HorizontalAlignment.Left;
                all = W(new StackPanel { RenderTransform = new RotateTransform(-4) }, M(day, 16, 0, 0, 0), W(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }, time, M(sec, 12, 0, 0, 16)), dates == ClockDates[2] ? null : M(date, 0, 2, 0, 0));
                sec.Visibility = _w.Get("segundos", "Sí") == "Sí" ? Visibility.Visible : Visibility.Collapsed; secs = sec.IsVisible || sec.Visibility == Visibility.Visible;
                set = n => { day.Text = Up(n.ToString("dddd", Es)); time.Text = n.ToString("H:mm", CultureInfo.InvariantCulture); sec.Text = n.ToString("ss"); date.Text = Day(n); };
            }
            else if (two)
            {
                var h = N(210); var m = N(210, .72); var date = N(33); h.LineHeight = m.LineHeight = 158; date.LineHeight = 40;
                all = W(new StackPanel(), h, m, dates == ClockDates[2] ? null : M(date, 0, -14, 0, 0));
                set = n => { h.Text = n.ToString("HH"); m.Text = n.ToString("mm"); date.Text = Day(n); };
            }
            else
            {
                var t = N(220); var date = N(42); t.LineHeight = 172; date.LineHeight = 50; if (secs) t.FontSize = 160;
                all = W(new StackPanel(), t, dates == ClockDates[2] ? null : M(date, 0, 8, 0, 0));
                set = n => { t.Text = n.ToString(secs ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture); date.Text = Day(n); };
            }
            bool dark = _w.Get("color") == "Negro";
            all.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = dark ? .55 : .6, Color = dark ? Colors.White : Colors.Black };
            _body.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = new Border { Padding = hand ? new Thickness(34, 20, 34, 20) : new Thickness(14, 16, 14, 16), Child = all, Background = Brushes.Transparent } });
            var last = "";
            Every(TimeSpan.FromSeconds(1), () => { var n = _demo ? new DateTime(2026, 12, 25, 20, 45, 16) : DateTime.Now; string k = n.ToString(secs ? "yyyyMMddHHmmss" : "yyyyMMddHHmm"); if (k == last) return; last = k; set(n); });
        }

        // ---------- La papelera grande ----------

        static readonly string[] _bins = { "La del tema puesto", "A juego con los widgets", "Dorada", "Plata", "Rosa", "Morada", "Azul", "Verde", "Roja", "Negra" };
        static string[] _allBins;
        /// <summary>Las de siempre y, detrás, cualquier pareja «Nombre-vacia» y «Nombre-llena» que haya en la carpeta Papeleras.</summary>
        public static string[] BinNames => _allBins ??= _bins.Concat(OwnBins()).ToArray();
        static string[] OwnBins()
        {
            try { return Directory.GetFiles(System.IO.Path.Combine(AppContext.BaseDirectory, "Papeleras"), "*-vacia.png").Select(x => System.IO.Path.GetFileName(x)[..^10]).Where(x => !_bins.Contains(x, StringComparer.OrdinalIgnoreCase)).OrderBy(x => x, StringComparer.CurrentCulture).ToArray(); }
            catch (Exception ex) when (Packs.IsFileError(ex)) { return Array.Empty<string>(); }
        }
        public static readonly string[] BinWords = { "Cuántas cosas hay", "Solo el nombre", "Nada" };
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct BinInfo { public int Size; public long Bytes; public long Count; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string root, ref BinInfo info);

        string BinColour()
        {
            string s = _w.Get("cual", BinNames[0]);
            if (Array.IndexOf(BinNames, s) > 1) return Array.IndexOf(_bins, s) > 1 ? s.ToLowerInvariant() : s;
            var c = C(_k.Accent); double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
            if (max - min < 34) return "plata";
            double q = max == c.R ? (c.G - c.B) / (max - min) * 60 : max == c.G ? 120 + (c.B - c.R) / (max - min) * 60 : 240 + (c.R - c.G) / (max - min) * 60; q = (q + 360) % 360;
            return q < 14 || q > 352 ? "roja" : q < 70 ? "dorada" : q < 185 ? "verde" : q < 245 ? "azul" : q < 295 ? "morada" : "rosa";
        }

        /// <summary>El icono de papelera que tiene puesto Windows ahora, el del tema. null si no es un archivo suelto.</summary>
        static string ThemeBinFile(bool full)
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon");
                string v = Environment.ExpandEnvironmentVariables(k?.GetValue(full ? "full" : "empty") as string ?? "").Trim('"'); int cut = v.LastIndexOf(','); if (cut > 2) v = v[..cut].Trim('"');
                return v.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(v) ? v : null;
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is ArgumentException || ex is System.Security.SecurityException) { return null; }
        }

        static BitmapSource ThemeBin(bool full)
        {
            try
            {
                string v = ThemeBinFile(full); if (v == null) return null;
                // Dentro de un .ico hay varios dibujos: el más grande y, de esos, el de más colores.
                byte[] all = File.ReadAllBytes(v); int n = all.Length > 6 ? BitConverter.ToUInt16(all, 4) : 0, best = -1; long score = -1;
                for (int i = 0; i < n && 6 + 16 * i + 16 <= all.Length; i++) { int q = 6 + 16 * i; long z = (all[q] == 0 ? 256 : all[q]) * 1000L + BitConverter.ToUInt16(all, q + 6); if (z > score) { score = z; best = q; } }
                if (best < 0) return null;
                int size = BitConverter.ToInt32(all, best + 8), at = BitConverter.ToInt32(all, best + 12); if (size <= 0 || at < 0 || at + size > all.Length) return null;
                var one = new MemoryStream(); one.Write(new byte[] { 0, 0, 1, 0, 1, 0 }); one.Write(all, best, 12); one.Write(BitConverter.GetBytes(22)); one.Write(all, at, size); one.Position = 0;
                var b = BitmapDecoder.Create(one, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]; b.Freeze(); return b;
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is NotSupportedException || ex is InvalidOperationException || ex is COMException || ex is ArgumentException || ex is System.Security.SecurityException) { return null; }
        }

        static void OpenBin()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || Packs.IsFileError(ex) || ex is InvalidOperationException) { MessageBox.Show(L.F("No se ha podido abrir:\n{0}", ex.Message), "Personal Studio"); }
        }

        void Bin()
        {
            var pic = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            string words = _w.Get("debajo", BinWords[0]);
            var label = T("Papelera", 17, Brushes.White, true); label.HorizontalAlignment = HorizontalAlignment.Center; label.TextWrapping = TextWrapping.NoWrap; label.Margin = new Thickness(0, 2, 0, 4); label.FontSize = 17 * Math.Clamp(Math.Min(_w.W / 260, _w.H / 290), .6, 3);
            label.Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = .95 };
            var d = new DockPanel(); DockPanel.SetDock(label, Dock.Bottom);
            if (words == BinWords[2]) label.Visibility = Visibility.Collapsed;
            // Al pasar por encima se anima un poquito, para que se note que se puede pulsar.
            var grow = new ScaleTransform(1, 1); pic.RenderTransform = grow; pic.RenderTransformOrigin = new Point(.5, .9);
            var box = Tap(W(d, label, M(pic, 6, 6, 6, 0)), OpenBin, "Abrir la papelera");
            if (!_demo) { box.MouseEnter += (s, e) => grow.ScaleX = grow.ScaleY = 1.04; box.MouseLeave += (s, e) => grow.ScaleX = grow.ScaleY = 1; }
            _body.Children.Add(box);
            long shown = -2; string colour = BinColour(); bool mine = !_demo && Array.IndexOf(BinNames, _w.Get("cual", BinNames[0])) <= 0; string worn = null;
            string Worn() => mine ? ThemeBinFile(false) + "|" + ThemeBinFile(true) : "";
            void Show(long n)
            {
                // Al cambiar de tema en el PC, cambia también esta papelera sin tener que tocar nada.
                string now = Worn(); bool other = now != worn; worn = now;
                if (n == shown && !other) return;
                bool was = shown > 0, first = shown == -2 || other; shown = n;
                if (first || was != n > 0) pic.Source = (mine ? ThemeBin(n > 0) : null) ?? Jewels.Get("Papeleras", colour + (n > 0 ? "-llena" : "-vacia"));
                if (words == BinWords[0]) label.Text = n <= 0 ? L.T("Papelera vacía") : n == 1 ? L.T("1 cosa dentro") : L.F("{0} cosas dentro", n.ToString("N0", Es));
            }
            if (_demo) { Show(12); return; }
            Show(0);
            bool asking = false;
            async void Look()
            {
                if (asking || WidgetRest.On) return;
                asking = true; long n = Math.Max(0, shown);
                try { n = await Task.Run(() => { var i = new BinInfo { Size = Marshal.SizeOf<BinInfo>() }; return SHQueryRecycleBinW(null, ref i) == 0 ? i.Count : 0; }); }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { }
                finally { asking = false; }
                Show(n);
            }
            Every(TimeSpan.FromSeconds(4), Look);
        }
    }
}
