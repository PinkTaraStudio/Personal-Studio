using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace IconStudio
{
    public sealed partial class WidgetFace
    {
        /// <summary>Dibujos sueltos, sin cristal ni marco.</summary>
        public static bool Bare(string kind) => kind is "gif" or "gigante" or "papelera" || kind.StartsWith("d_");

        void Keep(string key, string value) { _w.Set[key] = value; _change?.Invoke(w => w.Set[key] = value); }
        void Again() { _timer.Stop(); _tick = null; _body.Children.Clear(); Draw(); if (_tick != null && IsLoaded) _timer.Start(); }
        Brush OnMain => B(Dark(_k.Accent) ? "#FFFFFF" : "#15101A");
        static long Long(string s) => long.TryParse(s, out long n) ? n : 0;
        static FrameworkElement Mid(FrameworkElement e) => At(e, HorizontalAlignment.Center, VerticalAlignment.Center);

        Border Pill(string text, Action a, bool on = false, double size = 13, string tip = null)
        {
            var b = new Border { CornerRadius = new CornerRadius(10), Background = on ? Main : B(_k.Ink, .1), Padding = new Thickness(11, 5, 11, 6), Margin = new Thickness(3), Cursor = Cursors.Hand, ToolTip = L.T(tip), Child = Mid(T(text, size, on ? OnMain : Ink, true)) };
            b.MouseLeftButtonUp += (s, e) => { if (_demo) return; e.Handled = true; a(); };
            return b;
        }

        static void Bell(string file)
        {
            try { if (File.Exists(file)) { new System.Media.SoundPlayer(file).Play(); return; } } catch (Exception ex) when (Packs.IsFileError(ex) || ex is InvalidOperationException || ex is TimeoutException) { }
            System.Media.SystemSounds.Exclamation.Play();
        }

        /// <summary>Un arco de 0 a 1, empezando arriba.</summary>
        static Geometry Arc(double r, double part, double c)
        {
            part = Math.Clamp(part, 0, .9999);
            double a = part * 2 * Math.PI;
            var g = new StreamGeometry();
            using (var x = g.Open()) { x.BeginFigure(new Point(c, c - r), false, false); if (part > 0) x.ArcTo(new Point(c + Math.Sin(a) * r, c - Math.Cos(a) * r), new Size(r, r), 0, part > .5, SweepDirection.Clockwise, true, false); }
            g.Freeze();
            return g;
        }

        static string Span(double seconds) { var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds))); return t.TotalHours >= 1 ? ((int)t.TotalHours) + t.ToString(@"\:mm\:ss") : t.ToString(@"mm\:ss"); }

        bool More()
        {
            if (_k.Rich && Fancy()) return true;
            switch (_w.Kind)
            {
                case "gigante": Giant(); return true;
                case "papelera": Bin(); return true;
                case "pomodoro": Pomodoro(); return true;
                case "crono": Watch(); return true;
                case "agenda": Agenda(); return true;
                case "agua": Water(); return true;
                case "luna": MoonNow(); return true;
                case "mundo": World(); return true;
                case "bateria": Battery(); return true;
                case "discos": Disks(); return true;
                case "internet": Speed(); return true;
                case "calculadora": Calculator(); return true;
                case "webs": Sites(); return true;
                case "carpetas": Folders(); return true;
                case "animo": Mood(); return true;
                case "sol": Sun(); return true;
                case "paleta": Colours(); return true;
                case "gif": Gif(); return true;
                default: if (_w.Kind.StartsWith("d_")) { Sprite(); return true; } return false;
            }
        }

        // ---------- Pomodoro ----------

        double Minutes(string key, double usual) => double.TryParse(_w.Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && n > 0 && n <= 600 ? n : usual;

        void Pomodoro()
        {
            string stage = _w.Get("fase", "Concentración");
            double Full(string s) => 60 * (s == "Descanso" ? Minutes("descanso", 5) : s == "Descanso largo" ? Minutes("largo", 15) : Minutes("trabajo", 25));
            long end = Long(_w.Get("fin"));
            double left = _demo ? 1122 : end > 0 ? (end - DateTime.UtcNow.Ticks) / 1e7 : double.TryParse(_w.Get("queda"), NumberStyles.Float, CultureInfo.InvariantCulture, out double q) ? q : Full(stage);
            int done = (int)Long(_w.Get("hechos"));
            const double R = 82, S = 184;
            var c = new Grid { Width = S, Height = S };
            c.Children.Add(new Ellipse { Width = R * 2 + 11, Height = R * 2 + 11, Stroke = B(_k.Ink, .12), StrokeThickness = 11 });
            var arc = new System.Windows.Shapes.Path { Stroke = G(_k.Accent, _k.Accent2), StrokeThickness = 11, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            c.Children.Add(arc);
            var time = T("", 38, null, true);
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 5) };
            for (int i = 0; i < 4; i++) dots.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new Thickness(3), Stroke = Main, StrokeThickness = 1.4, Fill = i < done % 4 || (_demo && i < 2) ? Main : Brushes.Transparent });
            bool run = end > 0;
            void Go() { if (run) { Keep("queda", Math.Max(1, (Long(_w.Get("fin")) - DateTime.UtcNow.Ticks) / 1e7).ToString("0", CultureInfo.InvariantCulture)); Keep("fin", "0"); } else Keep("fin", DateTime.UtcNow.AddSeconds(left).Ticks.ToString()); Again(); }
            void Back() { Keep("fin", "0"); Keep("queda", ""); Keep("fase", "Concentración"); Again(); }
            var buttons = Mid(W(new StackPanel { Orientation = Orientation.Horizontal }, Pill(run ? "Pausa" : "Empezar", Go, true, 12), Pill("↺", Back, false, 12, "Empezar de cero")));
            time.HorizontalAlignment = HorizontalAlignment.Center;
            c.Children.Add(Mid(W(new StackPanel(), At(T(stage, 12, Main, true), HorizontalAlignment.Center, VerticalAlignment.Center), M(time, 0, -4, 0, -2), dots, buttons)));
            _body.Children.Add(Mid(c));
            void Show(double s) { time.Text = Span(s); arc.Data = Arc(R, s / Full(stage), S / 2); }
            Show(left);
            if (!run || _demo) return;
            Every(TimeSpan.FromSeconds(1), () =>
            {
                double s = (Long(_w.Get("fin")) - DateTime.UtcNow.Ticks) / 1e7;
                if (s > 0) { Show(s); return; }
                bool worked = stage == "Concentración";
                if (worked) Keep("hechos", (++done).ToString());
                string next = worked ? (done % 4 == 0 ? "Descanso largo" : "Descanso") : "Concentración";
                Bell(_w.Get("sonido"));
                Keep("fase", next); Keep("queda", "");
                // Si el PC ha estado apagado, no sigue solo: espera a que pulses.
                Keep("fin", s < -90 ? "0" : DateTime.UtcNow.AddSeconds(Full(next)).Ticks.ToString());
                Dispatcher.BeginInvoke(new Action(Again));
            });
        }

        // ---------- Cronómetro y temporizador ----------

        void Watch()
        {
            bool timer = _w.Get("modo") == "temporizador";
            long from = Long(_w.Get("desde")), end = Long(_w.Get("fin"));
            double kept = double.TryParse(_w.Get("lleva"), NumberStyles.Float, CultureInfo.InvariantCulture, out double k) ? k : 0, full = Minutes("minutos", 10) * 60;
            bool rang = _w.Get("suena") == "si";
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            tabs.Children.Add(Pill("Cronómetro", () => { Keep("modo", ""); Again(); }, !timer, 12));
            tabs.Children.Add(Pill("Temporizador", () => { Keep("modo", "temporizador"); Again(); }, timer, 12));
            var time = T("", 42, G(_k.Accent, _k.Accent2, 0), true);
            time.HorizontalAlignment = HorizontalAlignment.Center;
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            bool run = timer ? end > 0 : from > 0;
            string N(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);
            double Left() => end > 0 ? (end - DateTime.UtcNow.Ticks) / 1e7 : double.TryParse(_w.Get("queda"), NumberStyles.Float, CultureInfo.InvariantCulture, out double q) ? q : full;
            if (timer)
            {
                if (rang) row.Children.Add(Pill("Parar la alarma", () => { Keep("suena", ""); Again(); }, true, 12));
                else
                {
                    row.Children.Add(Pill(run ? "Pausa" : "Empezar", () => { if (run) { Keep("queda", N(Math.Max(1, Left()))); Keep("fin", "0"); } else Keep("fin", DateTime.UtcNow.AddSeconds(Left()).Ticks.ToString()); Again(); }, true, 12));
                    if (!run) foreach (var (t, d) in new[] { ("−1", -1), ("+1", 1), ("+5", 5) }) { int add = d; row.Children.Add(Pill(t, () => { Keep("minutos", N(Math.Clamp(full / 60 + add, 1, 600))); Keep("queda", ""); Again(); }, false, 12, "Minutos")); }
                    row.Children.Add(Pill("↺", () => { Keep("fin", "0"); Keep("queda", ""); Again(); }, false, 12, "Empezar de cero"));
                }
            }
            else
            {
                row.Children.Add(Pill(run ? "Pausa" : kept > 0 ? "Seguir" : "Empezar", () => { if (run) { Keep("lleva", N(kept + (DateTime.UtcNow.Ticks - from) / 1e7)); Keep("desde", "0"); } else Keep("desde", DateTime.UtcNow.Ticks.ToString()); Again(); }, true, 12));
                row.Children.Add(Pill("↺", () => { Keep("lleva", "0"); Keep("desde", "0"); Again(); }, false, 12, "A cero"));
            }
            string note = _w.Get("texto");
            _body.Children.Add(Mid(W(new StackPanel(), tabs, M(time, 0, -1, 0, 1), rang ? At(T(note.Length > 0 ? note : "¡Tiempo!", 13, Main, true), HorizontalAlignment.Center, VerticalAlignment.Center) : null, row)));
            void Show() => time.Text = _demo ? "12:34" : timer ? rang ? "00:00" : Span(Left()) : Span(Math.Floor(kept + (run ? (DateTime.UtcNow.Ticks - from) / 1e7 : 0)));
            Show();
            if (_demo || (!run && !rang)) return;
            int n = 0;
            if (rang) { Every(TimeSpan.FromSeconds(4), () => { if (n++ < 15) Bell(_w.Get("sonido")); else { Keep("suena", ""); Dispatcher.BeginInvoke(new Action(Again)); } }); return; }
            Every(TimeSpan.FromSeconds(1), () =>
            {
                Show();
                if (!timer || Left() > 0) return;
                Keep("fin", "0"); Keep("queda", ""); Keep("suena", "si");
                Dispatcher.BeginInvoke(new Action(Again));
            });
        }

        // ---------- Agenda del día ----------

        void Agenda()
        {
            var now = _demo ? new DateTime(2026, 12, 24, 11, 0, 0) : DateTime.Now;
            var items = _demo ? new List<WidgetLine> { new WidgetLine { Text = "Desayuno con amigas", When = now.Date.AddHours(9.5) }, new WidgetLine { Text = "Dentista", When = now.Date.AddHours(12) }, new WidgetLine { Text = "Cena en familia", When = now.Date.AddHours(21) } }
                : _w.Lines.Where(l => l.When?.Date >= now.Date).OrderBy(l => l.When).ToList();
            var list = new StackPanel();
            void Group(string name, IEnumerable<WidgetLine> of)
            {
                var all = of.ToList();
                if (all.Count == 0) return;
                if (name != null) list.Children.Add(M(T(name, 12, Main, true), 0, 4, 0, 5));
                foreach (var l in all)
                {
                    bool past = l.When < now;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                    var hour = T(l.When.Value.ToString("HH:mm"), 13, past ? Soft : Main, true); hour.Width = 46;
                    var bar = new Border { Width = 3, CornerRadius = new CornerRadius(2), Background = past ? B(_k.Ink, .2) : Main, Margin = new Thickness(0, 1, 10, 1) };
                    var x = Tap(T("×", 14, B(_k.Ink, .4)), () => Lines(a => a.Remove(l)), "Quitar");
                    DockPanel.SetDock(hour, Dock.Left); DockPanel.SetDock(bar, Dock.Left); DockPanel.SetDock(x, Dock.Right);
                    list.Children.Add(W(row, hour, bar, x, T(l.Text, 14, past ? Soft : Ink)));
                }
            }
            Group(null, items.Where(l => l.When.Value.Date == now.Date));
            Group("Mañana", items.Where(l => l.When.Value.Date == now.Date.AddDays(1)));
            Group("Más adelante", items.Where(l => l.When.Value.Date > now.Date.AddDays(1)).Take(6).Select(l => l));
            if (items.Count == 0) list.Children.Add(T("Nada para hoy. Pulsa + y escribe, por ejemplo:\n17:00 Peluquería\n28/12 12:00 Médico", 13, Soft));
            Listed(Up(now.ToString(L.T("dddd d 'de' MMMM"), Es)), list, () => Ask(list, "Hora y qué: 17:00 Peluquería. Otro día: 28/12 12:00 Médico", s =>
            {
                var l = Parse(s, DateTime.Now);
                // «Hoy a las 9» también vale aunque ya haya pasado, y sin hora se queda para hoy.
                if (l.When == null) l.When = DateTime.Today.AddHours(DateTime.Now.Hour).AddMinutes(DateTime.Now.Minute);
                Lines(a => { a.RemoveAll(o => o.When < DateTime.Today.AddDays(-30)); a.Add(l); });
            }));
            if (!_demo && _tick == null) { var at = DateTime.Now.Hour; Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Now.Hour == at || _body.IsKeyboardFocusWithin) return; at = DateTime.Now.Hour; _body.Children.Clear(); Draw(); }); }
        }

        // ---------- Agua ----------

        void Water()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            int goal = Math.Clamp((int)Minutes("vasos", 8), 1, 16), n = _demo ? 5 : _w.Get("dia") == today ? (int)Long(_w.Get("van")) : 0;
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < goal; i++)
            {
                int k = i;
                bool full = i < n;
                var glass = new Grid { Width = 26, Height = 34, Margin = new Thickness(3, 2, 3, 2) };
                glass.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L25,1 L21,33 L5,33 Z"), Fill = B(_k.Ink, .08), Stroke = full ? Main : B(_k.Ink, .4), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round });
                if (full) glass.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M3.4,9 C8,6 12,12 22.8,9 L20,31.4 L6,31.4 Z"), Fill = G(_k.Accent2, _k.Accent, 90) });
                row.Children.Add(Tap(glass, () => { Keep("dia", today); Keep("van", (k + 1 == n ? k : k + 1).ToString()); Again(); }, full ? "Pulsa el último para quitarlo" : "Marcar"));
            }
            var words = At(T(n >= goal ? "¡Conseguido!" : L.F("{0} de {1} vasos", n, goal), 12.5, n >= goal ? Main : Soft, n >= goal), HorizontalAlignment.Right, VerticalAlignment.Center);
            _body.Children.Add(W(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, Title("Agua", words), row));
            if (!_demo) Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today.ToString("yyyy-MM-dd") != today) Dispatcher.BeginInvoke(new Action(Again)); });
        }

        // ---------- Luna ----------

        const double Month = 29.530588853;
        static readonly DateTime NewMoon = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        /// <summary>De 0 (nueva) a 1, con .5 en la llena.</summary>
        public static double MoonAge(DateTime utc) { double x = (utc - NewMoon).TotalDays / Month; return x - Math.Floor(x); }

        FrameworkElement MoonArt(double phase, double size)
        {
            double r = size / 2;
            var g = new Grid { Width = size, Height = size };
            g.Children.Add(new Ellipse { Fill = B(_k.Ink, .1), Stroke = B(_k.Ink, .18), StrokeThickness = 1 });
            double lit = (1 - Math.Cos(phase * 2 * Math.PI)) / 2;
            if (lit < .015) return g;
            bool grow = phase < .5;
            var shape = new StreamGeometry();
            using (var c = shape.Open())
            {
                // Medio disco por el lado de la luz y vuelta por la sombra, que es una elipse.
                c.BeginFigure(new Point(r, 0), true, true);
                c.ArcTo(new Point(r, size), new Size(r, r), 0, false, grow ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
                c.ArcTo(new Point(r, 0), new Size(Math.Max(.01, r * Math.Abs(1 - 2 * lit)), r), 0, false, lit < .5 == grow ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, false);
            }
            shape.Freeze();
            var light = new System.Windows.Shapes.Path { Data = shape, Fill = G("#FFFFFF", _k.Accent2, 60) };
            if (size > 40) light.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = C(_k.Accent2), Opacity = .7 };
            g.Children.Add(light);
            if (size > 40)
            {
                var spots = new Canvas { Width = size, Height = size, Clip = shape };
                foreach (var (x, y, w) in new[] { (.3, .28, .2), (.58, .2, .12), (.62, .52, .24), (.32, .62, .13), (.5, .78, .1) }) { var e = new Ellipse { Width = w * size, Height = w * size, Fill = B(_k.Accent, .2) }; Canvas.SetLeft(e, x * size - w * size / 2); Canvas.SetTop(e, y * size - w * size / 2); spots.Children.Add(e); }
                g.Children.Add(spots);
            }
            return g;
        }

        static string MoonName(double p) => p < .034 || p > .966 ? "Luna nueva" : p < .216 ? "Creciente" : p < .284 ? "Cuarto creciente" : p < .466 ? "Gibosa creciente" : p < .534 ? "Luna llena" : p < .716 ? "Gibosa menguante" : p < .784 ? "Cuarto menguante" : "Menguante";

        void MoonNow()
        {
            void Show()
            {
                _body.Children.Clear();
                var now = _demo ? new DateTime(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc) : DateTime.UtcNow;
                double p = MoonAge(now);
                var words = W(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) }, T(MoonName(p), 17, null, true), T(L.F("{0} % iluminada", Math.Round((1 - Math.Cos(p * 2 * Math.PI)) * 50)), 12.5, Soft));
                var top = Mid(W(new StackPanel { Orientation = Orientation.Horizontal }, MoonArt(p, 78), words));
                var next = new UniformGrid { Columns = 4, Margin = new Thickness(0, 14, 0, 0) };
                foreach (var (at, name) in new[] { (0d, "Nueva"), (.25, "Creciente"), (.5, "Llena"), (.75, "Menguante") }.Select(x => (when: now.AddDays(((x.Item1 - p + 1) % 1 + (((x.Item1 - p + 1) % 1) < .004 ? 1 : 0)) * Month).ToLocalTime(), x)).OrderBy(x => x.when).Select(x => (x, x.x.Item2)))
                    next.Children.Add(W(new StackPanel(), Mid(MoonArt(at.x.Item1, 24)), Mid(M(T(name, 10.5, Soft), 0, 4, 0, 0)), Mid(T(at.when.ToString("d MMM", Es), 12, Main, true))));
                _body.Children.Add(W(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, top, next));
            }
            if (_demo) Show(); else Every(TimeSpan.FromMinutes(30), Show);
        }

        // ---------- Reloj mundial ----------

        public static readonly (string name, string zone)[] Cities =
        {
            ("Madrid", "Romance Standard Time"), ("Canarias", "GMT Standard Time"), ("Londres", "GMT Standard Time"), ("París", "Romance Standard Time"), ("Berlín", "W. Europe Standard Time"), ("Roma", "W. Europe Standard Time"), ("Lisboa", "GMT Standard Time"), ("Atenas", "GTB Standard Time"), ("Estambul", "Turkey Standard Time"), ("Moscú", "Russian Standard Time"),
            ("Nueva York", "Eastern Standard Time"), ("Los Ángeles", "Pacific Standard Time"), ("Chicago", "Central Standard Time"), ("Ciudad de México", "Central Standard Time (Mexico)"), ("Bogotá", "SA Pacific Standard Time"), ("Lima", "SA Pacific Standard Time"), ("Caracas", "Venezuela Standard Time"), ("Santiago", "Pacific SA Standard Time"), ("Buenos Aires", "Argentina Standard Time"), ("São Paulo", "E. South America Standard Time"), ("La Habana", "Cuba Standard Time"),
            ("Marrakech", "Morocco Standard Time"), ("El Cairo", "Egypt Standard Time"), ("Dubái", "Arabian Standard Time"), ("Nueva Delhi", "India Standard Time"), ("Bangkok", "SE Asia Standard Time"), ("Pekín", "China Standard Time"), ("Manila", "Singapore Standard Time"), ("Seúl", "Korea Standard Time"), ("Tokio", "Tokyo Standard Time"), ("Sídney", "AUS Eastern Standard Time"), ("Auckland", "New Zealand Standard Time"),
        };

        void World()
        {
            var list = new StackPanel();
            var rows = new List<(TimeZoneInfo z, TextBlock hour, TextBlock day)>();
            foreach (var l in _w.Lines)
            {
                var city = Cities.FirstOrDefault(c => c.name == l.Text);
                TimeZoneInfo z;
                try { z = TimeZoneInfo.FindSystemTimeZoneById(city.zone ?? "UTC"); } catch (Exception ex) when (ex is TimeZoneNotFoundException || ex is InvalidTimeZoneException) { continue; }
                var hour = At(T("", 21, G(_k.Accent, _k.Accent2, 0), true), HorizontalAlignment.Right, VerticalAlignment.Center);
                var day = T("", 11, Soft);
                rows.Add((z, hour, day));
                list.Children.Add(M(W(new Grid(), W(new StackPanel(), T(l.Text, 14, null, true), day), hour), 0, 0, 0, 8));
            }
            var box = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
            var d = new DockPanel(); var t = Title("Hora en el mundo"); DockPanel.SetDock(t, Dock.Top);
            _body.Children.Add(W(d, t, box));
            Every(TimeSpan.FromSeconds(_demo ? 3600 : 5), () =>
            {
                var utc = _demo ? new DateTime(2026, 12, 24, 11, 20, 0, DateTimeKind.Utc) : DateTime.UtcNow;
                var here = _demo ? utc.AddHours(1) : utc.ToLocalTime();
                foreach (var (z, hour, day) in rows)
                {
                    var x = TimeZoneInfo.ConvertTimeFromUtc(utc, z);
                    hour.Text = x.ToString("HH:mm");
                    double gap = Math.Round((x - here).TotalHours * 2) / 2;
                    day.Text = L.T(x.Date == here.Date ? "Hoy" : x.Date > here.Date ? "Mañana" : "Ayer") + (gap == 0 ? "" : ", " + (gap > 0 ? "+" : "−") + Math.Abs(gap).ToString("0.#", Es) + " h");
                }
            });
        }

        // ---------- Batería ----------

        [StructLayout(LayoutKind.Sequential)] struct Power { public byte Line, Flag, Percent, Saver; public int Left, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power p);

        void Battery()
        {
            void Show(List<(string name, int percent, bool plug)> all, string empty)
            {
                _body.Children.Clear();
                var list = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                foreach (var (name, percent, plug) in all)
                {
                    var g = new Grid { Height = 30, Margin = new Thickness(0, 3, 0, 5) };
                    var cell = new Grid { Width = 58, Height = 25, HorizontalAlignment = HorizontalAlignment.Left };
                    cell.Children.Add(new Border { CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1.8), BorderBrush = B(_k.Ink, .55), Margin = new Thickness(0, 0, 5, 0) });
                    cell.Children.Add(new Border { Width = 4, Height = 10, CornerRadius = new CornerRadius(0, 2, 2, 0), Background = B(_k.Ink, .55), HorizontalAlignment = HorizontalAlignment.Right });
                    cell.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = percent <= 15 && !plug ? B("#FF5A6A") : G(_k.Accent, _k.Accent2, 0), Width = Math.Max(4, 45 * percent / 100d), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4) });
                    if (plug) cell.Children.Add(Mid(new System.Windows.Shapes.Path { Data = Geometry.Parse("M7,0 L0,9 L5,9 L3,16 L11,6 L6,6 Z"), Fill = Brushes.White, Stretch = Stretch.Uniform, Height = 13, Margin = new Thickness(0, 0, 5, 0) }));
                    var label = T(name, 13.5); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis; label.Margin = new Thickness(70, 0, 52, 0);
                    g.Children.Add(cell); g.Children.Add(label); g.Children.Add(At(T(percent + " %", 14, Main, true), HorizontalAlignment.Right, VerticalAlignment.Center));
                    list.Children.Add(g);
                }
                if (all.Count == 0) list.Children.Add(T(empty, 13, Soft));
                var d = new DockPanel(); var t = Title("Batería"); DockPanel.SetDock(t, Dock.Top);
                _body.Children.Add(W(d, t, new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }));
            }
            if (_demo) { Show(new List<(string, int, bool)> { ("Portátil", 82, true), ("Auriculares", 45, false) }, ""); return; }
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
                        if (GetSystemPowerStatus(out var p) && p.Percent <= 100 && (p.Flag & 128) == 0) l.Add(("Este equipo", p.Percent, p.Line == 1));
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

        // ---------- Discos ----------

        void Disks()
        {
            void Show()
            {
                _body.Children.Clear();
                var list = new StackPanel();
                var all = new List<(string name, double part, string free, string open)>();
                if (_demo) all.AddRange(new[] { ("C:  Windows", .62, "180 GB libres", ""), ("D:  Juegos", .87, "120 GB libres", ""), ("E:  Mis cosas", .4, "600 GB libres", "") });
                else try
                {
                    foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable).Take(16))
                        try { if (!d.IsReady) continue; all.Add((d.Name.TrimEnd('\\') + "  " + d.VolumeLabel, 1 - (double)d.TotalFreeSpace / d.TotalSize, d.TotalFreeSpace >= 1099511627776 ? L.F("{0} TB libres", (d.TotalFreeSpace / 1099511627776d).ToString("0.#", Es)) : L.F("{0} GB libres", d.TotalFreeSpace / 1073741824), d.Name)); }
                        catch (Exception ex) when (Packs.IsFileError(ex)) { }
                }
                catch (IOException) { }
                foreach (var (name, part, free, open) in all)
                {
                    double x = Math.Clamp(part, .02, 1);
                    var g = new Grid { Height = 11, Margin = new Thickness(0, 5, 0, 11) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(x, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - x + 1e-6, GridUnitType.Star) });
                    var back = new Border { CornerRadius = new CornerRadius(5.5), Background = B(_k.Ink, .12) }; SetColumnSpan(back, 2);
                    g.Children.Add(back); g.Children.Add(new Border { CornerRadius = new CornerRadius(5.5), Background = part > .92 ? B("#FF5A6A") : G(_k.Accent, _k.Accent2, 0) });
                    var label = T(name.Trim(), 13.5, null, true); label.TextTrimming = TextTrimming.CharacterEllipsis; label.TextWrapping = TextWrapping.NoWrap; label.Margin = new Thickness(0, 0, 105, 0);
                    list.Children.Add(Tap(W(new StackPanel(), W(new Grid(), label, At(T(free, 12, Soft), HorizontalAlignment.Right, VerticalAlignment.Center)), g), () => Open(open), "Abrir"));
                }
                var p = new DockPanel(); var t = Title("Discos"); DockPanel.SetDock(t, Dock.Top);
                _body.Children.Add(W(p, t, new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }));
            }
            if (_demo) Show(); else Every(TimeSpan.FromMinutes(1), Show);
        }

        // ---------- Internet ----------

        static string Rate(double bytes) => bytes >= 1048576 ? (bytes / 1048576).ToString("0.0", Es) + " MB/s" : (bytes / 1024).ToString("0", Es) + " KB/s";

        void Speed()
        {
            var down = T("0 KB/s", 20, null, true); var up = T("0 KB/s", 20, null, true);
            down.TextWrapping = up.TextWrapping = TextWrapping.NoWrap;
            var two = new UniformGrid { Columns = 2 };
            two.Children.Add(W(new StackPanel(), T("↓ Bajada", 12, Main, true), down));
            two.Children.Add(W(new StackPanel(), T("↑ Subida", 12, B(_k.Accent2), true), up));
            var draw = new Canvas { Height = 44, Margin = new Thickness(0, 8, 0, 0), ClipToBounds = true };
            var a = new Polyline { Stroke = Main, StrokeThickness = 2.4, StrokeLineJoin = PenLineJoin.Round }; var b = new Polyline { Stroke = B(_k.Accent2), StrokeThickness = 2.4, StrokeLineJoin = PenLineJoin.Round };
            draw.Children.Add(a); draw.Children.Add(b);
            _body.Children.Add(W(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, two, draw));
            const int many = 40;
            var D = new List<double>(); var U = new List<double>();
            void Lines2(double wide)
            {
                double top = Math.Max(51200, D.Concat(U).DefaultIfEmpty(0).Max());
                PointCollection P(List<double> l) => new PointCollection(l.Select((v, i) => new Point((many - l.Count + i) * wide / (many - 1), 42 - 39 * v / top)));
                a.Points = P(D); b.Points = P(U);
            }
            if (_demo) { for (int i = 0; i < many; i++) { D.Add(6e6 + 4e6 * Math.Sin(i * .5) + 1.4e6 * Math.Sin(i * 1.7)); U.Add(1.6e6 + 8e5 * Math.Sin(i * .8 + 1)); } down.Text = "8,4 MB/s"; up.Text = "1,2 MB/s"; Lines2(242); return; }
            // Se leen los contadores de Windows: no se envía ni se descarga nada para medir.
            long r0 = -1, s0 = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); double t0 = 0;
            Every(TimeSpan.FromSeconds(2), () =>
            {
                long r = 0, s = 0;
                try
                {
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) && n.GetIPProperties().GatewayAddresses.Count > 0))
                    { var c = n.GetIPStatistics(); r += c.BytesReceived; s += c.BytesSent; }
                }
                catch (Exception ex) when (ex is NetworkInformationException || ex is PlatformNotSupportedException) { return; }
                double t = clock.Elapsed.TotalSeconds;
                if (r0 >= 0 && r >= r0 && s >= s0 && t > t0)
                {
                    double d = (r - r0) / (t - t0), u = (s - s0) / (t - t0);
                    down.Text = Rate(d); up.Text = Rate(u);
                    D.Add(d); U.Add(u); if (D.Count > many) { D.RemoveAt(0); U.RemoveAt(0); }
                    if (!WidgetRest.On) Lines2(Math.Max(60, draw.ActualWidth));
                }
                r0 = r; s0 = s; t0 = t;
            });
        }

        // ---------- Calculadora ----------

        void Calculator()
        {
            string shown = _demo ? "128,5" : "0", op = null; decimal? held = null; bool fresh = true;
            var view = T(shown, 30, G(_k.Accent, _k.Accent2, 0), true); view.TextWrapping = TextWrapping.NoWrap; view.HorizontalAlignment = HorizontalAlignment.Right;
            var how = T("", 12, Soft); how.HorizontalAlignment = HorizontalAlignment.Right;
            decimal Now() => decimal.TryParse(shown, NumberStyles.Float, Es, out var n) ? n : 0;
            string Nice(decimal d) { string s = Math.Round(d, 10).ToString("0.##########", Es); return s.Length > 14 ? ((double)d).ToString("0.#####E0", Es) : s; }
            void Show(string s) { shown = s; view.Text = s; view.FontSize = s.Length > 11 ? 21 : 30; }
            void Sum()
            {
                if (op == null || held == null) return;
                decimal a = held.Value, b = Now();
                try { decimal r = op switch { "+" => a + b, "−" => a - b, "×" => a * b, _ => a / b }; how.Text = Nice(a) + " " + op + " " + Nice(b) + " ="; Show(Nice(r)); held = null; op = null; }
                catch (Exception ex) when (ex is DivideByZeroException || ex is OverflowException) { Show("No se puede"); held = null; op = null; how.Text = ""; }
                fresh = true;
            }
            void Press(string k)
            {
                if (k.Length == 1 && char.IsDigit(k[0])) { if (fresh || shown == "0") Show(k); else if (shown.Length < 14) Show(shown + k); fresh = false; }
                else if (k == ",") { if (fresh) Show("0,"); else if (!shown.Contains(',')) Show(shown + ","); fresh = false; }
                else if (k == "C") { Show("0"); held = null; op = null; how.Text = ""; fresh = true; }
                else if (k == "⌫") { if (!fresh) Show(shown.Length > 1 ? shown[..^1] : "0"); }
                else if (k == "%") { Show(Nice(held != null && op is "+" or "−" ? held.GetValueOrDefault() * Now() / 100 : Now() / 100)); fresh = true; }
                else if (k == "=") Sum();
                else { if (op != null && !fresh) Sum(); held = Now(); op = k; how.Text = Nice(held.Value) + " " + op; fresh = true; }
            }
            var keys = new UniformGrid { Columns = 4, Margin = new Thickness(0, 8, 0, 0) };
            foreach (var k in "C ⌫ % ÷ 7 8 9 × 4 5 6 − 1 2 3 + 0 , ⧉ =".Split(' '))
            {
                string key = k;
                bool sign = "÷×−+=".Contains(k);
                keys.Children.Add(Pill(k, () => { if (key == "⧉") { try { Clipboard.SetText(shown); how.Text = L.T("Copiado"); } catch (ExternalException) { } } else Press(key); }, sign, 16, k == "⧉" ? "Copiar el resultado" : null));
            }
            var d = new DockPanel { Focusable = !_demo, FocusVisualStyle = null, Background = Brushes.Transparent };
            var top = W(new StackPanel(), how, view); DockPanel.SetDock(top, Dock.Top);
            _body.Children.Add(W(d, top, keys));
            if (_demo) return;
            d.PreviewMouseLeftButtonDown += (s, e) => d.Focus();
            d.PreviewTextInput += (s, e) => { string k = e.Text switch { "." or "," => ",", "*" => "×", "/" => "÷", "-" => "−", "+" => "+", "=" or "\r" => "=", "%" => "%", var x when x.Length == 1 && char.IsDigit(x[0]) => x, _ => null }; if (k != null) { Press(k); e.Handled = true; } };
            d.PreviewKeyDown += (s, e) => { if (e.Key == Key.Back) { Press("⌫"); e.Handled = true; } else if (e.Key is Key.Escape or Key.Delete) { Press("C"); e.Handled = true; } else if (e.Key == Key.Enter) { Press("="); e.Handled = true; } };
        }

        // ---------- Webs y carpetas ----------

        void Tiles(IEnumerable<(string name, UIElement face, Action go)> all, string empty)
        {
            var p = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var (name, face, go) in all)
            {
                var t = T(name, 11.5); t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 5, 0, 0);
                p.Children.Add(M(Tap(W(new StackPanel { Width = 64 }, face, t), go, name), 2, 3, 2, 3));
            }
            if (p.Children.Count == 0) { var t = T(empty, 13.5, Soft); t.TextAlignment = TextAlignment.Center; p.Children.Add(t); }
            _body.Children.Add(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false });
        }

        /// <summary>«youtube.com» o «Mi web = https://…». Solo páginas web.</summary>
        public static (string name, Uri url)? Site(string s)
        {
            string name = null;
            int cut = s.IndexOf(" = ", StringComparison.Ordinal);
            if (cut > 0) { name = s[..cut].Trim(); s = s[(cut + 3)..]; }
            s = s.Trim();
            if (s.Length == 0) return null;
            if (!s.Contains("://")) s = "https://" + s;
            if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http") || !u.Host.Contains('.')) return null;
            var parts = u.Host.Split('.').Where(p => p != "www").ToArray();
            return (name ?? Up(parts.Length > 1 ? parts[^2] : parts[0]), u);
        }

        void Sites()
        {
            var all = _demo ? new[] { "youtube.com", "pinterest.com", "github.com", "wikipedia.org" }.ToList() : _w.Lines.Select(l => l.Text).ToList();
            int n = 0;
            Tiles(all.Select(Site).Where(s => s != null).Select(s => (s.Value.name, (UIElement)Mid(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(14), Background = n++ % 2 == 0 ? G(_k.Accent, _k.Accent2) : G(_k.Accent2, _k.Accent), Child = Mid(T(s.Value.name[..1].ToUpper(Es), 21, OnMain, true)) }), (Action)(() => Open(s.Value.url.AbsoluteUri)))).ToList(), "Añade tus webs en Editar");
        }

        void Folders()
        {
            var all = _demo ? new[] { "Documentos", "Descargas", "Juegos", "Fotos" }.ToList() : _w.Lines.Select(l => l.Text).ToList();
            FrameworkElement Face()
            {
                var g = new Grid { Width = 50, Height = 44 };
                g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M3,8 A5,5 0 0 1 8,3 L18,3 L23,9 L42,9 A5,5 0 0 1 47,14 L47,36 A5,5 0 0 1 42,41 L8,41 A5,5 0 0 1 3,36 Z"), Fill = B(_k.Accent2) });
                g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M3,19 A4,4 0 0 1 7,15 L43,15 A4,4 0 0 1 47,19 L47,36 A5,5 0 0 1 42,41 L8,41 A5,5 0 0 1 3,36 Z"), Fill = G(_k.Accent, _k.Accent2, 80) });
                g.Children.Add(M(Mid(new System.Windows.Shapes.Path { Data = Shape("Corazones"), Fill = Brushes.White, Opacity = .9, Stretch = Stretch.Uniform, Width = 13 }), 0, 12, 0, 0));
                return Mid(g);
            }
            string Name(string p) { string n = Path.GetFileName(p.TrimEnd('\\', '/')); return n.Length == 0 ? p : n; }
            Tiles(all.Select(p => (Name(p), (UIElement)Face(), (Action)(() => { if (Directory.Exists(p)) Open(p); else MessageBox.Show(L.F("Esa carpeta ya no está:\n{0}", p), "Personal Studio"); }))).ToList(), "Añade tus carpetas en Editar");
        }

        // ---------- Estado de ánimo ----------

        static readonly string[] Moods = { "Genial", "Bien", "Normal", "Flojo", "Mal" };

        FrameworkElement Smile(int mood, double size, bool on)
        {
            // Bocas y ojos propios: cinco caritas.
            string mouth = mood switch { 0 => "M12,23 Q20,35 28,23 Z", 1 => "M13,24 Q20,31 27,24", 2 => "M14,26 L26,26", 3 => "M14,28 Q20,23 26,28", _ => "M13,30 Q20,21 27,30" };
            var c = new Canvas { Width = 40, Height = 40 };
            var ink = on ? OnMain : Ink;
            c.Children.Add(new Ellipse { Width = 38, Height = 38, Margin = new Thickness(1), Fill = on ? G(_k.Accent, _k.Accent2) : B(_k.Ink, .1), Stroke = on ? null : B(_k.Ink, .35), StrokeThickness = 1.3 });
            foreach (double x in new[] { 11.5, 24.5 }) { FrameworkElement e = mood == 0 ? new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,3 Q2,-1 4,3"), Stroke = ink, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } : new Ellipse { Width = 4, Height = mood == 3 ? 2.4 : 5, Fill = ink }; Canvas.SetLeft(e, x); Canvas.SetTop(e, mood == 3 ? 16 : 14); c.Children.Add(e); }
            foreach (double x in new[] { 5.5, 29 }) { var e = new Ellipse { Width = 5.5, Height = 3.6, Fill = B("#FF8FAE", .75) }; Canvas.SetLeft(e, x); Canvas.SetTop(e, 21); c.Children.Add(e); }
            c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(mouth), Stroke = ink, Fill = mood == 0 ? ink : null, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            if (mood == 4) { var e = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,4 Q2,0 2,-2 Q2,0 4,4 A2,2 0 0 1 0,4"), Fill = B("#8FD3FF") }; Canvas.SetLeft(e, 27); Canvas.SetTop(e, 22); c.Children.Add(e); }
            return new Viewbox { Width = size, Height = size, Child = c };
        }

        void Mood()
        {
            var today = _demo ? new DateTime(2026, 12, 24) : DateTime.Today;
            string K(DateTime d) => d.ToString("yyyy-MM-dd");
            int Of(DateTime d) { if (_demo) return (d.Day * 7) % 4 % 3; var l = _w.Lines.FirstOrDefault(x => x.Text.StartsWith(K(d) + "=")); return l == null ? -1 : (int)Long(l.Text[11..]); }
            int now = Of(today);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < 5; i++) { int m = i; row.Children.Add(M(Tap(Smile(i, 42, i == now), () => Lines(a => { a.RemoveAll(x => x.Text.StartsWith(K(today) + "=")); a.Add(new WidgetLine { Text = K(today) + "=" + m }); if (a.Count > 400) a.RemoveAt(0); }), Moods[i]), 4, 0, 4, 0)); }
            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 13, 0, 0) };
            for (int i = 6; i >= 0; i--)
            {
                var d = today.AddDays(-i); int m = Of(d);
                week.Children.Add(W(new StackPanel(), Mid(T(L.Week()[((int)d.DayOfWeek + 6) % 7], 11, i == 0 ? Main : Soft, true)), M(Mid(m < 0 ? new Ellipse { Width = 7, Height = 7, Fill = B(_k.Ink, .2), Margin = new Thickness(8) } : Smile(m, 23, true)), 0, 3, 0, 0)));
            }
            _body.Children.Add(W(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, M(Mid(T(now < 0 ? "¿Cómo estás hoy?" : L.F("Hoy: {0}", L.Low(Moods[Math.Clamp(now, 0, 4)])), 16, null, true)), 0, 0, 0, 10), row, week));
            if (!_demo && _tick == null) Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today != today) Dispatcher.BeginInvoke(new Action(Again)); });
        }

        // ---------- Amanecer y atardecer ----------

        static readonly Dictionary<string, (DateTime day, DateTime up, DateTime down, string place, double gap)> Suns = new Dictionary<string, (DateTime, DateTime, DateTime, string, double)>();

        static async Task<(DateTime day, DateTime up, DateTime down, string place, double gap)> AskSun(string city)
        {
            using var g = JsonDocument.Parse(await Net.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + L.Culture.TwoLetterISOLanguageName + "&name=" + Uri.EscapeDataString(city)));
            if (!g.RootElement.TryGetProperty("results", out var found) || found.GetArrayLength() == 0) throw new InvalidDataException("No encuentro esa ciudad");
            var p = found[0];
            string N(string k) => p.GetProperty(k).GetDouble().ToString("0.###", CultureInfo.InvariantCulture);
            using var w = JsonDocument.Parse(await Net.GetStringAsync($"https://api.open-meteo.com/v1/forecast?latitude={N("latitude")}&longitude={N("longitude")}&daily=sunrise,sunset&timezone=auto&forecast_days=1"));
            var d = w.RootElement.GetProperty("daily");
            DateTime At2(string k) => DateTime.Parse(d.GetProperty(k)[0].GetString(), CultureInfo.InvariantCulture);
            return (DateTime.UtcNow.AddSeconds(w.RootElement.GetProperty("utc_offset_seconds").GetDouble()).Date, At2("sunrise"), At2("sunset"), p.GetProperty("name").GetString(), w.RootElement.GetProperty("utc_offset_seconds").GetDouble());
        }

        void Sun()
        {
            string city = _w.Get("ciudad");
            void Show(DateTime now, DateTime up, DateTime down, string place)
            {
                _body.Children.Clear();
                const double W0 = 236, H = 84;
                var c = new Canvas { Width = W0, Height = H };
                Point P(double t) => new Point(12 + (W0 - 24) * t, H - 8 - Math.Sin(Math.PI * t) * (H - 24));
                PathGeometry Curve(double to) { var f = new PathFigure { StartPoint = P(0) }; for (int i = 1; i <= 40; i++) f.Segments.Add(new LineSegment(P(to * i / 40), true)); return new PathGeometry(new[] { f }); }
                double t = Math.Clamp((now - up).TotalSeconds / Math.Max(1, (down - up).TotalSeconds), 0, 1);
                bool day = now >= up && now <= down;
                c.Children.Add(new System.Windows.Shapes.Path { Data = Curve(1), Stroke = B(_k.Ink, .22), StrokeThickness = 2.4, StrokeDashArray = new DoubleCollection { 1, 2 }, StrokeDashCap = PenLineCap.Round });
                c.Children.Add(new Rectangle { Width = W0, Height = 1.4, Fill = B(_k.Ink, .25), Margin = new Thickness(0, H - 8, 0, 0) });
                if (day) c.Children.Add(new System.Windows.Shapes.Path { Data = Curve(t), Stroke = G(_k.Accent, "#FFD27A", 0), StrokeThickness = 3.4, StrokeStartLineCap = PenLineCap.Round });
                var at = P(day ? t : now < up ? 0 : 1);
                FrameworkElement ball = day ? new Ellipse { Width = 24, Height = 24, Fill = G("#FFF1A8", "#FFB36B", 90), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = C("#FFC46A"), Opacity = .9 } } : MoonArt(MoonAge(DateTime.UtcNow), 22);
                Canvas.SetLeft(ball, at.X - 12); Canvas.SetTop(ball, at.Y - 12); c.Children.Add(ball);
                var row = new Grid { Width = W0, Margin = new Thickness(0, 6, 0, 0) };
                row.Children.Add(At(W(new StackPanel(), T("Amanece", 11.5, Soft), T(up.ToString("H:mm"), 17, Main, true)), HorizontalAlignment.Left, VerticalAlignment.Center));
                row.Children.Add(Mid(T(place, 12, Soft)));
                row.Children.Add(At(W(new StackPanel(), At(T("Anochece", 11.5, Soft), HorizontalAlignment.Right, VerticalAlignment.Center), At(T(down.ToString("H:mm"), 17, B(_k.Accent2), true), HorizontalAlignment.Right, VerticalAlignment.Center)), HorizontalAlignment.Right, VerticalAlignment.Center));
                _body.Children.Add(Mid(W(new StackPanel(), c, row)));
            }
            void Say(string s) { _body.Children.Clear(); var t = T(s, 14, Soft); t.TextAlignment = TextAlignment.Center; _body.Children.Add(Mid(t)); }
            if (_demo) { var d = new DateTime(2026, 12, 24); Show(d.AddHours(12.6), d.AddHours(8.58), d.AddHours(17.88), "Tu ciudad"); return; }
            if (city.Length == 0) { Say("Escribe tu ciudad en Editar"); return; }
            Say("Mirando el cielo…");
            DateTime tried = DateTime.MinValue;
            async void Look()
            {
                bool have = Suns.TryGetValue(city, out var k);
                if ((!have || DateTime.UtcNow.AddSeconds(k.gap).Date != k.day) && DateTime.Now - tried > TimeSpan.FromMinutes(20))
                {
                    tried = DateTime.Now;
                    try { k = Suns[city] = await AskSun(city); have = true; }
                    catch (Exception ex) when (ex is System.Net.Http.HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is InvalidDataException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException) { if (!have) Say(ex is InvalidDataException ? ex.Message : "Sin internet. Lo intento luego."); }
                }
                if (have) Show(DateTime.UtcNow.AddSeconds(k.gap), k.up, k.down, k.place);
            }
            Every(TimeSpan.FromMinutes(5), Look);
        }

        // ---------- Paleta ----------

        void Colours()
        {
            var mine = _w.Lines.Select(l => l.Text).Where(s => System.Text.RegularExpressions.Regex.IsMatch(s ?? "", "^#[0-9A-Fa-f]{6}$")).ToList();
            string Full(string s) => (s.Length == 9 ? "#" + s[3..] : s).ToUpperInvariant();
            // Sin colores propios, enseña los de la colección.
            if (mine.Count == 0) mine = (Look.Palettes.FirstOrDefault(p => p.Name == _k.Name)?.Show ?? new[] { _k.Accent, _k.Accent2, _k.Edge, _k.Edge2, _k.Fill }).Select(Full).Distinct().ToList();
            var p = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var said = At(T("", 12, Main, true), HorizontalAlignment.Right, VerticalAlignment.Center);
            foreach (var hex in mine)
            {
                var t = T(hex, 10.5, Soft); t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0);
                p.Children.Add(M(Tap(W(new StackPanel { Width = 52 }, Mid(new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(13), Background = B(hex), BorderBrush = B(_k.Ink, .25), BorderThickness = new Thickness(1) }), t), () => { try { Clipboard.SetText(hex); said.Text = L.F("Copiado {0}", hex); } catch (ExternalException) { } }, L.F("Copiar {0}", hex)), 1, 2, 1, 2));
            }
            var d = new DockPanel(); var top = Title("Paleta", said); DockPanel.SetDock(top, Dock.Top);
            _body.Children.Add(W(d, top, new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }));
        }

        // ---------- Dibujos animados ----------

        /// <summary>Pasa los dibujos uno a uno. Se queda quieto cuando toca descansar.</summary>
        void Play(IReadOnlyList<BitmapSource> frames, IReadOnlyList<int> wait, Stretch stretch = Stretch.Uniform)
        {
            var img = new Image { Source = frames[0], Stretch = stretch };
            // En vivo ya vienen a su tamaño: así cada paso cuesta lo mínimo.
            RenderOptions.SetBitmapScalingMode(img, _demo ? BitmapScalingMode.HighQuality : BitmapScalingMode.LowQuality);
            _body.Children.Add(img);
            if (_demo || frames.Count < 2) return;
            int at = 0;
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(wait[0]) };
            t.Tick += (s, e) =>
            {
                int ms = 0;
                do { at = (at + 1) % frames.Count; ms += wait[at]; } while (ms < WidgetRest.Least);
                img.Source = frames[at];
                t.Interval = TimeSpan.FromMilliseconds(ms);
            };
            bool hidden = false;
            void Turn() { if (WidgetRest.On || hidden) t.Stop(); else if (!t.IsEnabled) t.Start(); }
            void Peek() { hidden = WidgetRest.Covered((PresentationSource.FromVisual(img) as System.Windows.Interop.HwndSource)?.Handle ?? IntPtr.Zero); Turn(); }
            img.Loaded += (s, e) => { WidgetRest.Changed -= Turn; WidgetRest.Changed += Turn; WidgetRest.Beat -= Peek; WidgetRest.Beat += Peek; Turn(); };
            img.Unloaded += (s, e) => { WidgetRest.Changed -= Turn; WidgetRest.Beat -= Peek; t.Stop(); };
        }

        void Sprite()
        {
            var (file, own) = Sprites.Pick(_w.Kind[2..], _w.Get("cual"), _k);
            bool tint = !own && _w.Get("color", _w.Kind == "d_pantera" ? "suyo" : "tema") == "tema";
            var s = Sprites.Load(file, (int)Math.Clamp((Math.Min(_w.W, _w.H) - 4) * VisualTreeHelper.GetDpi(this).DpiScaleX, 60, 400), tint ? _k : null, _demo);
            if (s == null) { _body.Children.Add(Mid(T(L.F("Falta el dibujo «{0}»", file), 13, Soft))); return; }
            Play(s.Frames, s.Wait);
        }

        void Gif()
        {
            string path = _w.Get("ruta");
            if (_demo || !File.Exists(path))
            {
                var hint = W(new StackPanel(), Mid(T("GIF", 40, G(_k.Accent, _k.Accent2, 0), true)), Mid(T(_demo ? "El que tú quieras" : "Elígelo en Editar", 13.5, _demo ? Soft : Ink)));
                _body.Children.Add(new Border { CornerRadius = new CornerRadius(_k.Round), Background = B(_k.Fill, .7), BorderBrush = Edge(), BorderThickness = new Thickness(Math.Max(1, _k.EdgeWidth)), Child = Mid(hint) });
                return;
            }
            try
            {
                var (frames, wait) = Sprites.ReadGif(path, (int)Math.Clamp((Math.Max(_w.W, _w.H) - 4) * VisualTreeHelper.GetDpi(this).DpiScaleX, 60, 900));
                Play(frames, wait);
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is InvalidOperationException || ex is OverflowException || ex is COMException || ex is ArgumentException) { _body.Children.Add(Mid(T("Ese GIF no se puede leer", 13, Soft))); }
        }
    }
}
