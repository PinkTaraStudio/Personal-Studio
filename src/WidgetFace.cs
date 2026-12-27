using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace IconStudio
{
    /// <summary>El dibujo de un widget. Lo usan el escritorio (vivo) y la galería de la app (de muestra).</summary>
    public sealed partial class WidgetFace : Grid
    {
        static CultureInfo Es => L.Culture;
        readonly WidgetItem _w;
        readonly WidgetLook _k;
        readonly bool _demo;
        readonly Action<Action<WidgetItem>> _change;
        readonly Border _glass, _tint;
        readonly Grid _body = new Grid();
        readonly double _z;                 // escala del contenido
        readonly DispatcherTimer _timer = new DispatcherTimer();
        Action _tick;

        static Color C(string c) => (Color)ColorConverter.ConvertFromString(c);
        static Brush B(string c, double a = 1) { var x = C(c); x.A = (byte)(x.A * a); var b = new SolidColorBrush(x); b.Freeze(); return b; }
        static Brush G(string a, string b, double angle = 45) { var g = new LinearGradientBrush(C(a), C(b), angle); g.Freeze(); return g; }
        Brush Ink => B(_k.Ink);
        Brush Soft => B(_k.Ink, .66);
        Brush Main => B(_k.Accent);

        public WidgetFace(WidgetItem w, WidgetLook look, Action<Action<WidgetItem>> change)
        {
            _w = w; _k = look; _change = change; _demo = change == null;
            _body.FlowDirection = L.Flow;
            var kind = WidgetKind.Of(w.Kind);
            Width = w.W; Height = w.H;
            double fit = Math.Min(w.W / kind.W, w.H / kind.H);
            bool bare = Bare(w.Kind), rich = look.Rich && !bare;
            var (line, stone, room) = rich ? JewelFrame.Measure(look, w.W, w.H) : (8, 0, 23);
            if (rich) fit = Math.Min((w.W - 2 * room) / (kind.W - 46), (w.H - 2 * room) / (kind.H - 46));
            _z = Math.Clamp(fit, .4, 6);
            var round = new CornerRadius(w.Kind == "agujas" ? Math.Min(w.W, w.H) / 2 : look.Round);
            var shadow = new Border { CornerRadius = round, Margin = new Thickness(10), Background = Brushes.Black, Opacity = look.Shadow };
            if (look.Shadow > 0) { shadow.Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = .9 }; Children.Add(shadow); }
            _glass = new Border { CornerRadius = round, Margin = new Thickness(8) };
            var fill = new LinearGradientBrush(C(look.Fill), C(look.Fill2), 60) { Opacity = Math.Clamp(look.Solid, .02, 1) };
            fill.Freeze();
            _tint = new Border { CornerRadius = round, Margin = new Thickness(8), Background = fill };
            var edge = new Border { CornerRadius = round, Margin = new Thickness(8), BorderThickness = new Thickness(look.EdgeWidth), BorderBrush = Edge() };
            if (look.Glow > 0) edge.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Color = C(look.Accent), Opacity = look.Glow };
            if (look.Glow >= .8) Children.Add(new Border { CornerRadius = round, Margin = new Thickness(8), BorderThickness = new Thickness(look.EdgeWidth), BorderBrush = Edge(), Effect = new BlurEffect { Radius = 14 }, IsHitTestVisible = false });
            if (rich) { foreach (var b in new[] { shadow, _glass, _tint }) b.Margin = new Thickness(line); edge.Visibility = Visibility.Collapsed; }
            var inner = new Grid { Margin = new Thickness(8) };
            _body.LayoutTransform = new ScaleTransform(_z, _z);
            _body.Margin = new Thickness(w.Kind is "agujas" or "fotos" ? 6 : 15);
            if (rich) { inner.Margin = new Thickness(0); _body.Margin = new Thickness(w.Kind is "agujas" or "fotos" ? room - 9 : room); }
            if (bare) { _body.LayoutTransform = Transform.Identity; _body.Margin = new Thickness(0); inner.Margin = new Thickness(2); Children.Clear(); }
            inner.Children.Add(_body);
            if (rich) Luxury(line, stone, round.TopLeft);
            else if (!bare) { Children.Add(_glass); Children.Add(_tint); Children.Add(edge); }
            Children.Add(inner);
            System.Windows.Documents.TextElement.SetFontFamily(this, new FontFamily(look.Font + ", Tahoma, Segoe UI Emoji"));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            if (!bare) Decorate();
            if (rich) Figure(line);
            Draw();
            Loaded += (s, e) => { if (_tick != null) _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
        }

        Brush Edge()
        {
            if (_k.Name != "Multicolor") return G(_k.Edge, _k.Edge2);
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            foreach (var (c, o) in new[] { ("#F9A8D4", 0d), ("#C4B5FD", .28), ("#93C5FD", .52), ("#86EFAC", .76), ("#FDE68A", 1d) }) g.GradientStops.Add(new GradientStop(C(c), o));
            g.Freeze();
            return g;
        }

        /// <summary>El trozo de fondo de pantalla que queda debajo, desenfocado. No cuesta nada: se dibuja una vez.</summary>
        public void Behind(BitmapSource wall) => _glass.Background = wall == null ? null : new ImageBrush(wall) { Stretch = Stretch.Fill };

        void Every(TimeSpan time, Action a) { _tick = a; _timer.Interval = time; _timer.Tick += (s, e) => a(); a(); }

        TextBlock T(string s, double size, Brush b = null, bool bold = false) => LineArt.Into(new TextBlock { FontSize = size, Foreground = b ?? Ink, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }, s);
        static T At<T>(T e, HorizontalAlignment h, VerticalAlignment v) where T : FrameworkElement { e.HorizontalAlignment = h; e.VerticalAlignment = v; return e; }
        static T M<T>(T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        static T W<T>(T p, params UIElement[] c) where T : Panel { foreach (var x in c) if (x != null) p.Children.Add(x); return p; }
        FrameworkElement Tap(UIElement e, Action a, string tip = null)
        {
            var b = new Border { Background = Brushes.Transparent, Child = e, Cursor = Cursors.Hand, ToolTip = L.T(tip) };
            b.MouseLeftButtonUp += (s, x) => { if (_demo) return; x.Handled = true; a(); };
            return b;
        }

        // ---------- Adornos propios, en vector ----------

        public static Geometry Shape(string name)
        {
            string d = name switch
            {
                "Corazones" => "M12,21 C4,15 1,11 1,7 C1,3 4,1 7,1 C9.5,1 11.2,2.4 12,4 C12.8,2.4 14.5,1 17,1 C20,1 23,3 23,7 C23,11 20,15 12,21 Z",
                "Estrellas" => "M12,0 C12.8,7.5 16.5,11.2 24,12 C16.5,12.8 12.8,16.5 12,24 C11.2,16.5 7.5,12.8 0,12 C7.5,11.2 11.2,7.5 12,0 Z",
                "Flores" => "M12,8 C9,4 10,0 12,0 C14,0 15,4 12,8 M12,8 C16.6,6 20.2,7.6 20.8,9.5 C21.4,11.4 17.8,13.3 12,8 M12,8 C15.4,11.7 15,15.6 13.4,16.8 C11.8,18 9.6,14.7 12,8 M12,8 C8.6,11.7 9,15.6 7.4,16.8 C5.8,16.4 5,12.6 12,8 M12,8 C7.4,6 3.8,7.6 3.2,9.5 C2.6,11.4 6.2,13.3 12,8 Z",
                "Lunas" => "M16,1 A11,11 0 1 0 23,16 A9,9 0 0 1 16,1 Z",
                _ => "M12,9 C9,1 1,-1 1,4 C1,9 5,11 11,11 C6,12 4,15 6,18 C8,21 11.4,17 12,13 C12.6,17 16,21 18,18 C20,15 18,12 13,11 C19,11 23,9 23,4 C23,-1 15,1 12,9 Z",
            };
            var g = Geometry.Parse(d); g.Freeze(); return g;
        }

        FrameworkElement Charm(double size, double turn, Brush b, double glow = 1)
        {
            var p = new System.Windows.Shapes.Path { Data = Shape(_k.Deco), Fill = b, Stretch = Stretch.Uniform, Width = size, Height = size, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(turn), IsHitTestVisible = false };
            if (glow > 0) p.Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 0, Color = C(_k.Accent), Opacity = .85 * glow };
            return p;
        }

        void Decorate()
        {
            if (_k.Deco == "Ninguno" || _w.Kind == "agujas") return;
            double s = Math.Clamp(Math.Min(_w.W, _w.H) * .17, 16, 44);
            // Donde hay botones arriba a la derecha, el adorno grande baja a la otra esquina.
            bool busy = _w.Kind is "tareas" or "avisos" or "habitos" or "calendario" or "agenda" or "agua" or "paleta" or "calculadora" or "mundo";
            if (_w.Kind != "calculadora") Children.Add(M(At(Charm(s, 18, G(_k.Accent, _k.Accent2)), HorizontalAlignment.Right, busy ? VerticalAlignment.Bottom : VerticalAlignment.Top), 0, busy ? 0 : 1, 3, busy ? 2 : 0));
            Children.Add(M(At(Charm(s * .62, -20, G(_k.Accent2, _k.Accent)), HorizontalAlignment.Left, busy ? VerticalAlignment.Top : VerticalAlignment.Bottom), 2, busy ? 1 : 0, 0, busy ? 0 : 3));
        }

        // ---------- Cada tipo ----------

        void Draw()
        {
            if (More()) return;
            switch (_w.Kind)
            {
                case "reloj": Clock(); break;
                case "agujas": Hands(); break;
                case "calendario": Calendar(0); break;
                case "tiempo": Weather(); break;
                case "notas": Notes(); break;
                case "tareas": Tasks(); break;
                case "avisos": Reminders(); break;
                case "fotos": Photos(); break;
                case "frase": Phrase(); break;
                case "cuenta": Countdown(); break;
                case "habitos": Habits(); break;
                case "pc": Pc(); break;
                case "accesos": Launch(); break;
                case "spotify": Spotify(); break;
            }
        }

        static string Up(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Es) + s[1..];

        void Clock()
        {
            var time = T("", 68, G(_k.Accent, _k.Accent2, 0), true);
            var date = T("", 15);
            var hi = T("", 13, Soft);
            foreach (var t in new[] { time, date, hi }) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; }
            time.Margin = new Thickness(0, -8, 0, -6);
            _body.Children.Add(At(W(new StackPanel(), hi, time, date), HorizontalAlignment.Center, VerticalAlignment.Center));
            bool seconds = _w.Get("segundos") == "si";
            Every(TimeSpan.FromSeconds(1), () =>
            {
                var n = _demo ? new DateTime(2026, 12, 23, 20, 45, 12) : DateTime.Now;
                string s = n.ToString(seconds ? "HH:mm:ss" : "HH:mm");
                if (time.Text == s) return;
                time.Text = s;
                date.Text = Up(n.ToString(L.T("dddd, d 'de' MMMM"), Es));
                hi.Text = L.T(n.Hour < 6 || n.Hour >= 21 ? "Buenas noches" : n.Hour < 14 ? "Buenos días" : "Buenas tardes");
            });
        }

        void Hands()
        {
            var c = new Canvas { Width = 150, Height = 150 };
            for (int i = 0; i < 12; i++)
            {
                var dot = new Ellipse { Width = i % 3 == 0 ? 7 : 4, Height = i % 3 == 0 ? 7 : 4, Fill = i % 3 == 0 ? Main : Soft };
                double a = i * Math.PI / 6;
                Canvas.SetLeft(dot, 75 + Math.Sin(a) * 64 - dot.Width / 2);
                Canvas.SetTop(dot, 75 - Math.Cos(a) * 64 - dot.Height / 2);
                c.Children.Add(dot);
            }
            System.Windows.Shapes.Line Hand(double len, double w, Brush b) { var l = new System.Windows.Shapes.Line { X1 = 75, Y1 = 75 + len * .16, X2 = 75, Y2 = 75 - len, Stroke = b, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = new RotateTransform(0, 75, 75) }; c.Children.Add(l); return l; }
            var h = Hand(35, 6.5, Ink); var m = Hand(52, 4.5, B(_k.Accent)); var s = Hand(56, 1.6, B(_k.Accent2));
            var pin = new Ellipse { Width = 10, Height = 10, Fill = Ink };
            Canvas.SetLeft(pin, 70); Canvas.SetTop(pin, 70);
            c.Children.Add(pin);
            _body.Children.Add(At(c, HorizontalAlignment.Center, VerticalAlignment.Center));
            Every(TimeSpan.FromSeconds(1), () =>
            {
                var n = _demo ? new DateTime(2026, 12, 23, 10, 9, 36) : DateTime.Now;
                ((RotateTransform)h.RenderTransform).Angle = n.Hour % 12 * 30 + n.Minute * .5;
                ((RotateTransform)m.RenderTransform).Angle = n.Minute * 6 + n.Second * .1;
                ((RotateTransform)s.RenderTransform).Angle = n.Second * 6;
            });
        }

        void Calendar(int shift)
        {
            _body.Children.Clear();
            var today = _demo ? new DateTime(2026, 12, 23) : DateTime.Today;
            var first = new DateTime(today.Year, today.Month, 1).AddMonths(shift);
            var d = new DockPanel();
            var head = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            var title = T(Up(first.ToString("MMMM yyyy", Es)), 16, null, true);
            head.Children.Add(At(title, HorizontalAlignment.Center, VerticalAlignment.Center));
            head.Children.Add(At(Tap(M(T("‹", 20, Main), 8, -4, 12, 0), () => Calendar(shift - 1)), HorizontalAlignment.Left, VerticalAlignment.Center));
            head.Children.Add(At(Tap(M(T("›", 20, Main), 12, -4, 8, 0), () => Calendar(shift + 1)), HorizontalAlignment.Right, VerticalAlignment.Center));
            DockPanel.SetDock(head, Dock.Top);
            var g = new UniformGrid { Columns = 7 };
            foreach (var n in L.Week()) g.Children.Add(At(T(n, 12, Main, true), HorizontalAlignment.Center, VerticalAlignment.Center));
            var from = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
            for (int i = 0; i < 42; i++)
            {
                var day = from.AddDays(i);
                bool on = day == today, inside = day.Month == first.Month;
                var t = At(T(day.Day.ToString(), 13, on ? B(Dark(_k.Accent) ? "#FFFFFF" : "#15101A") : inside ? Ink : B(_k.Ink, .3), on), HorizontalAlignment.Center, VerticalAlignment.Center);
                var cell = new Grid();
                if (on) cell.Children.Add(new Ellipse { Width = 25, Height = 25, Fill = Main });
                cell.Children.Add(t);
                g.Children.Add(cell);
            }
            _body.Children.Add(W(d, head, g));
            if (!_demo && _tick == null) { var last = today; Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today == last) return; last = DateTime.Today; Calendar(0); }); }
        }

        static bool Dark(string c) { var x = C(c); return x.R * .3 + x.G * .59 + x.B * .11 < 130; }

        StackPanel Title(string text, UIElement right = null)
        {
            FrameworkElement icon = Gem(19) is { } jewel ? M(jewel, -2, 0, 7, 0) : new System.Windows.Shapes.Path { Data = _k.Name == "Rosa Degradado" ? Geometry.Parse("M0,12 A12,12 0 1 1 24,12 A12,12 0 1 1 0,12 Z") : Shape("Corazones"), Fill = Main, Stretch = Stretch.Uniform, Width = 13, Height = 13, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var g = new Grid();
            g.Children.Add(W(new StackPanel { Orientation = Orientation.Horizontal }, icon, T(text, 16, null, true)));
            if (right != null) g.Children.Add(right);
            return M(W(new StackPanel(), g), 0, 0, 0, 8);
        }

        void Notes()
        {
            var d = new DockPanel();
            var t = Title("Notas");
            DockPanel.SetDock(t, Dock.Top);
            var box = new TextBox { Text = _w.Get("texto"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ink, CaretBrush = Main, SelectionBrush = Main, FontSize = 14, IsReadOnly = _demo, Focusable = !_demo, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new Thickness(0) };
            // Se guarda un poco después de dejar de escribir, no con cada letra.
            var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            void Keep() { wait.Stop(); if (box.Text != _w.Get("texto")) { string s = box.Text; _w.Set["texto"] = s; _change(w => w.Set["texto"] = s); } }
            if (!_demo) { wait.Tick += (s, e) => Keep(); box.TextChanged += (s, e) => { wait.Stop(); wait.Start(); }; box.LostKeyboardFocus += (s, e) => Keep(); Unloaded += (s, e) => Keep(); }
            _body.Children.Add(W(d, t, box));
        }

        FrameworkElement Plus(Action a) => At(Tap(M(T("+", 20, Main, true), 10, -5, 2, 0), a, "Añadir"), HorizontalAlignment.Right, VerticalAlignment.Center);

        /// <summary>Un renglón para escribir algo nuevo dentro del propio widget.</summary>
        void Ask(Panel where, string hint, Action<string> ok)
        {
            if (where.Children.OfType<TextBox>().Any()) return;
            var box = new TextBox { Background = B(_k.Ink, .1), Foreground = Ink, CaretBrush = Main, BorderBrush = Main, FontSize = 13.5, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 7), ToolTip = L.T(hint) };
            void Done(bool keep) { if (!where.Children.Contains(box)) return; where.Children.Remove(box); if (keep && box.Text.Trim().Length > 0) ok(box.Text.Trim()); }
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) Done(true); if (e.Key == Key.Escape) Done(false); };
            box.LostKeyboardFocus += (s, e) => Done(true);
            where.Children.Insert(0, box);
            box.Focus();
        }

        void Lines(Action<List<WidgetLine>> edit) { edit(_w.Lines); var copy = _w.Lines.ToList(); _change(w => w.Lines = copy); _body.Children.Clear(); Draw(); }

        void Tasks()
        {
            var list = new StackPanel();
            foreach (var l in _w.Lines)
            {
                var ring = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1.6), BorderBrush = Main, Background = l.Done ? Main : Brushes.Transparent, Margin = new Thickness(0, 0, 10, 0), Child = l.Done ? At(T("✓", 11, B(Dark(_k.Accent) ? "#FFFFFF" : "#15101A"), true), HorizontalAlignment.Center, VerticalAlignment.Center) : null, VerticalAlignment = VerticalAlignment.Center };
                var t = T(l.Text, 14, l.Done ? Soft : Ink);
                if (l.Done) t.TextDecorations = TextDecorations.Strikethrough;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                DockPanel.SetDock(ring, Dock.Left);
                var x = Tap(T("×", 15, B(_k.Ink, .4)), () => Lines(a => a.Remove(l)), "Quitar");
                DockPanel.SetDock(x, Dock.Right);
                list.Children.Add(W(row, x, Tap(W(new DockPanel(), ring, t), () => Lines(a => l.Done = !l.Done))));
            }
            if (_w.Lines.Count == 0) list.Children.Add(T("Pulsa + para añadir una.", 13, Soft));
            Listed("Tareas", list, () => Ask(list, "Escribe y pulsa Intro", s => Lines(a => a.Add(new WidgetLine { Text = s }))));
        }

        void Listed(string title, StackPanel list, Action add)
        {
            var d = new DockPanel();
            var t = Title(title, Plus(add));
            DockPanel.SetDock(t, Dock.Top);
            _body.Children.Add(W(d, t, new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }));
        }

        /// <summary>«18:30 Llamar a mamá», «24/12 20:00 Cena» o solo el texto.</summary>
        public static WidgetLine Parse(string s, DateTime now)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^(?:(\d{1,2})/(\d{1,2})\s+)?(\d{1,2})[:.](\d{2})\s+(.+)$");
            if (!m.Success) return new WidgetLine { Text = s };
            int h = int.Parse(m.Groups[3].Value), n = int.Parse(m.Groups[4].Value);
            if (h > 23 || n > 59) return new WidgetLine { Text = s };
            var when = now.Date.AddHours(h).AddMinutes(n);
            if (m.Groups[1].Success)
            {
                int day = int.Parse(m.Groups[1].Value), month = int.Parse(m.Groups[2].Value);
                if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(now.Year, month)) return new WidgetLine { Text = s };
                when = new DateTime(now.Year, month, day, h, n, 0);
                if (when < now.AddDays(-1)) when = when.AddYears(1);
            }
            else if (when <= now) when = when.AddDays(1);
            return new WidgetLine { Text = m.Groups[5].Value, When = when };
        }

        void Reminders()
        {
            var list = new StackPanel();
            var now = DateTime.Now;
            var items = _demo ? new List<WidgetLine> { new WidgetLine { Text = "Llamar a mamá", When = now.Date.AddHours(18.5) }, new WidgetLine { Text = "Cena", When = now.Date.AddDays(1).AddHours(21) } } : _w.Lines.OrderBy(l => l.When ?? DateTime.MaxValue).ToList();
            foreach (var l in items)
            {
                bool due = l.When <= now && !_demo;
                var when = T(l.When == null ? "" : (l.When.Value.Date == now.Date ? L.T("Hoy") : l.When.Value.Date == now.Date.AddDays(1) ? L.T("Mañana") : l.When.Value.ToString("d MMM", Es)) + " " + l.When.Value.ToString("HH:mm"), 12, due ? B(Dark(_k.Accent) ? "#FFFFFF" : "#15101A") : Main, true);
                var row = new DockPanel();
                var x = Tap(T("✓", 14, due ? when.Foreground : B(_k.Ink, .5)), () => Lines(a => a.Remove(l)), "Hecho");
                DockPanel.SetDock(x, Dock.Right);
                var text = W(new StackPanel(), T(l.Text, 14, due ? when.Foreground : Ink), l.When == null ? null : when);
                list.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = due ? Main : B(_k.Ink, .07), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 7), Child = W(row, x, text) });
            }
            if (items.Count == 0) list.Children.Add(T("Pulsa + y escribe, por ejemplo:\n18:30 Llamar a mamá", 13, Soft));
            Listed("Recordatorios", list, () => Ask(list, "Hora y texto: 18:30 Llamar. También 24/12 20:00 Cena", s => Lines(a => a.Add(Parse(s, DateTime.Now)))));
            if (!_demo && _tick == null) Every(TimeSpan.FromSeconds(10), () =>
            {
                var ring = _w.Lines.Where(l => l.When <= DateTime.Now && !l.Told).ToList();
                if (ring.Count == 0 || _body.Children.Count == 0) return;
                System.Media.SystemSounds.Asterisk.Play();
                Dispatcher.BeginInvoke(new Action(() => Lines(a => { foreach (var l in ring) l.Told = true; })));
            });
        }

        void Photos()
        {
            var round = new CornerRadius(Math.Max(0, _k.Round - 6) / _z);
            var pic = new Border { CornerRadius = round, Background = B(_k.Ink, .08) };
            _body.Children.Add(pic);
            // El nombre de la foto, si se le pone.
            string label = _w.Get("texto");
            if (label.Length > 0)
            {
                pic.Margin = new Thickness(0, 0, 0, 36);
                var name = T(label, 19, G(_k.Accent, _k.Accent2, 0), true);
                name.TextWrapping = TextWrapping.NoWrap;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                _body.Children.Add(M(At(name, HorizontalAlignment.Center, VerticalAlignment.Bottom), 6, 0, 6, 4));
            }
            var files = new List<string>();
            string path = _w.Get("ruta");
            try { if (Directory.Exists(path)) files = Directory.GetFiles(path).Where(f => Walls.Types.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(2000).ToList(); else if (File.Exists(path)) files.Add(path); } catch (Exception ex) when (Packs.IsFileError(ex)) { }
            if (files.Count == 0)
            {
                pic.Background = G(_k.Accent, _k.Accent2);
                pic.Child = At(W(new StackPanel(), At(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,20 L9,6 L15,15 L19,10 L26,20 Z M20,3 A2.6,2.6 0 1 0 20.1,3 Z"), Fill = Brushes.White, Stretch = Stretch.Uniform, Width = 66 }, HorizontalAlignment.Center, VerticalAlignment.Center), _demo ? null : M(T("Elige tu foto en Editar", 13, Brushes.White), 0, 10, 0, 0)), HorizontalAlignment.Center, VerticalAlignment.Center);
                return;
            }
            int n = Random.Shared.Next(files.Count);
            void Next()
            {
                for (int tries = 0; tries < Math.Min(files.Count, 5); tries++)
                    try { pic.Background = new ImageBrush(Walls.Picture(files[n++ % files.Count], (int)Math.Min(1600, _w.W * 1.5))) { Stretch = Stretch.UniformToFill }; return; }
                    catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is InvalidOperationException || ex is OverflowException || ex is COMException) { }
            }
            if (files.Count == 1) Next();
            else { Every(TimeSpan.FromSeconds(double.TryParse(_w.Get("cada", "30"), out double s) ? Math.Max(5, s) : 30), Next); pic.MouseLeftButtonUp += (o, e) => Next(); }
        }

        void Phrase()
        {
            var t = T(_w.Get("texto"), 21, G(_k.Accent, _k.Accent2, 0), true);
            t.TextAlignment = TextAlignment.Center;
            _body.Children.Add(At(t, HorizontalAlignment.Center, VerticalAlignment.Center));
        }

        void Countdown()
        {
            var big = T("", 46, G(_k.Accent, _k.Accent2, 0), true);
            var small = T("", 14, Soft);
            var name = T(_w.Get("texto"), 17, null, true);
            _body.Children.Add(At(W(new StackPanel { Orientation = Orientation.Horizontal }, big, M(At(W(new StackPanel(), name, small), HorizontalAlignment.Left, VerticalAlignment.Center), 16, 0, 0, 0)), HorizontalAlignment.Center, VerticalAlignment.Center));
            Every(TimeSpan.FromMinutes(1), () =>
            {
                if (!DateTime.TryParse(_w.Get("dia"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) { big.Text = "?"; return; }
                int n = (d.Date - (_demo ? new DateTime(2026, 12, 23) : DateTime.Today)).Days;
                big.Text = n == 0 ? L.T("¡Hoy!") : Math.Abs(n).ToString();
                small.Text = L.T(n == 0 ? "Ya ha llegado" : n > 0 ? (n == 1 ? "día para que llegue" : "días para que llegue") : "días desde entonces");
            });
        }

        void Habits()
        {
            var today = _demo ? new DateTime(2026, 12, 23) : DateTime.Today;
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var list = new StackPanel();
            Grid Row(UIElement left, IEnumerable<UIElement> cells, UIElement end)
            {
                var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(left);
                int c = 1;
                foreach (var x in cells) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); SetColumn(x, c++); g.Children.Add(x); }
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                if (end != null) { SetColumn(end, c); g.Children.Add(end); }
                return g;
            }
            list.Children.Add(Row(new Grid(), L.Week().Select((x, i) => (UIElement)At(T(x, 11, i == (today - monday).Days ? Main : Soft, true), HorizontalAlignment.Center, VerticalAlignment.Center)), null));
            int r = 0;
            foreach (var l in _w.Lines)
            {
                int line = r++;
                var name = T(l.Text, 13.5);
                name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
                list.Children.Add(Row(name, Enumerable.Range(0, 7).Select(i =>
                {
                    string key = monday.AddDays(i).ToString("yyyy-MM-dd");
                    bool on = _demo ? (i + line) % 3 != 0 && i < 3 : l.Days.Contains(key);
                    return (UIElement)At(Tap(new Ellipse { Width = 16, Height = 16, Stroke = Main, StrokeThickness = 1.5, Fill = on ? Main : Brushes.Transparent }, () => Lines(a => { if (!l.Days.Remove(key)) l.Days.Add(key); })), HorizontalAlignment.Center, VerticalAlignment.Center);
                }), Tap(T("×", 14, B(_k.Ink, .35)), () => Lines(a => a.Remove(l)), "Quitar")));
            }
            Listed("Hábitos", list, () => Ask(list, "Escribe y pulsa Intro", s => Lines(a => a.Add(new WidgetLine { Text = s }))));
            if (!_demo && _tick == null) { var last = today; Every(TimeSpan.FromMinutes(1), () => { if (DateTime.Today == last) return; last = DateTime.Today; _body.Children.Clear(); Draw(); }); }
        }

        // ---------- Tu PC ----------

        [StructLayout(LayoutKind.Sequential)] struct Memory { public uint Length, Load; public ulong Total, Free, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        void Pc()
        {
            var p = new StackPanel();
            p.Children.Add(Title("Tu PC"));
            (TextBlock, ColumnDefinition, ColumnDefinition) Bar(string name, string from, string to)
            {
                var v = At(T("", 12.5, Soft), HorizontalAlignment.Right, VerticalAlignment.Center);
                var g = new Grid { Height = 8, Margin = new Thickness(0, 4, 0, 10) };
                var a = new ColumnDefinition(); var b = new ColumnDefinition();
                g.ColumnDefinitions.Add(a); g.ColumnDefinitions.Add(b);
                var back = new Border { CornerRadius = new CornerRadius(4), Background = B(_k.Ink, .12) };
                SetColumnSpan(back, 2);
                g.Children.Add(back);
                g.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = G(from, to, 0) });
                p.Children.Add(W(new Grid(), T(name, 13), v));
                p.Children.Add(g);
                return (v, a, b);
            }
            void Put((TextBlock, ColumnDefinition, ColumnDefinition) b, double part, string text) { part = Math.Clamp(part, 0, 1); b.Item1.Text = L.T(text); b.Item2.Width = new GridLength(Math.Max(part, .02), GridUnitType.Star); b.Item3.Width = new GridLength(1 - Math.Max(part, .02) + 1e-6, GridUnitType.Star); }
            var cpu = Bar("Procesador", _k.Accent, _k.Accent2);
            var ram = Bar("Memoria", _k.Accent2, _k.Accent);
            _body.Children.Add(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false });
            if (_demo) { Put(cpu, .23, "23 %"); Put(ram, .46, "14,7 de 32 GB"); Put(Bar("C:", _k.Accent, _k.Accent2), .7, "512 GB libres"); return; }
            var disks = new List<(DriveInfo d, (TextBlock, ColumnDefinition, ColumnDefinition) b)>();
            try { foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Take(8)) disks.Add((d, Bar(d.Name.TrimEnd('\\'), _k.Accent, _k.Accent2))); } catch (IOException) { }
            long i0 = 0, t0 = 0;
            int turn = 0;
            Every(TimeSpan.FromSeconds(3), () =>
            {
                if (GetSystemTimes(out long i, out long k, out long u)) { if (t0 != 0 && k + u > t0) { double x = 1 - (double)(i - i0) / (k + u - t0); Put(cpu, x, Math.Round(Math.Clamp(x, 0, 1) * 100) + " %"); } i0 = i; t0 = k + u; }
                var m = new Memory { Length = (uint)Marshal.SizeOf<Memory>() };
                if (GlobalMemoryStatusEx(ref m)) Put(ram, m.Load / 100d, L.F("{0} de {1} GB", ((m.Total - m.Free) / 1073741824d).ToString("0.#", Es), Math.Round(m.Total / 1073741824d)));
                if (turn++ % 20 == 0) foreach (var (d, b) in disks) try { Put(b, 1 - (double)d.TotalFreeSpace / d.TotalSize, d.TotalFreeSpace >= 1099511627776 ? L.F("{0} TB libres", (d.TotalFreeSpace / 1099511627776d).ToString("0.#", Es)) : L.F("{0} GB libres", d.TotalFreeSpace / 1073741824)); } catch (IOException) { }
            });
        }

        // ---------- Accesos ----------

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHDefExtractIconW(string file, int index, uint flags, out IntPtr big, IntPtr small, uint size);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        /// <summary>El icono que tenga el acceso directo (también si es de Personal Studio) o el del programa.</summary>
        public static BitmapSource IconOf(string file)
        {
            try
            {
                string from = file;
                const int index = 0;
                if (Path.GetExtension(file).Equals(".lnk", StringComparison.OrdinalIgnoreCase)) { var (target, icon) = Native.ReadLink(file); if (!string.IsNullOrEmpty(icon)) from = Environment.ExpandEnvironmentVariables(icon); else from = Environment.ExpandEnvironmentVariables(target ?? ""); }
                if (SHDefExtractIconW(from, index, 0, out IntPtr h, IntPtr.Zero, 96) != 0 || h == IntPtr.Zero) return null;
                try { var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b; } finally { DestroyIcon(h); }
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is COMException) { return null; }
        }

        public static void Open(string file)
        {
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || Packs.IsFileError(ex) || ex is InvalidOperationException) { MessageBox.Show(L.F("No se ha podido abrir:\n{0}", ex.Message), "Personal Studio"); }
        }

        void Launch()
        {
            var p = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var l in _w.Lines)
            {
                var icon = IconOf(l.Text);
                UIElement face = icon != null ? new Image { Source = icon, Width = 44, Height = 44 } : new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Background = Main };
                p.Children.Add(M(Tap(face, () => Open(l.Text), Path.GetFileNameWithoutExtension(l.Text)), 6, 4, 6, 4));
            }
            if (_demo) foreach (var c in new[] { _k.Accent, _k.Accent2, _k.Edge.Length == 7 ? _k.Edge : _k.Accent, _k.Edge2.Length == 7 ? _k.Edge2 : _k.Accent2 }) p.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(13), Background = G(c, _k.Accent2), Margin = new Thickness(7) });
            else if (_w.Lines.Count == 0) p.Children.Add(T("Añade programas en Editar", 13.5, Soft));
            _body.Children.Add(p);
        }

        void Spotify()
        {
            var note = new System.Windows.Shapes.Path { Data = Geometry.Parse("M8,18 A4,3.4 0 1 1 6,15 L6,3 L18,0 L18,14 A4,3.4 0 1 1 16,11 L16,5 L8,7 Z"), Fill = Main, Stretch = Stretch.Uniform, Width = 22, Height = 22, Margin = new Thickness(0, 0, 12, 0) };
            var row = At(W(new StackPanel { Orientation = Orientation.Horizontal }, note, T("Abrir mi música", 15.5, null, true)), HorizontalAlignment.Center, VerticalAlignment.Center);
            var tap = Tap(row, () => { string f = _w.Get("ruta"); if (File.Exists(f)) Open(f); else MessageBox.Show(L.T("Dime dónde está tu programa de música: Personal Studio → Widgets → Editar."), "Personal Studio"); }, "Abre tu programa de música");
            _body.Children.Add(tap);
        }

        // ---------- El tiempo (Open-Meteo, sin cuenta) ----------

        static readonly HttpClient Net = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        static readonly Dictionary<string, (DateTime at, double now, double hi, double lo, int code, bool day, string place)> Known = new Dictionary<string, (DateTime, double, double, double, int, bool, string)>();

        static async Task<(DateTime at, double now, double hi, double lo, int code, bool day, string place)> Ask(string city)
        {
            using var g = JsonDocument.Parse(await Net.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + L.Culture.TwoLetterISOLanguageName + "&name=" + Uri.EscapeDataString(city)));
            if (!g.RootElement.TryGetProperty("results", out var found) || found.GetArrayLength() == 0) throw new InvalidDataException("No encuentro esa ciudad");
            var p = found[0];
            string N(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);
            using var w = JsonDocument.Parse(await Net.GetStringAsync($"https://api.open-meteo.com/v1/forecast?latitude={N(p.GetProperty("latitude").GetDouble())}&longitude={N(p.GetProperty("longitude").GetDouble())}&current=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1"));
            var c = w.RootElement.GetProperty("current"); var d = w.RootElement.GetProperty("daily");
            return (DateTime.Now, c.GetProperty("temperature_2m").GetDouble(), d.GetProperty("temperature_2m_max")[0].GetDouble(), d.GetProperty("temperature_2m_min")[0].GetDouble(), c.GetProperty("weather_code").GetInt32(), c.GetProperty("is_day").GetInt32() == 1, p.GetProperty("name").GetString());
        }

        static (string text, string kind) Sky(int c) => c switch { 0 => ("Despejado", "sol"), 1 => ("Casi despejado", "sol"), 2 => ("Nubes y claros", "claros"), 3 => ("Nublado", "nube"), 45 or 48 => ("Niebla", "nube"), >= 71 and <= 77 or 85 or 86 => ("Nieve", "nieve"), >= 95 => ("Tormenta", "lluvia"), >= 51 => ("Lluvia", "lluvia"), _ => ("", "nube") };

        FrameworkElement SkyArt(string kind, bool day)
        {
            var c = new Canvas { Width = 88, Height = 66 };
            void Put(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            if (kind is "sol" or "claros")
            {
                double x = kind == "sol" ? 18 : 40, y = kind == "sol" ? 7 : 0;
                if (day) Put(new Ellipse { Width = 48, Height = 48, Fill = G("#FFE79A", "#FFB36B", 90), Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Color = C("#FFD27A"), Opacity = .8 } }, x, y);
                else Put(new System.Windows.Shapes.Path { Data = Shape("Lunas"), Width = 44, Height = 44, Stretch = Stretch.Uniform, Fill = G("#FFF4D0", "#E3D2FF", 90), Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = C("#E3D2FF"), Opacity = .8 } }, x, y);
            }
            if (kind != "sol") Put(new System.Windows.Shapes.Path { Data = Geometry.Parse("M14,40 A13,13 0 0 1 14,14 A18,18 0 0 1 48,10 A15,15 0 0 1 56,40 Z"), Fill = G("#FFFFFF", _k.Accent2, 90) }, 4, 14);
            if (kind is "lluvia" or "nieve") for (int i = 0; i < 4; i++) Put(kind == "nieve" ? new Ellipse { Width = 6, Height = 6, Fill = Brushes.White } : new Rectangle { Width = 3.4, Height = 11, RadiusX = 2, RadiusY = 2, Fill = B("#8FD3FF"), RenderTransform = new RotateTransform(16) }, 17 + i * 13, 56);
            return c;
        }

        void Weather()
        {
            string city = _w.Get("ciudad");
            void Show(double now, double hi, double lo, int code, bool day, string place)
            {
                _body.Children.Clear();
                var (text, kind) = Sky(code);
                var words = W(new StackPanel(), M(T(Math.Round(now) + "°", 42, G(_k.Accent, _k.Accent2, 0), true), 0, -8, 0, -4), T(text, 14.5, null, true), T(L.F("Máx {0}°  Mín {1}°", Math.Round(hi), Math.Round(lo)), 12.5, Soft), M(T(place, 12.5, Main, true), 0, 4, 0, 0));
                _body.Children.Add(At(W(new StackPanel { Orientation = Orientation.Horizontal }, At(SkyArt(kind, day), HorizontalAlignment.Left, VerticalAlignment.Center), M(words, 20, 0, 0, 0)), HorizontalAlignment.Center, VerticalAlignment.Center));
            }
            void Say(string s) { _body.Children.Clear(); var t = T(s, 14, Soft); t.TextAlignment = TextAlignment.Center; _body.Children.Add(At(t, HorizontalAlignment.Center, VerticalAlignment.Center)); }
            if (_demo) { Show(17, 21, 9, 2, true, "Tu ciudad"); return; }
            if (city.Length == 0) { Say("Escribe tu ciudad en Editar"); return; }
            Say("Mirando el cielo…");
            async void Look()
            {
                if (Known.TryGetValue(city, out var k)) Show(k.now, k.hi, k.lo, k.code, k.day, k.place);
                if (Known.ContainsKey(city) && DateTime.Now - k.at < TimeSpan.FromMinutes(25)) return;
                try { k = Known[city] = await Ask(city); Show(k.now, k.hi, k.lo, k.code, k.day, k.place); }
                catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is InvalidDataException || ex is KeyNotFoundException || ex is InvalidOperationException) { if (!Known.ContainsKey(city)) Say(ex is InvalidDataException ? ex.Message : "Sin internet. Lo intento luego."); }
            }
            Every(TimeSpan.FromMinutes(5), Look);
        }
    }
}
