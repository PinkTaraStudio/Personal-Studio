using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace IconStudio
{
    /// <summary>El proceso de los widgets: solo existe mientras están encendidos.</summary>
    public sealed class WidgetHost
    {
        static WidgetHost _me;
        readonly Mutex _claim;
        readonly EventWaitHandle _bell = WidgetStore.OpenBell();
        readonly Dictionary<string, WidgetWindow> _open = new Dictionary<string, WidgetWindow>();
        readonly Dictionary<string, BitmapSource> _soft = new Dictionary<string, BitmapSource>();
        List<(Screen screen, string file)> _walls = new List<(Screen, string)>();
        int _position;
        EditBar _bar;
        public WidgetFile File { get; private set; }

        WidgetHost(Mutex claim) { _claim = claim; }

        public static bool Start()
        {
            var claim = WidgetStore.Claim(out bool first);
            if (!first) { claim.Dispose(); WidgetStore.Ring(); return false; }
            Settings.Load();
            _me = new WidgetHost(claim);
            var shine = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .4) };
            foreach (var (c, o) in new[] { ("#F9A8D4", 0d), ("#C4B5FD", .28), ("#93C5FD", .52), ("#86EFAC", .76), ("#FDE68A", 1d) }) shine.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c), o));
            shine.Freeze();
            Application.Current.Resources["AccentShine"] = shine;
            Application.Current.Resources["AccentBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FDA4CF"));
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _me.File = WidgetStore.Load();
            if (!_me.File.On) return false;
            WidgetRest.Start(_me.File.Moving, _me.File.Calm, _me.File.Saver);
            _me.LookBehind();
            _me.Show();
            ThreadPool.RegisterWaitForSingleObject(_me._bell, (s, t) => Application.Current?.Dispatcher.BeginInvoke(new Action(_me.Reload)), null, -1, false);
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => { if (e.Category == Microsoft.Win32.UserPreferenceCategory.Desktop) Application.Current.Dispatcher.BeginInvoke(new Action(_me.NewWall), DispatcherPriority.Background); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => Application.Current.Dispatcher.BeginInvoke(new Action(() => { foreach (var w in _me._open.Values) w.StayInside(); _me.NewWall(); }), DispatcherPriority.Background);
            return true;
        }

        void Reload()
        {
            var old = File;
            try { File = WidgetStore.Load(); } catch (Exception ex) when (Packs.IsFileError(ex)) { return; }
            if (!File.On) { foreach (var w in _open.Values.ToList()) w.Close(); Application.Current.Shutdown(); return; }
            WidgetRest.Start(File.Moving, File.Calm, File.Saver);
            Settings.Load();
            string was = L.Code;
            L.Use(Settings.Current.Lang);
            if (was != L.Code && _bar != null) { _bar.Close(); _bar = null; }
            Show();
        }

        void Show()
        {
            foreach (var id in _open.Keys.Where(k => !File.Items.Any(i => i.Id == k)).ToList()) { _open[id].Close(); _open.Remove(id); }
            foreach (var i in File.Items)
            {
                if (_open.TryGetValue(i.Id, out var w)) w.Put(i);
                else { _open[i.Id] = w = new WidgetWindow(this, i); w.Show(); }
            }
            if (File.Editing && _bar == null) { _bar = new EditBar(this); _bar.Show(); }
            if (!File.Editing && _bar != null) { _bar.Close(); _bar = null; }
        }

        /// <summary>Un cambio hecho desde el propio widget. No se vuelve a dibujar todo: ya está en pantalla.</summary>
        public void Change(string id, Action<WidgetItem> edit)
        {
            try { File = WidgetStore.Change(f => { var i = f.Items.FirstOrDefault(x => x.Id == id); if (i != null) edit(i); }); }
            catch (Exception ex) when (Packs.IsFileError(ex)) { }
        }
        public void ChangeAll(Action<WidgetFile> edit)
        {
            try { WidgetStore.Change(edit); Reload(); }
            catch (Exception ex) when (Packs.IsFileError(ex)) { MessageBox.Show(ex.Message, "Personal Studio"); }
        }

        // ---------- El cristal ----------

        void LookBehind() { _soft.Clear(); try { (_walls, _position) = Walls.Showing(); } catch (Exception ex) when (Engine.IsError(ex) || ex is COMException) { _walls.Clear(); } }
        void NewWall() { LookBehind(); foreach (var w in _open.Values) w.Glass(); }

        /// <summary>El trozo de fondo de pantalla bajo un rectángulo (en píxeles), desenfocado y pequeño.</summary>
        public BitmapSource Behind(Int32Rect px, double blur)
        {
            var hit = _walls.FirstOrDefault(w => px.X + px.Width / 2 >= w.screen.X && px.X + px.Width / 2 < w.screen.X + w.screen.W && px.Y + px.Height / 2 >= w.screen.Y && px.Y + px.Height / 2 < w.screen.Y + w.screen.H);
            if (hit.file == null || blur <= 0) return null;
            var s = hit.screen;
            string key = hit.file + "|" + blur;
            if (!_soft.TryGetValue(key, out var wide))
            {
                try
                {
                    // Una sola vez por fondo: la pantalla entera a un octavo, ya desenfocada.
                    var pic = Walls.Picture(hit.file, 640);
                    int w = Math.Max(8, s.W / 8), h = Math.Max(8, s.H / 8);
                    var img = new Image { Source = pic, Stretch = _position == 2 ? Stretch.Fill : _position == 3 ? Stretch.Uniform : Stretch.UniformToFill, Width = w + 40, Height = h + 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = new BlurEffect { Radius = blur / 2.6, KernelType = KernelType.Gaussian } };
                    var box = new Grid { Width = w, Height = h, ClipToBounds = true };
                    img.Margin = new Thickness(-20);
                    box.Children.Add(img);
                    box.Measure(new Size(w, h));
                    box.Arrange(new Rect(0, 0, w, h));
                    var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    r.Render(box);
                    r.Freeze();
                    wide = r;
                }
                catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is InvalidOperationException || ex is COMException) { wide = null; }
                _soft[key] = wide;
            }
            if (wide == null) return null;
            int x = Math.Clamp((px.X - s.X) / 8, 0, wide.PixelWidth - 2), y = Math.Clamp((px.Y - s.Y) / 8, 0, wide.PixelHeight - 2);
            var cut = new CroppedBitmap(wide, new Int32Rect(x, y, Math.Clamp(px.Width / 8, 1, wide.PixelWidth - x), Math.Clamp(px.Height / 8, 1, wide.PixelHeight - y)));
            cut.Freeze();
            return cut;
        }
    }

    /// <summary>Un widget en el escritorio: detrás de todas las ventanas, fuera de la barra y de Alt+Tab.</summary>
    public sealed class WidgetWindow : Window
    {
        readonly WidgetHost _host;
        WidgetItem _w;
        WidgetFace _face;
        string _shown;
        IntPtr _hwnd;
        static readonly string[] Typing = { "notas", "tareas", "avisos", "habitos", "agenda", "calculadora" };

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int c, uint f);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RectI r);
        [StructLayout(LayoutKind.Sequential)] struct RectI { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct WindowPos { public IntPtr Hwnd, After; public int X, Y, W, H; public uint Flags; }

        public WidgetWindow(WidgetHost host, WidgetItem w)
        {
            _host = host;
            _w = w;
            Title = "Widget · " + L.T(WidgetKind.Of(w.Kind).Name);
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SourceInitialized += (s, e) =>
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                // Ventana de herramienta: ni Alt+Tab, ni barra de tareas, ni zonas de FancyZones.
                int ex = GetWindowLong(_hwnd, -20) | 0x80;
                if (!Typing.Contains(_w.Kind)) ex |= 0x08000000;
                SetWindowLong(_hwnd, -20, ex);
                HwndSource.FromHwnd(_hwnd).AddHook(Hook);
                SetWindowPos(_hwnd, (IntPtr)1, 0, 0, 0, 0, 0x13);
            };
            Loaded += (s, e) => { StayInside(); Glass(); };
            Draw();
        }

        /// <summary>Siempre al fondo: ninguna ventana tuya queda tapada.</summary>
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
        {
            if (msg == 0x46) { var p = Marshal.PtrToStructure<WindowPos>(l); if ((p.Flags & 4) == 0) { p.After = (IntPtr)1; Marshal.StructureToPtr(p, l, false); } }
            return IntPtr.Zero;
        }

        WidgetLook Look => _w.Look ?? _host.File.Look;

        public void Put(WidgetItem w)
        {
            _w = w;
            Draw();
            Glass();
        }

        void Draw()
        {
            // Solo se rehace si algo ha cambiado de verdad: así no se pierde lo que se está escribiendo.
            string now = System.Text.Json.JsonSerializer.Serialize(new { _w, Look, _host.File.Editing, L.Code });
            if (now == _shown) return;
            _shown = now;
            Left = _w.X; Top = _w.Y; Width = _w.W; Height = _w.H;
            _face = new WidgetFace(_w, Look, edit => _host.Change(_w.Id, edit));
            Content = _host.File.Editing ? Edit() : (UIElement)_face;
        }

        public void Glass()
        {
            if (WidgetFace.Bare(_w.Kind) || _hwnd == IntPtr.Zero || !GetWindowRect(_hwnd, out var r)) return;
            _face.Behind(Look.Solid >= 1 ? null : _host.Behind(new Int32Rect(r.L + 8, r.T + 8, Math.Max(1, r.R - r.L - 16), Math.Max(1, r.B - r.T - 16)), Look.Blur));
        }

        /// <summary>Si se ha quitado una pantalla, vuelve a una que exista y sin meterse en la barra.</summary>
        public void StayInside()
        {
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
            Left = Math.Clamp(_w.X, l, Math.Max(l, l + SystemParameters.VirtualScreenWidth - _w.W));
            Top = Math.Clamp(_w.Y, t, Math.Max(t, t + SystemParameters.VirtualScreenHeight - _w.H));
            var a = SystemParameters.WorkArea;
            bool main = Left < SystemParameters.PrimaryScreenWidth && Left + _w.W > 0 && Top < SystemParameters.PrimaryScreenHeight && Top + _w.H > 0;
            if (main && Top + _w.H > a.Bottom && _w.H <= a.Height) Top = a.Bottom - _w.H;
            if (main && Top < a.Top) Top = a.Top;
        }

        /// <summary>La pantalla donde está, sin la barra.</summary>
        Rect Area()
        {
            var main = SystemParameters.WorkArea;
            if (Left + Width / 2 >= 0 && Left + Width / 2 < SystemParameters.PrimaryScreenWidth && Top + Height / 2 >= 0 && Top + Height / 2 < SystemParameters.PrimaryScreenHeight) return WidgetLayout.Inside(main);
            return WidgetLayout.Inside(new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight));
        }

        // ---------- Modo edición ----------

        static Brush B(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }

        UIElement Edit()
        {
            var g = new Grid();
            _face.IsHitTestVisible = false;
            g.Children.Add(_face);
            var frame = new Border { BorderBrush = B(_w.Locked ? "#88FFFFFF" : "#FDA4CF"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(12), Background = B("#01000000"), Cursor = _w.Locked ? Cursors.Arrow : Cursors.SizeAll, ToolTip = L.T(_w.Locked ? "Bloqueado: ábrele el candado para moverlo" : "Arrastra para moverlo") };
            frame.MouseLeftButtonDown += (s, e) =>
            {
                if (_w.Locked) return;
                if (e.ClickCount == 2) { new WidgetEditor(_host, _w).Show(); return; }
                try { DragMove(); } catch (InvalidOperationException) { return; }
                double step = _host.File.Grid ? 16 : 1, x = Math.Round(Left / step) * step, y = Math.Round(Top / step) * step;
                _w.X = x; _w.Y = y;
                StayInside();
                _w.X = Left; _w.Y = Top;
                if (!_host.File.Free) WidgetLayout.Fix(_w, _host.File.Items, Area());
                x = Left = _w.X; y = Top = _w.Y;
                _host.Change(_w.Id, i => { i.X = x; i.Y = y; });
                Glass();
            };
            g.Children.Add(frame);
            var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 6, 0) };
            Button Tool(string t, string tip, Action a) { var b = new Button { Style = (Style)Application.Current.Resources["FlatButton"], Content = LineArt.Label(t), ToolTip = L.T(tip), Width = 28, Height = 28, Padding = new Thickness(0), FontSize = 13, Margin = new Thickness(3, 0, 0, 0) }; b.Click += (s, e) => a(); tools.Children.Add(b); return b; }
            Tool("✎", "Editar", () => new WidgetEditor(_host, _w).Show());
            Tool(_w.Locked ? "🔒" : "🔓", _w.Locked ? "Desbloquear" : "Bloquear en su sitio", () => _host.ChangeAll(f => { var i = f.Items.FirstOrDefault(x => x.Id == _w.Id); if (i != null) i.Locked = !i.Locked; }));
            Tool("✕", "Quitar", () => { if (MessageBox.Show(L.F("¿Quitar este widget?{0}", _w.Lines.Count > 0 || _w.Kind == "notas" ? L.T(" Se pierde lo que tiene escrito.") : ""), "Personal Studio", MessageBoxButton.YesNo) == MessageBoxResult.Yes) _host.ChangeAll(f => f.Items.RemoveAll(x => x.Id == _w.Id)); });
            g.Children.Add(tools);
            if (!_w.Locked)
            {
                var grip = new Thumb { Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.SizeNWSE, ToolTip = L.T("Arrastra para cambiar el tamaño") };
                var f = new FrameworkElementFactory(typeof(Border));
                f.SetValue(Border.BackgroundProperty, B("#FDA4CF"));
                f.SetValue(Border.CornerRadiusProperty, new CornerRadius(8, 0, 10, 0));
                grip.Template = new ControlTemplate(typeof(Thumb)) { VisualTree = f };
                var kind = WidgetKind.Of(_w.Kind);
                grip.DragDelta += (s, e) => { Width = Math.Clamp(Width + e.HorizontalChange, kind.W * .5, 1600); Height = Math.Clamp(Height + e.VerticalChange, kind.H * .5, 1200); };
                grip.DragCompleted += (s, e) => { double step = _host.File.Grid ? 16 : 1, w = Math.Round(Width / step) * step, h = Math.Round(Height / step) * step; _host.ChangeAll(x => { var i = x.Items.FirstOrDefault(y => y.Id == _w.Id); if (i != null) { i.W = w; i.H = h; if (!x.Free) WidgetLayout.Fix(i, x.Items, Area()); } }); };
                g.Children.Add(grip);
            }
            return g;
        }
    }

    /// <summary>El cartelito para salir del modo edición.</summary>
    public sealed class EditBar : Window
    {
        public EditBar(WidgetHost host)
        {
            Title = L.T("Editando widgets"); FlowDirection = L.Flow;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            var ok = new Button { Style = (Style)Application.Current.Resources["PinkButton"], Content = L.T("Listo"), Height = 36, Padding = new Thickness(22, 0, 22, 0), FontWeight = FontWeights.SemiBold };
            ok.Click += (s, e) => host.ChangeAll(f => f.Editing = false);
            var t = new TextBlock { Text = L.T("Arrastra los widgets, estira la esquina o pulsa el lápiz."), Foreground = Brushes.White, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 18, 0) };
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            var tidy = new Button { Style = (Style)Application.Current.Resources["FlatButton"], Content = L.T("Ordenar"), Height = 36, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 8, 0), ToolTip = L.T("Los coloca solos en columnas. Los bloqueados no se mueven.") };
            tidy.Click += (s, e) => host.ChangeAll(f => WidgetLayout.Tidy(f.Items, WidgetLayout.Inside(SystemParameters.WorkArea)));
            p.Children.Add(t); p.Children.Add(tidy); p.Children.Add(ok);
            var b = new Border { Background = Brushes.Black, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(20), Padding = new Thickness(16, 10, 10, 10), Child = p, BorderBrush = (Brush)new BrushConverter().ConvertFrom("#FDA4CF") };
            b.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch (InvalidOperationException) { } };
            Content = b;
            Loaded += (s, e) => { Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - ActualWidth) / 2; Top = SystemParameters.WorkArea.Top + 24; };
        }
    }

    /// <summary>Los ajustes de un widget: lo que enseña y cómo se ve.</summary>
    public sealed class WidgetEditor : Window
    {
        readonly WidgetHost _host;
        readonly WidgetItem _w;
        readonly StackPanel _p = new StackPanel { Margin = new Thickness(22) };
        WidgetLook _look;

        static Style S(string k) => (Style)Application.Current.Resources[k];

        public WidgetEditor(WidgetHost host, WidgetItem w)
        {
            _host = host; _w = w; _look = (w.Look ?? host.File.Look).Copy();
            Title = L.T("Editar") + " · " + L.T(WidgetKind.Of(w.Kind).Name); FlowDirection = L.Flow;
            Width = 420; Height = 720; Background = Brushes.Black; Foreground = Brushes.White; Topmost = true; ShowInTaskbar = false; FontFamily = new FontFamily("Tahoma"); FontSize = 13.5;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SourceInitialized += (s, e) => Glass.SetBorder(this, null);
            Content = new ScrollViewer { Content = _p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Build();
        }

        void Save(Action<WidgetItem> edit) => _host.ChangeAll(f => { var i = f.Items.FirstOrDefault(x => x.Id == _w.Id); if (i != null) edit(i); });
        void Style2() { var l = _look.Copy(); _w.Look = l; Save(i => i.Look = l); }

        void Head(string t) => _p.Children.Add(new TextBlock { Text = L.T(t), FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, _p.Children.Count == 0 ? 0 : 18, 0, 10) });
        void Row(string label, UIElement e)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = L.T(label), VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(e, 1);
            g.Children.Add(e);
            _p.Children.Add(g);
        }
        Button Btn(string t, Action a, bool main = false) { var b = new Button { Style = S(main ? "PinkButton" : "FlatButton"), Content = L.T(t), Height = 34, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left }; b.Click += (s, e) => a(); return b; }
        void Text(string label, string key, string usual = "", Func<string, string> clean = null)
        {
            var t = new TextBox { Style = S("Field"), Text = _w.Get(key, usual) };
            void Keep() { string v = clean == null ? t.Text.Trim() : clean(t.Text.Trim()); if (v == null) { t.Text = _w.Get(key, usual); return; } if (v == _w.Get(key, usual)) return; _w.Set[key] = v; Save(i => i.Set[key] = v); }
            t.LostKeyboardFocus += (s, e) => Keep();
            t.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keep(); };
            Closing += (s, e) => Keep();
            Row(label, t);
        }
        void Pick(string label, string[] names, string now, Action<string> set)
        {
            var c = new ComboBox { Style = S("GlassCombo") };
            foreach (var n in names) c.Items.Add(L.T(n));
            c.SelectedIndex = Array.IndexOf(names, now);
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0) set(names[c.SelectedIndex]); };
            Row(label, c);
        }
        void Slide(string label, double min, double max, double now, Action<double> set)
        {
            var s = new Slider { Minimum = min, Maximum = max, Value = now, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            wait.Tick += (o, e) => { wait.Stop(); set(s.Value); Style2(); };
            s.ValueChanged += (o, e) => { wait.Stop(); wait.Start(); };
            Row(label, s);
        }
        void Paint(string label, string now, Action<string> set)
        {
            var p = new DockPanel();
            var dot = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 8, 0) };
            var t = new TextBox { Style = S("Field"), Text = now.Length == 9 ? "#" + now[3..] : now };
            void Dot() { dot.Background = (Brush)new BrushConverter().ConvertFrom(t.Text); }
            Dot();
            void Keep()
            {
                string v = "#" + t.Text.Trim().TrimStart('#').ToUpperInvariant();
                if (!System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9A-F]{6}$")) { t.Text = now; return; }
                if (string.Equals(v, now, StringComparison.OrdinalIgnoreCase)) return;
                now = t.Text = v; Dot(); set(v); _look.Name = "A tu gusto"; Style2();
            }
            t.LostKeyboardFocus += (s, e) => Keep();
            t.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keep(); };
            p.Children.Add(dot); p.Children.Add(t);
            Row(label, p);
        }

        static string Number(string s) => double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) && n > 0 && n <= 600 ? n.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : null;
        static FrameworkElement Gap(FrameworkElement e) { e.Margin = new Thickness(0, 18, 0, 0); return e; }
        void Put(string line) { _w.Lines.Add(new WidgetLine { Text = line }); var all = _w.Lines.ToList(); Save(i => i.Lines = all); Dispatcher.BeginInvoke(new Action(Build)); }
        void Listed(Func<string, string> name) { foreach (var l in _w.Lines.ToList()) { var line = l; Row(name(l.Text), Btn("Quitar", () => { _w.Lines.Remove(line); var all = _w.Lines.ToList(); Save(i => i.Lines = all); Build(); })); } }
        void Type(string hint, Action<string> ok)
        {
            var t = new TextBox { Style = S("Field"), ToolTip = L.T(hint) };
            void Go() { string v = t.Text.Trim(); if (v.Length > 0) ok(v); }
            t.KeyDown += (s, e) => { if (e.Key == Key.Enter) Go(); };
            _p.Children.Add(new TextBlock { Text = L.T(hint), Opacity = .65, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });
            _p.Children.Add(t);
            var b = Btn("Añadir", Go); b.Margin = new Thickness(0, 8, 0, 12); _p.Children.Add(b);
        }
        void Sound()
        {
            string now = _w.Get("sonido");
            Row("Alarma", new TextBlock { Text = now.Length > 0 ? Path.GetFileNameWithoutExtension(now) : L.T("El aviso de Windows"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            _p.Children.Add(Btn("Elegir sonido (WAV)…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Sonidos|*.wav"), InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media") }; if (d.ShowDialog(this) == true) { _w.Set["sonido"] = d.FileName; Save(i => i.Set["sonido"] = d.FileName); Build(); } }));
        }

        void Build()
        {
            _p.Children.Clear();
            switch (_w.Kind)
            {
                case "reloj": Head("Reloj"); Pick("Segundos", new[] { "No", "Sí" }, _w.Get("segundos") == "si" ? "Sí" : "No", v => Save(i => i.Set["segundos"] = v == "Sí" ? "si" : "no")); break;
                case "gigante":
                    Head("Reloj gigante");
                    void Choose(string label, string key, string[] names, string usual) => Pick(label, names, _w.Get(key, usual), v => { _w.Set[key] = v; Save(i => i.Set[key] = v); });
                    Choose("Forma", "forma", WidgetFace.ClockShapes, WidgetFace.ClockShapes[0]);
                    Choose("Color", "color", WidgetFace.ClockColours, WidgetFace.ClockColours[0]);
                    Choose("Fecha", "fecha", WidgetFace.ClockDates, WidgetFace.ClockDates[0]);
                    Choose("Segundos", "segundos", new[] { "No", "Sí" }, "No");
                    _p.Children.Add(new TextBlock { Text = L.T("Para hacerlo más grande, arrastra la esquina de abajo a la derecha."), TextWrapping = TextWrapping.Wrap, Opacity = .65, FontSize = 12 }); break;
                case "papelera":
                    Head("Papelera grande");
                    void Bin(string label, string key, string[] names) => Pick(label, names, _w.Get(key, names[0]), v => { _w.Set[key] = v; Save(i => i.Set[key] = v); });
                    Bin("Cuál", "cual", WidgetFace.BinNames); Bin("Debajo", "debajo", WidgetFace.BinWords);
                    _p.Children.Add(new TextBlock { Text = L.T("Un clic la abre. No borra nada. Para hacerla más grande, arrastra la esquina de abajo a la derecha."), TextWrapping = TextWrapping.Wrap, Opacity = .65, FontSize = 12 }); break;
                case "tiempo": Head("El tiempo"); Text("Tu ciudad", "ciudad"); _p.Children.Add(new TextBlock { Text = L.T("Se mira en Open-Meteo cada media hora. Solo se envía el nombre de la ciudad."), TextWrapping = TextWrapping.Wrap, Opacity = .65, FontSize = 12 }); break;
                case "frase": Head("Tu frase"); Text("Texto", "texto"); break;
                case "cuenta":
                    Head("Cuenta atrás"); Text("Qué esperas", "texto");
                    Row("Qué día", Date()); break;
                case "fotos":
                    Head("Fotos");
                    Text("Su nombre", "texto");
                    _p.Children.Add(Btn("Elegir una foto…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Imágenes|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif") }; if (d.ShowDialog(this) == true) Save(i => i.Set["ruta"] = d.FileName); }));
                    _p.Children.Add(Btn("Elegir una carpeta…", () => { var d = new Microsoft.Win32.OpenFolderDialog(); if (d.ShowDialog(this) == true) Save(i => i.Set["ruta"] = d.FolderName); }));
                    Pick("Cambiar cada", new[] { "10 segundos", "30 segundos", "1 minuto", "5 minutos", "1 hora" }, _w.Get("cada", "30") switch { "10" => "10 segundos", "60" => "1 minuto", "300" => "5 minutos", "3600" => "1 hora", _ => "30 segundos" }, v => Save(i => i.Set["cada"] = v switch { "10 segundos" => "10", "1 minuto" => "60", "5 minutos" => "300", "1 hora" => "3600", _ => "30" })); break;
                case "accesos":
                    Head("Programas");
                    _p.Children.Add(Btn("Añadir programas…", () =>
                    {
                        var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = L.T("Programas y accesos|*.lnk;*.exe;*.url"), DereferenceLinks = false };
                        if (d.ShowDialog(this) != true) return;
                        foreach (var x in d.FileNames) if (!_w.Lines.Any(l => l.Text == x)) _w.Lines.Add(new WidgetLine { Text = x });
                        var all = _w.Lines.ToList(); Save(i => i.Lines = all); Build();
                    }));
                    foreach (var l in _w.Lines.ToList()) { var line = l; Row(Path.GetFileNameWithoutExtension(l.Text), Btn("Quitar", () => { _w.Lines.Remove(line); var all = _w.Lines.ToList(); Save(i => i.Lines = all); Build(); })); }
                    break;
                case "pomodoro":
                    Head("Pomodoro"); Text("Trabajo (min)", "trabajo", "25", Number); Text("Descanso (min)", "descanso", "5", Number); Text("Largo (min)", "largo", "15", Number); Sound(); break;
                case "crono": Head("Temporizador"); Text("Minutos", "minutos", "10", Number); Text("Qué dice al sonar", "texto"); Sound(); break;
                case "agua": Head("Agua"); Text("Vasos al día", "vasos", "8", Number); break;
                case "sol": Head("Amanecer y atardecer"); Text("Tu ciudad", "ciudad"); _p.Children.Add(new TextBlock { Text = L.T("Se mira en Open-Meteo una vez al día. Solo se envía el nombre de la ciudad."), TextWrapping = TextWrapping.Wrap, Opacity = .65, FontSize = 12 }); break;
                case "mundo":
                    Head("Ciudades");
                    Pick("Añadir", WidgetFace.Cities.Select(c => c.name).Where(c => !_w.Lines.Any(l => l.Text == c)).ToArray(), null, v => Put(v));
                    Listed(l => l); break;
                case "webs":
                    Head("Webs");
                    Type("youtube.com   o   Mi web = https://…", v => { if (WidgetFace.Site(v) != null) Put(v); else MessageBox.Show(L.T("Eso no parece una web. Por ejemplo: youtube.com"), "Personal Studio"); });
                    Listed(l => WidgetFace.Site(l)?.name ?? l); break;
                case "carpetas":
                    Head("Carpetas");
                    _p.Children.Add(Btn("Añadir una carpeta…", () => { var d = new Microsoft.Win32.OpenFolderDialog(); if (d.ShowDialog(this) == true) Put(d.FolderName); }));
                    Listed(l => Path.GetFileName(l.TrimEnd('\\')) is { Length: > 0 } n ? n : l); break;
                case "paleta":
                    Head("Colores");
                    _p.Children.Add(new TextBlock { Text = L.T("Sin colores tuyos salen los de la colección."), Opacity = .65, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) });
                    Type("#F9A8D4", v => { v = "#" + v.TrimStart('#').ToUpperInvariant(); if (System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9A-F]{6}$")) Put(v); else MessageBox.Show(L.T("Son seis cifras o letras, como #F9A8D4."), "Personal Studio"); });
                    Listed(l => l); break;
                case "gif":
                    Head("Tu GIF");
                    _p.Children.Add(new TextBlock { Text = File.Exists(_w.Get("ruta")) ? Path.GetFileName(_w.Get("ruta")) : L.T("Todavía no has elegido ninguno"), TextWrapping = TextWrapping.Wrap, Opacity = .65, Margin = new Thickness(0, 0, 0, 8) });
                    _p.Children.Add(Btn("Elegir un GIF…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("GIF e imágenes|*.gif;*.png;*.jpg;*.jpeg;*.webp") }; if (d.ShowDialog(this) == true) { _w.Set["ruta"] = d.FileName; Save(i => i.Set["ruta"] = d.FileName); Build(); } })); break;
                case var k when k.StartsWith("d_"):
                    Head("Dibujo");
                    Pick("Cuál", Sprites.VersionsOf(k[2..]), _w.Get("cual", "Automático"), v => { _w.Set["cual"] = v; Save(i => i.Set["cual"] = v); });
                    Pick("Colores", new[] { "Los del tema", "Los suyos" }, _w.Get("color", _w.Kind == "d_pantera" ? "suyo" : "tema") == "tema" ? "Los del tema" : "Los suyos", v => { string c = v == "Los suyos" ? "suyo" : "tema"; _w.Set["color"] = c; Save(i => i.Set["color"] = c); });
                    _p.Children.Add(new TextBlock { Text = L.T("En automático cambia con la colección. Se tiñe el rosa; los otros traen sus colores."), TextWrapping = TextWrapping.Wrap, Opacity = .65, FontSize = 12 }); break;
                case "spotify":
                    Head("Tu programa de música");
                    _p.Children.Add(new TextBlock { Text = _w.Get("ruta", "Todavía no sé dónde está"), TextWrapping = TextWrapping.Wrap, Opacity = .65, Margin = new Thickness(0, 0, 0, 8) });
                    _p.Children.Add(Btn("Elegir el programa…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Programas|*.exe;*.lnk") }; if (d.ShowDialog(this) == true) { _w.Set["ruta"] = d.FileName; Save(i => i.Set["ruta"] = d.FileName); Build(); } })); break;
            }
            if (WidgetFace.Bare(_w.Kind)) { _p.Children.Add(Gap(Btn("Listo", Close, true))); return; }
            Head("Aspecto");
            Pick("Estilo", WidgetLook.Styles.Select(x => x.Name).ToArray(), _look.Name, v => { string font = _look.Font; _look = WidgetLook.Of(v); _look.Font = font; Style2(); Build(); });
            Pick("Letra", WidgetLook.Fonts.Where(f => Fonts.SystemFontFamilies.Any(x => x.Source == f)).ToArray(), _look.Font, v => { _look.Font = v; Style2(); });
            Pick("Textura", Jewels.Papers, string.IsNullOrEmpty(_look.Paper) ? "Ninguna" : _look.Paper, v => { _look.Paper = v; if (_look.Frame == null) _look.Frame = "Metal"; Style2(); });
            Pick("Marco", Jewels.Frames, _look.Frame ?? "Ninguno", v => { _look.Frame = v; if (v != "Cristales" && (_look.Stones ?? "").Split(',').Any(x => !Jewels.Stones.Contains(x.Trim()))) _look.Stones = "diamante,rosa"; if (v == "Cristales" && (_look.Stones ?? "").Split(',').Any(x => Jewels.Stones.Contains(x.Trim()) && x != "rosa")) _look.Stones = "blanco,rosa,morado"; Style2(); });
            Pick("Metal", new[] { "Oro", "Oro rosa", "Plata" }, _look.Metal, v => { _look.Metal = v; Style2(); });
            Pick("Figura", Jewels.Charms, _look.Charm ?? "Ninguna", v => { _look.Charm = v; Style2(); });
            if (_look.Rich) Slide("Oscurecer", 0, .9, _look.Veil, v => _look.Veil = v);
            Pick("Adornos", WidgetLook.Decos, _look.Deco, v => { _look.Deco = v; Style2(); });
            Slide("Opacidad", 0, 1, _look.Solid, v => _look.Solid = v);
            Slide("Desenfoque", 0, 60, _look.Blur, v => _look.Blur = v);
            Slide("Esquinas", 0, 60, _look.Round, v => _look.Round = v);
            Slide("Borde", 0, 6, _look.EdgeWidth, v => _look.EdgeWidth = v);
            Slide("Sombra", 0, 1, _look.Shadow, v => _look.Shadow = v);
            Slide("Brillo", 0, 1, _look.Glow, v => _look.Glow = v);
            Head("Colores");
            Paint("Fondo", _look.Fill, v => _look.Fill = v); Paint("Fondo, final", _look.Fill2, v => _look.Fill2 = v);
            Paint("Borde", _look.Edge, v => _look.Edge = v); Paint("Borde, final", _look.Edge2, v => _look.Edge2 = v);
            Paint("Color", _look.Accent, v => _look.Accent = v); Paint("Color, final", _look.Accent2, v => _look.Accent2 = v);
            Paint("Letras", _look.Ink, v => _look.Ink = v);
            var end = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            var all2 = Btn("Usarlo en todos", () => { var l = _look.Copy(); _w.Look = null; _host.ChangeAll(f => { f.Look = l; foreach (var i in f.Items) i.Look = null; }); });
            all2.Margin = new Thickness(0, 0, 8, 8);
            end.Children.Add(all2);
            end.Children.Add(Btn("Listo", Close, true));
            _p.Children.Add(end);
        }

        UIElement Date()
        {
            var t = new TextBox { Style = S("Field"), ToolTip = L.T("Día/mes/año"), Text = DateTime.TryParse(_w.Get("dia"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy") : "" };
            void Keep() { if (!DateTime.TryParseExact(t.Text.Trim(), new[] { "d/M/yyyy", "d/M/yy", "d-M-yyyy" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var x)) return; string v = x.ToString("yyyy-MM-dd"); if (v == _w.Get("dia")) return; _w.Set["dia"] = v; Save(i => i.Set["dia"] = v); }
            t.LostKeyboardFocus += (s, e) => Keep();
            t.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keep(); };
            Closing += (s, e) => Keep();
            return t;
        }
    }
}
