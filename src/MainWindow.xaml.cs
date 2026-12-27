using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace IconStudio
{
    public partial class MainWindow : Window
    {
        static readonly string[] Sweets = { "#FDA4CF", "#C4A7FF", "#8FD3FF", "#98F0C4", "#FFE08A", "#FFB996", "#FF9FA8", "#8CEFEA" };
        static readonly (string name, string icon)[] Pages =
        {
            ("Inicio", "\uE80F"), ("Temas completos", "\uE790"), ("Iconos", "\uE8B9"), ("Cursores", "\uE8B0"), ("Fondos de pantalla", "\uE91B"), ("Botón de Inicio", "\uE782"), ("WinRAR", "\uF012"), ("Widgets", "\uE74C"),
            ("Barra de tareas", "\uE75B"), ("Colores", "\uE2B1"), ("Herramientas", "\uE90F"), ("Copias y restauración", "\uE777"), ("Ajustes", "\uE713")
        };

        List<Pack> _packs = new List<Pack>();
        Pack _pack;
        string _page, _group = "Todos", _picked;
        bool _busy, _glassOk;
        Report _last;

        public MainWindow()
        {
            InitializeComponent(); VersionText.Text = typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            var s = Settings.Current;
            if (s.Width >= MinWidth && s.Height >= MinHeight)
            {
                Width = Math.Min(s.Width, SystemParameters.WorkArea.Width);
                Height = Math.Min(s.Height, SystemParameters.WorkArea.Height);
            }
            L.Dress(Root);
            FlowDirection = L.Flow;
            Logo.Source = Ico.LoadAt(ReadResource("icon.ico"), 64);
            Closing += (o, e) =>
            {
                if (_busy) { e.Cancel = true; return; }
                if (WindowState == WindowState.Normal) { s.Width = Width; s.Height = Height; s.Left = Left; s.Top = Top; }
                Settings.Save();
            };
            Drop += OnDropFiles;
            // En pantallas pequeñas o con el escalado al 125 o 150 %, la ventana no puede salir más grande que el sitio que hay.
            MinWidth = Math.Min(MinWidth, SystemParameters.WorkArea.Width); MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height);
            Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
            // Donde la dejaste, si esa pantalla sigue ahí.
            if (s.Left is double left && s.Top is double top && left + Width > SystemParameters.VirtualScreenLeft + 120 && left + 120 < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth && top >= SystemParameters.VirtualScreenTop && top + 60 < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
            { WindowStartupLocation = WindowStartupLocation.Manual; Left = left; Top = top; }
            SizeChanged += (o, e) => Refit();
            LoadPacks(s.LastPack);
        }

        /// <summary>Deja leído lo que se va a necesitar, para que las páginas salgan al momento.</summary>
        public void Warm(Action<double, string> tell)
        {
            try
            {
                tell(.35, "Preparando los cursores…");
                _ = Cursors.Count;
                tell(.5, "Buscando los fondos…");
                _ = AllWalls.Count;
                var all = Themes.All().Take(12).ToList();
                int n = 0;
                foreach (var t in all) { tell(.55 + .4 * n++ / Math.Max(1, all.Count), "Pintando los temas…"); if (AllWalls.FirstOrDefault(w => w.Key == t.Wall) is Wall w) Thumb(w, 480); }
                tell(1, "¡Listo!");
            }
            catch (Exception ex) when (Expected(ex) || ex is System.Runtime.InteropServices.COMException) { }     // si algo falla, ya lo dirá su página
        }

        ImageSource _plain;
        internal static byte[] ReadResource(string name)
        {
            using var stream = Application.GetResourceStream(new Uri("/" + name, UriKind.Relative)).Stream;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Glass.Apply(this);
            Glass.HideWindowsButtons(this);
            Activated += (s, a) => { Glass.HideWindowsButtons(this); ComeBack(); if (IsLoaded) Dress(); };
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == 0x24 && Glass.FitToWorkArea(h, l)) handled = true;
                return IntPtr.Zero;
            });
            _plain = Icon;
            ApplyLook();
            ShowPage("Inicio");
            Loaded += (s, a) => Dress();
        }

        void Minimize_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void Maximize_Click(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void Close_Click(object s, RoutedEventArgs e) => Close();

        // ---------- Piezas ----------

        static SolidColorBrush Hex(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        Style StyleOf(string key) => (Style)FindResource(key);

        static LinearGradientBrush Rainbow()
        {
            var stops = new GradientStopCollection();
            for (int i = 0; i < 5; i++) stops.Add(new GradientStop(Hex(Sweets[i]).Color, i / 4.0));
            var b = new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 0.25));
            b.Freeze();
            return b;
        }

        static TextBlock Text(string text, double size, Brush color = null, bool bold = false) => LineArt.Into(new TextBlock
        {
            FontSize = size, Foreground = color ?? Brushes.White, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap
        }, text);
        TextBlock Muted(string text, double size = 13) { var t = Text(text, size); t.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush"); return t; }

        TextBlock Head(string text)
        {
            var t = Text(text, 30, Rainbow(), true);
            t.HorizontalAlignment = HorizontalAlignment.Left;
            t.TextWrapping = TextWrapping.NoWrap;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            return t;
        }

        Button Btn(string text, Action click, bool main = false, string tip = null)
        {
            var b = new Button { Content = LineArt.Label(text), Style = StyleOf(main ? "PinkButton" : "FlatButton"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 10, 0), ToolTip = L.T(tip) };
            b.Click += (s, e) => { if (!_busy) click(); };
            return b;
        }

        static T With<T>(T panel, params UIElement[] children) where T : Panel { foreach (var c in children) if (c != null) panel.Children.Add(c); return panel; }
        static T Gap<T>(T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        Border Card(UIElement child, double pad = 20) => new Border { Style = StyleOf("Card"), Child = child, Padding = new Thickness(pad) };

        static Image Picture(BitmapSource source, double size)
        {
            var i = new Image { Source = source, Width = size, Height = size };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            return i;
        }

        readonly Dictionary<string, BitmapSource> _pictures = new Dictionary<string, BitmapSource>();

        /// <summary>El dibujo de un icono del pack al tamaño que toca. Los que fallan salen vacíos.</summary>
        BitmapSource PictureOf(Pack pack, PackIcon icon, int size)
        {
            string path = pack.PathOf(icon), key = path + "|" + size;
            if (_pictures.TryGetValue(key, out var done)) return done;
            BitmapSource b = null;
            try { b = Ico.LoadAt(File.ReadAllBytes(path), size); }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is ArgumentException) { }
            return _pictures[key] = b;
        }

        /// <summary>Trabajo largo fuera de la ventana, en un hilo que admite imágenes y accesos directos.</summary>
        static Task<T> Work<T>(Func<T> job)
        {
            var done = new TaskCompletionSource<T>();
            var t = new Thread(() => { try { done.SetResult(job()); } catch (Exception ex) { done.SetException(ex); } }) { IsBackground = false };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            return done.Task;
        }

        // ---------- Avisos por encima ----------

        void ShowVeil(UIElement body) { VeilBody.Content = body; Veil.Visibility = Visibility.Visible; }
        void HideVeil() { Veil.Visibility = Visibility.Collapsed; VeilBody.Content = null; }

        void Tell(string title, string text) => Ask(title, text, "Vale", null, null);

        void Ask(string title, string text, string yes, Action action, string no = "Cancelar", bool main = true)
        {
            var words = Muted(text, 14);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            if (no != null) row.Children.Add(Btn(no, HideVeil));
            var ok = Btn(yes, () => { HideVeil(); action?.Invoke(); }, main);
            ok.Margin = new Thickness(0);
            row.Children.Add(ok);
            ShowVeil(With(new StackPanel { MinWidth = 380 }, Gap(Text(title, 20, null, true), 0, 0, 0, 10), new ScrollViewer { Content = words, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, row));
            ok.Focus();
        }

        void AskName(string title, string start, Action<string> action)
        {
            start = L.T(start);
            var box = new TextBox { Text = start, Style = StyleOf("Field"), MaxLength = 60 };
            void Go() { string n = box.Text.Trim(); if (n.Length == 0) return; HideVeil(); action(n); }
            box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) Go(); if (e.Key == System.Windows.Input.Key.Escape) HideVeil(); };
            var ok = Btn("Guardar", Go, true);
            ok.Margin = new Thickness(0);
            ShowVeil(With(new StackPanel { MinWidth = 380 }, Gap(Text(title, 20, null, true), 0, 0, 0, 14), box,
                With(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) }, Btn("Cancelar", HideVeil), ok)));
            box.Focus();
            box.SelectAll();
        }

        Action<string> Working(string title)
        {
            var now = Muted("Preparando…", 14);
            now.TextTrimming = TextTrimming.CharacterEllipsis;
            now.TextWrapping = TextWrapping.NoWrap;
            ShowVeil(With(new StackPanel { Width = 380 }, Gap(Text(title, 20, null, true), 0, 0, 0, 14), new ProgressBar { Style = StyleOf("SweetBar"), IsIndeterminate = true }, Gap(now, 0, 14, 0, 0)));
            return s => Dispatcher.BeginInvoke(new Action(() => now.Text = L.T(s)));
        }

        static bool Expected(Exception ex) => Packs.IsFileError(ex) || ex is InvalidDataException || ex is System.Text.Json.JsonException || ex is System.Security.SecurityException || ex is ArgumentException || ex is System.ComponentModel.Win32Exception || ex is FileFormatException;

        // ---------- Secciones ----------

        static string MenuOf(string page) => page switch { "Packs" or "PNG a ICO" => "Iconos", "Botones de inicio" => "Botón de Inicio", _ => page };

        void ShowPage(string page)
        {
            if (page == "Iconos" && _pack == null) page = "Packs";
            bool same = page == _page;
            double keep = same && Kept(Page.Content) is ScrollViewer old ? old.VerticalOffset : 0;
            if (!same)
            {
                // Al cambiar de página se sueltan los dibujos de la anterior; se vuelven a leer en un momento si hacen falta.
                _pictures.Clear(); _frames.Clear();
                Sprites.Tidy();
            }
            _page = page;
            LookAgain();
            _bigWas = Big(330);
            _roomWas = Room;
            bool folded = _foldedWas = Folded;
            NavWide.Width = new GridLength(folded ? 58 : 224);
            NowBox.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
            RestoreButton.Content = folded ? Glyph("\uE777", 16, Brushes.White) : L.T("Volver a lo de Windows");
            RestoreButton.Padding = new Thickness(folded ? 0 : 14, 0, folded ? 0 : 14, 0);
            RestoreButton.ToolTip = folded ? L.T("Volver a lo de Windows") : null;
            if (page is "Inicio" or "Temas completos") _lookNow = Fingerprint();
            Nav.Children.Clear();
            for (int i = 0; i < Pages.Length; i++)
            {
                var (name, glyph) = Pages[i];
                bool on = name == MenuOf(page);
                var icon = Glyph(glyph, 16, on ? Brushes.Black : Hex(Sweets[i % Sweets.Length]));
                icon.Width = 26;
                var b = Btn(name, () => ShowPage(name == "Iconos" ? "Packs" : name == "Botón de Inicio" ? "Botones de inicio" : name), on);
                b.Content = folded ? icon : With(new StackPanel { Orientation = Orientation.Horizontal }, icon, Gap(Text(name, 14, on ? Brushes.Black : Brushes.White, true), 6, 0, 0, 0));
                if (folded) { b.ToolTip = L.T(name); icon.Width = 19; }
                b.Height = 42;
                b.Padding = folded ? new Thickness(0) : new Thickness(13, 0, 6, 0);
                b.HorizontalContentAlignment = folded ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                b.Margin = new Thickness(0, 0, 0, 5);
                Nav.Children.Add(b);
            }
            ShowNow();
            UIElement body;
            try
            {
                body = page switch
                {
                    "Inicio" => HomePage(), "Temas completos" => ThemesPage(), "Packs" => Tabs(PacksPage()), "Iconos" => Tabs(IconsPage()), "PNG a ICO" => Tabs(ConvertPage()), "Cursores" => CursorsPage(), "Fondos de pantalla" => WallsPage(),
                    "Botones de inicio" => OrbsPage(), "WinRAR" => WinRarPage(), "Widgets" => WidgetsPage(), "Barra de tareas" => BarPage(), "Colores" => ColorsPage(), "Herramientas" => ToolsPage(), "Copias y restauración" => BackupPage(), _ => LookPage()
                };
            }
            catch (Exception ex) when (Expected(ex) || ex is System.Runtime.InteropServices.COMException) { body = With(new StackPanel(), Head(page), Gap(Muted(L.F("Esta sección no se ha podido abrir: {0}", ex.Message), 14), 0, 10, 0, 0)); }
            Page.Content = body;
            if (keep > 0 && Kept(body) is ScrollViewer now) now.Loaded += (s, e) => now.ScrollToVerticalOffset(keep);
        }

        /// <summary>La lista que recuerda por dónde ibas: la página entera, o la columna de la derecha en pantallas anchas.</summary>
        static ScrollViewer Kept(object page) => page as ScrollViewer ?? (page as Grid)?.Children.OfType<ScrollViewer>().FirstOrDefault(s => "columna".Equals(s.Tag));

        /// <summary>Las tres partes de Iconos.</summary>
        UIElement Tabs(UIElement body)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            foreach (var (id, name) in new[] { ("Packs", "Packs"), ("Iconos", "Ver y cambiar uno a uno"), ("PNG a ICO", "PNG a ICO") }) row.Children.Add(Chip(name, _page == id, () => ShowPage(id)));
            var d = new DockPanel();
            DockPanel.SetDock(row, Dock.Top);
            return With(d, row, body);
        }

        FrameworkElement Glyph(string glyph, double size, Brush color)
        {
            var line = new System.Windows.Shapes.Path { Data = LineArt.All.TryGetValue(glyph, out var d) ? Geometry.Parse(d) : null, Stroke = color, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            return new Viewbox { Width = size + 3, Height = size + 3, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Child = new Canvas { Width = 24, Height = 24, Children = { line } } };
        }

        Button Chip(string text, bool on, Action click)
        {
            var c = Btn(text, click, on);
            c.Height = 32;
            c.Padding = new Thickness(12, 0, 12, 0);
            c.Margin = new Thickness(0, 0, 8, 8);
            return c;
        }

        void ShowNow()
        {
            ShowRestart();
            try
            {
                string now = NowName();
                NowText.Text = L.T(now);
                if (now == "Lo de Windows") NowText.Foreground = Brushes.White; else NowText.Foreground = Rainbow();
            }
            catch (Exception ex) when (Expected(ex)) { NowText.Text = L.T("No se puede leer"); }
            if (IsLoaded) Dress();
        }

        void LoadPacks(string select = null)
        {
            _packs = Packs.All();
            _pack = _packs.FirstOrDefault(p => p.Name == select) ?? _packs.FirstOrDefault(p => p.Dir == _pack?.Dir) ?? _packs.FirstOrDefault();
        }

        static ScrollViewer Scroll(UIElement e) => new ScrollViewer { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };

        // ---------- Packs ----------

        UIElement PacksPage()
        {
            var head = With(new StackPanel(), Head("Tus packs"), Gap(Muted("Elige uno y ponlo en todo Windows con un botón.", 14), 0, 4, 0, 16),
                Gap(With(new WrapPanel(), Btn("Importar pack…", ImportPack, true, "ZIP, carpeta o varios ICO y PNG"), Btn("Importar carpeta…", ImportFolder), Btn("Crear pack vacío", () => AskName("¿Cómo se llama tu pack?", "Mi pack", n => { OpenPack(Packs.Create(n)); }))), 0, 0, 0, 18));
            var cards = new WrapPanel();
            string applied = null;
            try { applied = Engine.LoadBackup().Applied; } catch (Exception ex) when (Expected(ex)) { }
            foreach (var p in _packs) cards.Children.Add(PackCard(p, p.Name == applied));
            head.Children.Add(cards);
            head.Children.Add(Gap(Muted("También puedes arrastrar aquí un ZIP o una carpeta con iconos."), 0, 4, 0, 0));
            return Scroll(head);
        }

        UIElement PackCard(Pack p, bool on)
        {
            var faces = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Height = 164 };
            string[] first = { "carpeta", "equipo", "papelera_llena", "imagenes", "musica", "usb", "descargas", "pdf" };
            foreach (var i in p.Icons.OrderBy(i => { int n = Array.IndexOf(first, i.Slot); return n < 0 ? 99 : n; }).Take(8)) faces.Children.Add(Picture(PictureOf(p, i, 96), 74));
            var name = Text(p.Name, 18, null, true);
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            int loose = p.Icons.Count - p.Placed;
            string info = L.F("{0} iconos{1}{2}", p.Placed, loose > 0 ? L.F(" · {0} sin colocar", loose) : "", p.ReadOnly ? " · viene con la app" : "");
            var more = Btn("Más", () => { }, false);
            more.Click += (s, e) => PackMenu(p, more);
            var go = Btn(on ? "✓ Puesto" : "Poner", () => ApplyPack(p), !on, on ? "Pulsa para volver a ponerlo" : null);
            go.MinWidth = 108;
            var card = Card(With(new StackPanel(), faces, Gap(name, 0, 12, 0, 2), Muted(info),
                Gap(With(new StackPanel { Orientation = Orientation.Horizontal }, go, Btn("Ver", () => OpenPack(p)), more), 0, 14, 0, 0)), 18);
            card.Width = 372;
            card.Margin = new Thickness(0, 0, 16, 16);
            if (on) card.BorderBrush = Rainbow();
            return card;
        }

        void PackMenu(Pack p, Button at)
        {
            var items = new StackPanel { MinWidth = 210 };
            var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = at, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 6 };
            void Add(string text, Action a)
            {
                var b = Btn(text, () => { pop.IsOpen = false; a(); });
                b.Margin = new Thickness(0, 0, 0, 4);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                items.Children.Add(b);
            }
            Add("Hacer una copia", () => AskName("Nombre de la copia", L.F("{0} mío", p.Name), n => Try(() => OpenPack(Packs.Copy(p, n)))));
            Add("Guardar como ZIP…", () => ExportPack(p));
            Add("Abrir su carpeta", () => OpenFolder(p.Dir));
            if (!p.ReadOnly)
            {
                Add("Cambiar el nombre", () => AskName("Nuevo nombre", p.Name, n => Try(() => { p.Name = n; p.Save(); LoadPacks(n); ShowPage("Packs"); })));
                Add("Borrar pack", () => Ask(L.F("¿Borrar «{0}»?", p.Name), "Se borran sus iconos de esta app. Si lo tienes puesto en Windows, seguirá puesto.", "Borrar", () => Try(() => { Packs.Delete(p); LoadPacks(); ShowPage("Packs"); })));
            }
            pop.Child = new Border { Background = Hex("#FF1B1B1B"), BorderBrush = Hex("#33FFFFFF"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(8, 8, 8, 4), Child = items };
            pop.IsOpen = true;
        }

        void Try(Action a) { try { a(); } catch (Exception ex) when (Expected(ex)) { Tell("No se ha podido", ex.Message); } }

        static void OpenFolder(string dir) { try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) when (Expected(ex)) { } }

        void OpenPack(Pack p) { LoadPacks(); _pack = _packs.FirstOrDefault(x => x.Dir == p.Dir) ?? p; _group = "Todos"; _picked = null; Settings.Current.LastPack = _pack.Name; ShowPage("Iconos"); }

        void ExportPack(Pack p)
        {
            var d = new SaveFileDialog { FileName = p.Name + ".zip", Filter = L.T("Pack de iconos (*.zip)|*.zip") };
            if (d.ShowDialog(this) == true) Try(() => { p.ExportZip(d.FileName); Tell("Pack guardado", "Lleva los ICO, los PNG originales y la lista de para qué es cada uno."); });
        }

        void ImportPack()
        {
            var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige un ZIP o varios iconos"), Filter = L.T("Packs e iconos|*.zip;*.ico;*.png") };
            if (d.ShowDialog(this) == true) ImportPaths(d.FileNames, null);
        }

        void ImportFolder()
        {
            var d = new OpenFolderDialog { Title = L.T("Elige la carpeta con los iconos") };
            if (d.ShowDialog(this) == true) ImportPaths(new[] { d.FolderName }, null);
        }

        async void ImportPaths(string[] paths, Pack into)
        {
            if (_busy) return;
            _busy = true;
            var tell = Working("Importando iconos");
            try
            {
                var r = await Work(() => Packs.Import(paths, into, tell));
                _busy = false;
                HideVeil();
                if (r.Pack == null) { Tell("No he encontrado iconos", r.Failed.Count > 0 ? string.Join("\n", r.Failed.Take(12)) : "Ahí no hay archivos ICO ni PNG."); return; }
                _pictures.Clear();
                OpenPack(r.Pack);
                if (r.Loose > 0) _group = "Sin colocar";
                if (r.Loose > 0) ShowPage("Iconos");
                string text = L.F("{0} iconos colocados solos por su nombre.", r.Placed);
                if (r.Loose > 0) text += L.F("\n{0} no sé para qué son: están en «Sin colocar». Pulsa uno y elige su sitio.", r.Loose);
                if (r.Failed.Count > 0) text += L.F("\n\nNo se han podido leer:\n{0}{1}", string.Join("\n", r.Failed.Take(8)), r.Failed.Count > 8 ? L.F("\ny {0} más", r.Failed.Count - 8) : "");
                Tell("Importado", text);
            }
            catch (Exception ex) when (Expected(ex)) { _busy = false; HideVeil(); Tell("No se ha podido importar", ex.Message); }
        }

        void OnDropFiles(object sender, DragEventArgs e)
        {
            if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (_page == "PNG a ICO") ConvertFiles(files);
            else if (_page == "Cursores") ImportCursors(files);
            else if (_page == "Fondos de pantalla") ImportWalls(files);
            else if (_page == "Temas completos") ImportTheme(files[0]);
            else if (_page == "Botones de inicio") ImportOrbs(files);
            else if (_page == "Iconos" && _pack != null && !_pack.ReadOnly) ImportPaths(files, _pack);
            else ImportPaths(files, null);
        }

        // ---------- Poner y quitar ----------

        void ApplyPack(Pack p)
        {
            if (p.Placed == 0) { Tell("Este pack está vacío", "Añádele algún icono primero."); return; }
            Ask(L.F("Poner «{0}»", p.Name), "Se guarda cómo está Windows ahora y después se cambian los iconos. Puedes volver atrás cuando quieras.\n\nPara las carpetas y la flecha, Windows te pedirá permiso una vez.", "Poner en Windows", async () =>
            {
                _busy = true;
                var tell = Working(L.F("Poniendo {0}", p.Name));
                try
                {
                    var off = Settings.Current.Off.ToHashSet();
                    _last = await Work(() => Engine.Apply(p, off, tell));
                    IconsWaiting();
                    _busy = false;
                    HideVeil();
                    ShowPage(_page);
                    Finished("Pack puesto", _last);
                }
                catch (Exception ex) when (Expected(ex)) { _busy = false; HideVeil(); ShowPage(_page); Tell("No se ha podido terminar", L.F("{0}\n\nEn «Copias y restauración» lo devuelves a como estaba.", ex.Message)); }
            });
        }

        void Restore_Click(object sender, RoutedEventArgs e) { if (!_busy) ShowPage("Copias y restauración"); }

        void RestoreIcons()
        {
            Ask("¿Volver a los de Windows?", "Se devuelve cada icono a como estaba antes de usar la app. Tus packs no se borran.", "Volver", async () =>
            {
                _busy = true;
                Working("Devolviendo los iconos de Windows");
                try
                {
                    var r = await Work(Engine.Restore);
                    IconsWaiting();
                    _busy = false;
                    HideVeil();
                    ShowPage(_page);
                    Finished(r.Bad == 0 ? "Todo como estaba" : "Casi todo como estaba", r);
                }
                catch (Exception ex) when (Expected(ex)) { _busy = false; HideVeil(); ShowPage(_page); Tell("No se ha podido terminar", ex.Message); }
            });
        }

        void Finished(string title, Report r)
        {
            var bad = r.Lines.Where(l => !l.Ok).ToList();
            string text = bad.Count == 0 ? L.T("Todo ha ido bien.") : L.F("Estos no se han podido cambiar:\n{0}", string.Join("\n", bad.Select(l => L.F("• {0}: {1}", l.Name, l.Text)).Distinct().Take(10)));
            text += L.T("\n\nPara verlo todo, hay que reiniciar el Explorador: la barra de tareas desaparece unos segundos y se cierran las carpetas abiertas. Tus programas siguen abiertos.");
            Ask(title, text, "Reiniciar el Explorador", RestartShell, "Luego");
        }

        async void RestartShell()
        {
            _busy = true;
            Working("Reiniciando el Explorador");
            string error = await Work(Engine.RestartExplorer);
            _busy = false;
            if (error == null) { Settings.Current.IconsChanged = null; Settings.Save(); }
            ShowNow();
            HideVeil();
            if (error != null) Tell("El Explorador no ha vuelto solo", L.F("Pulsa Ctrl + Mayús + Esc, luego «Ejecutar nueva tarea», escribe explorer y acepta.\n\n{0}", error));
        }

        // ---------- Iconos ----------

        UIElement IconsPage()
        {
            if (_pack == null) return With(new StackPanel(), Head("Iconos"), Gap(Muted("Todavía no hay ningún pack.", 14), 0, 8, 0, 0));
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());

            var which = new ComboBox { Style = StyleOf("GlassCombo"), Width = 230, Margin = new Thickness(0, 0, 10, 0) };
            foreach (var p in _packs) which.Items.Add(p.Name);
            which.SelectedIndex = _packs.FindIndex(p => p.Dir == _pack.Dir);
            which.SelectionChanged += (s, e) => { if (which.SelectedIndex >= 0) OpenPack(_packs[which.SelectedIndex]); };
            var tools = With(new WrapPanel(), which, Btn("Poner este pack", () => ApplyPack(_pack), true));
            if (_pack.ReadOnly) tools.Children.Add(Btn("Hacer mi copia para editarlo", () => AskName("Nombre de tu pack", L.F("{0} mío", _pack.Name), n => Try(() => OpenPack(Packs.Copy(_pack, n))))));
            else tools.Children.Add(Btn("Añadir iconos…", () =>
            {
                var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige iconos para este pack"), Filter = L.T("Iconos|*.ico;*.png;*.zip") };
                if (d.ShowDialog(this) == true) ImportPaths(d.FileNames, _pack);
            }));
            var chips = new WrapPanel { Margin = new Thickness(0, 14, 0, 14) };
            var groups = new List<string> { "Todos" };
            groups.AddRange(Slots.Groups);
            if (_pack.Icons.Any(i => i.Slot == null)) groups.Add("Sin colocar");
            if (!groups.Contains(_group)) _group = "Todos";
            foreach (var g in groups)
            {
                var c = Btn(g, () => { _group = g; ShowPage("Iconos"); }, g == _group);
                c.Height = 32;
                c.Padding = new Thickness(12, 0, 12, 0);
                c.Margin = new Thickness(0, 0, 8, 8);
                chips.Children.Add(c);
            }
            var top = With(new StackPanel(), Head(_pack.Name), Gap(tools, 0, 12, 0, 0), chips);
            Grid.SetColumnSpan(top, 2);
            grid.Children.Add(top);

            var tiles = new WrapPanel();
            foreach (var slot in Slots.All.Where(s => _group == "Todos" || s.Group == _group)) tiles.Children.Add(Tile(slot.Id, slot.Name, _pack.Get(slot.Id)));
            if (_group == "Todos" || _group == Slots.Apps)
            {
                foreach (var i in _pack.Icons.Where(i => i.Slot != null && i.Slot.StartsWith("app:")).OrderBy(i => i.Slot.StartsWith("app:p_") ? 0 : 1)) tiles.Children.Add(Tile(i.Slot, i.Name, i));
                if (_group == Slots.Apps && !_pack.ReadOnly) tiles.Children.Add(AddAppTile());
            }
            if (_group == "Sin colocar") foreach (var i in _pack.Icons.Where(i => i.Slot == null)) tiles.Children.Add(Tile("suelto:" + i.File, i.Name, i));
            var scroll = Scroll(tiles);
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);
            _side = new ContentControl { Focusable = false, Margin = new Thickness(6, 0, 0, 0) };
            Grid.SetRow(_side, 1);
            Grid.SetColumn(_side, 1);
            grid.Children.Add(_side);
            ShowSide();
            return grid;
        }

        ContentControl _side;
        readonly Dictionary<string, Button> _tiles = new Dictionary<string, Button>();

        Button Tile(string key, string name, PackIcon icon)
        {
            UIElement face = icon != null && PictureOf(_pack, icon, 96) is BitmapSource pic
                ? Picture(pic, 82)
                : new Border { Width = 70, Height = 70, CornerRadius = new CornerRadius(16), BorderBrush = Hex("#33FFFFFF"), BorderThickness = new Thickness(1.5), Margin = new Thickness(6), Child = new TextBlock { Text = "+", FontSize = 26, Foreground = Hex("#66FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var label = Text(name, 12.5, null, true);
            label.TextAlignment = TextAlignment.Center;
            label.MaxHeight = 34;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            var body = With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, face, Gap(label, 0, 6, 0, 0));
            if (Settings.Current.Off.Contains(key)) body.Opacity = 0.35;
            var b = new Button { Style = StyleOf("Tile"), Content = body, ToolTip = L.T(name) };
            if (key == _picked) b.BorderBrush = Rainbow();
            b.Click += (s, e) =>
            {
                if (_picked != null && _tiles.TryGetValue(_picked, out var old)) old.SetResourceReference(Control.BorderBrushProperty, "CardLineBrush");
                _picked = key;
                b.BorderBrush = Rainbow();
                ShowSide();
            };
            // Soltar una imagen encima la pone en ese sitio.
            b.Drop += (s, e) =>
            {
                if (_busy || _pack.ReadOnly || key.StartsWith("suelto:") || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var f = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (f.Length != 1 || Directory.Exists(f[0]) || f[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return;
                e.Handled = true;
                PutFile(key, name, f[0]);
            };
            _tiles[key] = b;
            return b;
        }

        void PutFile(string slot, string name, string file, string[] words = null) => Try(() =>
        {
            var data = File.ReadAllBytes(file);
            _pack.Put(slot, name, Ico.Normalize(data), words, Ico.IsIco(data) ? null : data);
            _pack.Save();
            _pictures.Clear();
            _picked = slot;
            ShowPage("Iconos");
        });

        void ShowSide()
        {
            var slot = _picked == null ? null : Slots.Find(_picked);
            var icon = _picked == null ? null : _picked.StartsWith("suelto:") ? _pack.Icons.FirstOrDefault(i => i.Slot == null && "suelto:" + i.File == _picked) : _pack.Get(_picked);
            if (slot == null && icon == null) { _side.Content = Card(Muted("Pulsa un icono para verlo en grande y cambiarlo.", 14)); return; }
            string key = _picked, name = slot?.Name ?? icon.Name;
            var box = new StackPanel();
            if (icon != null)
            {
                box.Children.Add(new Border { Background = Hex("#0DFFFFFF"), CornerRadius = new CornerRadius(18), Padding = new Thickness(14), Child = Picture(PictureOf(_pack, icon, 256), 230) });
                var sizes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
                foreach (int s in new[] { 64, 48, 32, 24, 16 }) sizes.Children.Add(new StackPanel { Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Bottom, Children = { Picture(PictureOf(_pack, icon, s), s), Gap(new TextBlock { Text = s.ToString(), FontSize = 11, Foreground = Hex("#8A8A8A"), HorizontalAlignment = HorizontalAlignment.Center }, 0, 4, 0, 0) } });
                box.Children.Add(sizes);
            }
            box.Children.Add(Gap(Text(name, 20, null, true), 0, 14, 0, 4));
            string note = slot != null ? slot.Ext.Length > 0 ? L.F(slot.Note, string.Join(", ", slot.Ext)) : slot.Note : key.StartsWith("app:") ? "Cambia los accesos directos de este programa en tu escritorio, tu menú Inicio y tu barra de tareas." : "La app no sabe para qué es. Elige su sitio.";
            if (key.StartsWith("app:") && icon?.Words != null) note = L.F("Para {0}. {1} El programa no se modifica.", string.Join(", ", icon.Words.Take(3)), note);
            if (!string.IsNullOrEmpty(note)) box.Children.Add(Muted(note));
            if (slot != null && slot.NeedsAdmin) box.Children.Add(Gap(Muted("Windows pide permiso para este."), 0, 6, 0, 0));

            if (key.StartsWith("suelto:"))
            {
                var where = new ComboBox { Style = StyleOf("GlassCombo"), Margin = new Thickness(0, 12, 0, 0) };
                var free = Slots.All.OrderBy(s => _pack.Get(s.Id) != null).ToList();
                foreach (var s in free) where.Items.Add(L.T(s.Name) + (_pack.Get(s.Id) != null ? L.T(" (ya tiene)") : ""));
                where.SelectionChanged += (s, e) => Try(() =>
                {
                    var target = free[where.SelectedIndex];
                    var old = _pack.Get(target.Id);
                    if (old != null) old.Slot = null;       // el que había queda sin colocar, no se pierde
                    icon.Slot = target.Id;
                    _pack.Save();
                    _picked = null;
                    ShowPage("Iconos");
                });
                box.Children.Add(where);
            }
            else
            {
                var use = new CheckBox { Style = StyleOf("Switch"), Content = L.T("Cambiarlo en Windows"), IsChecked = !Settings.Current.Off.Contains(key), Margin = new Thickness(0, 14, 0, 0) };
                use.Click += (s, e) => { if (use.IsChecked == true) Settings.Current.Off.Remove(key); else Settings.Current.Off.Add(key); Settings.Save(); if (_tiles.TryGetValue(key, out var t)) ((UIElement)t.Content).Opacity = use.IsChecked == true ? 1 : 0.35; };
                box.Children.Add(use);
            }

            if (key.StartsWith("app:") && icon != null)
            {
                var solo = Btn("Poner solo este", () => ApplyAppIcon(icon), true);
                solo.Margin = new Thickness(0, 14, 0, 8);
                var link = Btn("Crear acceso directo", () => MakeLink(icon), false, "Lo deja en el escritorio, listo para anclarlo a la barra");
                link.Margin = new Thickness(0);
                box.Children.Add(solo);
                box.Children.Add(link);
            }

            var buttons = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
            if (!_pack.ReadOnly)
            {
                if (!key.StartsWith("suelto:")) buttons.Children.Add(Gap(Btn(icon == null ? "Elegir icono…" : "Cambiar…", () =>
                {
                    var d = new OpenFileDialog { Title = L.F("Icono para {0}", name), Filter = L.T("Iconos|*.ico;*.png") };
                    if (d.ShowDialog(this) == true) PutFile(key, name, d.FileName, icon?.Words);
                }, true), 0, 0, 10, 8));
                if (icon != null) buttons.Children.Add(Gap(Btn("Quitar", () => Try(() => { _pack.Remove(icon); _pack.Save(); _picked = null; ShowPage("Iconos"); })), 0, 0, 10, 8));
            }
            if (icon != null) buttons.Children.Add(Gap(Btn("Guardar PNG…", () => SavePng(icon, name)), 0, 0, 0, 8));
            box.Children.Add(buttons);
            if (icon != null) box.Children.Add(Gap(Muted(L.F("ICO con {0}{1}", string.Join(", ", Ico.SizesOf(_pack.Read(icon))), _pack.PngOf(icon) != null && File.Exists(_pack.PngOf(icon)) ? "\nPNG original guardado" : ""), 12), 0, 8, 0, 0));
            _side.Content = Scroll(Card(box, 18));
        }

        void SavePng(PackIcon icon, string name)
        {
            var d = new SaveFileDialog { FileName = name + ".png", Filter = "PNG (*.png)|*.png" };
            if (d.ShowDialog(this) != true) return;
            Try(() =>
            {
                string original = _pack.PngOf(icon);
                if (original != null && File.Exists(original)) { File.Copy(original, d.FileName, true); return; }
                var e = new PngBitmapEncoder();
                e.Frames.Add(BitmapFrame.Create(Ico.Load(_pack.Read(icon))));
                using var f = File.Create(d.FileName);
                e.Save(f);
            });
        }

        Button AddAppTile()
        {
            var b = new Button { Style = StyleOf("Tile"), Content = With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = "+", FontSize = 40, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Rainbow() }, new TextBlock { Text = L.T("Añadir programa"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brushes.White }) };
            b.Click += async (s, e) =>
            {
                if (_busy) return;
                _busy = true;
                Working("Buscando tus programas");
                List<string> names;
                try { names = await Work(() => Engine.Shortcuts().Where(x => !x.Shared).Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList()); }
                catch (Exception ex) when (Expected(ex)) { names = new List<string>(); }
                _busy = false;
                HideVeil();
                if (names.Count == 0) { Tell("No encuentro accesos directos", "Pon el programa en tu escritorio y prueba otra vez."); return; }
                var list = new StackPanel();
                foreach (var n in names)
                {
                    var item = Btn(n, () =>
                    {
                        HideVeil();
                        var d = new OpenFileDialog { Title = L.F("Icono para {0}", n), Filter = L.T("Iconos|*.ico;*.png") };
                        if (d.ShowDialog(this) == true) PutFile("app:" + Slots.Plain(n), n, d.FileName, new[] { n });
                    });
                    item.HorizontalContentAlignment = HorizontalAlignment.Left;
                    item.Margin = new Thickness(0, 0, 8, 6);
                    list.Children.Add(item);
                }
                ShowVeil(With(new StackPanel { Width = 420 }, Gap(Text("¿Qué programa?", 20, null, true), 0, 0, 0, 12), new ScrollViewer { Content = list, Height = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Gap(Btn("Cancelar", HideVeil), 0, 14, 0, 0)));
            };
            return b;
        }

        // ---------- PNG a ICO ----------

        UIElement ConvertPage()
        {
            var pick = Btn("Elegir PNG…", () =>
            {
                var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige los PNG"), Filter = L.T("Imágenes|*.png;*.ico") };
                if (d.ShowDialog(this) == true) ConvertFiles(d.FileNames);
            }, true);
            pick.HorizontalAlignment = HorizontalAlignment.Center;
            pick.Height = 46;
            var zone = new Border { Style = StyleOf("Card"), MinHeight = 300, Child = With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, Center(Text("Arrastra aquí tus PNG", 24, Rainbow(), true)), Gap(Center(Muted("Salen en ICO de 16 a 256, con su transparencia y centrados.", 14)), 0, 8, 0, 20), pick) };
            return With(new StackPanel(), Head("PNG a ICO"), Gap(Muted("Para crear iconos sueltos sin meterlos en un pack.", 14), 0, 4, 0, 16), zone);
        }
        static T Center<T>(T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; if (e is TextBlock t) t.TextAlignment = TextAlignment.Center; return e; }

        async void ConvertFiles(string[] files)
        {
            files = files.Where(f => File.Exists(f) && Path.GetExtension(f).ToLowerInvariant() is ".png" or ".ico").ToArray();
            if (files.Length == 0) { Tell("Solo PNG", "Elige imágenes PNG."); return; }
            var d = new OpenFolderDialog { Title = L.T("¿Dónde guardo los ICO?"), InitialDirectory = Path.GetDirectoryName(files[0]) };
            if (d.ShowDialog(this) != true) return;
            string dir = d.FolderName;
            _busy = true;
            var tell = Working("Convirtiendo");
            var bad = await Work(() =>
            {
                var failed = new List<string>();
                foreach (var f in files)
                {
                    tell(Path.GetFileName(f));
                    try
                    {
                        string stem = Path.Combine(dir, Path.GetFileNameWithoutExtension(f)), to = stem + ".ico";
                        for (int n = 2; File.Exists(to); n++) to = stem + " " + n + ".ico";
                        File.WriteAllBytes(to, Ico.Normalize(File.ReadAllBytes(f)));
                    }
                    catch (Exception ex) when (Expected(ex) || ex is System.Runtime.InteropServices.COMException) { failed.Add(L.F("{0}: {1}", Path.GetFileName(f), ex.Message)); }
                }
                return failed;
            });
            _busy = false;
            HideVeil();
            Ask(L.F("{0} iconos creados", files.Length - bad.Count), bad.Count == 0 ? L.F("Están en {0}", dir) : L.F("Estos han fallado:\n{0}", string.Join("\n", bad.Take(8))), "Abrir la carpeta", () => OpenFolder(dir), "Cerrar");
        }

        // ---------- Botones de inicio ----------

        /// <summary>Los que importa la persona van con sus packs, donde siempre se puede escribir.</summary>
        static string MyOrbs => Path.Combine(Path.GetDirectoryName(Packs.Mine), "Mis botones");
        static IEnumerable<string> OrbFiles() => new[] { MyOrbs, OrbDir }.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.png")).Where(f => !f.EndsWith(" grande.png", StringComparison.OrdinalIgnoreCase)).GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).Select(g => g.First());
        static string OrbFile(string name) => OrbFiles().FirstOrDefault(f => Path.GetFileNameWithoutExtension(f) == name);
        static string OrbDir => Path.Combine(Path.GetDirectoryName(AppContext.BaseDirectory.TrimEnd('\\')) ?? AppContext.BaseDirectory, "Botones de inicio");

        UIElement OrbsPage()
        {
            var page = With(new StackPanel(), Head("Botón de Inicio"),
                Gap(Muted("Para StartAllBack. Cada uno trae tres dibujos: normal, al pasar el ratón y pulsado.", 14), 0, 4, 0, 16),
                Gap(With(new WrapPanel(), Btn("Cargar PNG…", PickOrbs, true, "Una imagen normal, o una tira con tres dibujos"), Btn("Abrir la carpeta", () => { Directory.CreateDirectory(OrbDir); OpenFolder(OrbDir); }), Look.StartAllBackExe() != null ? Btn("Abrir StartAllBack", () => OpenDoor("StartAllBack")) : null), 0, 0, 0, 18));
            var cards = new WrapPanel();
            bool ready = StartOrb.Ready();
                foreach (var f in OrbFiles())
                {
                    string big = f[..^4] + " grande.png", name = Path.GetFileNameWithoutExtension(f);
                    try
                    {
                        var image = Ico.Load(File.ReadAllBytes(File.Exists(big) ? big : f));
                        int side = image.PixelWidth;
                        if (image.PixelHeight < side * 3) continue;
                        var row = new StackPanel { Orientation = Orientation.Horizontal };
                        for (int i = 0; i < 3; i++) row.Children.Add(Gap(Picture(new CroppedBitmap(image, new Int32Rect(0, side * i, side, side)), 96), 4, 0, 4, 0));
                        cards.Children.Add(Gap(Card(With(new StackPanel(), row, With(new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 0) }, Center(Muted("Normal", 11)), Center(Muted("Con el ratón", 11)), Center(Muted("Pulsado", 11))), Gap(Center(Text(name.Replace("Boton ", ""), 16, null, true)), 0, 12, 0, 12), Center<FrameworkElement>(ready ? With(new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }, Btn("Poner", () => ApplyOrb(name), true), Gap(Btn("Guardar PNG…", () => ExportOrb(f)), 8, 0, 0, 0)) : Btn("Guardar para StartAllBack…", () => ExportOrb(f)))), 18), 0, 0, 16, 16));
                    }
                    catch (Exception ex) when (Expected(ex)) { }
                }
            if (cards.Children.Count == 0) cards.Children.Add(Muted("No hay ninguno en la carpeta todavía."));
            page.Children.Add(cards);
            page.Children.Add(Gap(Muted(ready ? "Solo se cambia el dibujo del botón, nada más de StartAllBack. El que tenías queda guardado en Copias y restauración." : L.F("Se ponen desde StartAllBack → Barra de tareas, eligiendo el PNG. {0}", Look.HasStartAllBack ? StartOrb.Why() : "")), 0, 0, 0, 0));
            return Scroll(page);
        }

        // ---------- Windows ----------

        UIElement ToolsPage()
        {
            var page = With(new StackPanel(), Head("Herramientas de Windows"), Gap(Muted("Abre directamente cada ventana, sin buscarla en Configuración.", 14), 0, 4, 0, 16), Doors(Look.Doors()), Gap(Text("Iconos", 18, null, true), 0, 10, 0, 10),
                Gap(With(new WrapPanel(), Btn("Refrescar iconos", async () =>
                {
                    _busy = true;
                    Working("Refrescando");
                    await Work(() => { Engine.Refresh(); return 0; });
                    _busy = false;
                    HideVeil();
                }, true, "Pide a Windows que vuelva a mirar los iconos"),
                Btn("Reiniciar el Explorador", () => Ask("¿Reiniciar el Explorador?", "Se vacía la caché de iconos. La barra de tareas desaparece unos segundos y se cierran las carpetas abiertas.", "Reiniciar", RestartShell))), 0, 0, 0, 18));

            if (_last != null)
            {
                var list = new StackPanel();
                list.Children.Add(Gap(Text("La última vez", 18, null, true), 0, 0, 0, 10));
                foreach (var l in _last.Lines.OrderBy(l => l.Ok).ThenBy(l => !l.Warn).Take(80)) list.Children.Add(Row(l.Ok ? l.Warn ? "!" : "✓" : "✗", l.Ok ? l.Warn ? "#FFE08A" : "#98F0C4" : "#FF9FA8", l.Name, l.Text));
                page.Children.Add(Gap(Card(list), 0, 0, 0, 16));
            }
            string sab = Engine.StartAllBack();
            page.Children.Add(Gap(Card(With(new StackPanel(), Gap(Text("Compatibilidad", 18, null, true), 0, 0, 0, 10),
                Row("✓", "#98F0C4", sab != null ? "StartAllBack encontrado" : "Funciona con o sin StartAllBack", "Los iconos de carpetas, discos y archivos son los mismos para los dos. La app no toca la configuración de StartAllBack."),
                Row("✓", "#98F0C4", "Sin DLL ni archivos de Windows", "Solo se escriben los valores que Windows tiene pensados para cambiar iconos, y se apunta cómo estaban."),
                Row("✓", "#98F0C4", "Nada en segundo plano", "Al cerrar la ventana, la app se cierra del todo. Los iconos siguen puestos."))), 0, 0, 0, 16));
            var no = With(new StackPanel(), Gap(Text("Lo que Windows no deja cambiar", 18, null, true), 0, 0, 0, 10));
            foreach (var (name, why) in Slots.Impossible) no.Children.Add(Row("–", "#C4A7FF", name, why));
            page.Children.Add(Card(no));
            return Scroll(page);
        }

        UIElement Row(string mark, string color, string name, string text)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(Text(mark, 15, Hex(color), true));
            var words = With(new StackPanel(), Text(name, 14, null, true));
            if (!string.IsNullOrEmpty(text)) words.Children.Add(Muted(text));
            Grid.SetColumn(words, 1);
            g.Children.Add(words);
            return g;
        }

        // ---------- Apariencia ----------

        UIElement LookPage()
        {
            var row = new WrapPanel();
            foreach (var name in new[] { "Negro puro", "HiperCristal" })
            {
                var b = Btn(name, () => { Settings.Current.Theme = name; Settings.Save(); ApplyLook(); ShowPage("Ajustes"); }, Settings.Current.Theme == name);
                b.Width = 190;
                b.Height = 60;
                row.Children.Add(b);
            }
            var tongues = L.All();
            var tongue = Combo(tongues.Select(x => x.Name), tongues.FindIndex(x => x.Code == L.Code), 300, i => { Settings.Current.Lang = tongues[i].Code; Settings.Save(); Speak(); });
            tongue.HorizontalAlignment = HorizontalAlignment.Left;
            var start = Card(SwitchRow("Pantalla de carga", "La imagen con la barra al abrir Personal Studio", My.Splash, on => { My.Splash = on; Settings.Save(); }));
            start.MaxWidth = 560; start.HorizontalAlignment = HorizontalAlignment.Left;
            return Scroll(With(new StackPanel(), Head("Ajustes"), Gap(Text(L.Code == "en" ? "Idioma" : L.T("Idioma") + "  ·  Language", 18, null, true), 0, 16, 0, 2), Gap(Muted("Se cambia al momento, también en los widgets.", 14), 0, 0, 0, 12), tongue, Gap(Text("Aspecto de Personal Studio", 18, null, true), 0, 16, 0, 2), Gap(Muted("HiperCristal deja ver tu escritorio detrás de la ventana.", 14), 0, 0, 0, 12), row, Gap(start, 0, 14, 0, 0),
                Gap(Text("Tus cosas", 18, null, true), 0, 22, 0, 2), Gap(Muted("Packs, cursores, fondos y temas tuyos. Copia estas carpetas para llevarlos a otro PC.", 14), 0, 0, 0, 12),
                With(new WrapPanel(), Btn("Mis packs", () => OpenMine(Packs.Mine)), Btn("Mis cursores", () => OpenMine(CursorPacks.Mine)), Btn("Mis fondos", () => OpenMine(Walls.Mine)), Btn("Mis temas", () => OpenMine(Themes.Mine))),
                Gap(Muted("Personal Studio " + typeof(MainWindow).Assembly.GetName().Version.ToString(3) + " · PinkTara Studio"), 0, 26, 0, 0)));
        }

        /// <summary>Cambia el idioma al momento: los textos fijos, la página abierta y los widgets.</summary>
        void Speak()
        {
            L.Use(Settings.Current.Lang);
            L.Dress(Root);
            FlowDirection = L.Flow;
            _wLook = null;
            ShowPage(_page);
            Try(() => { if (WidgetStore.Running()) WidgetStore.Ring(); });
        }

        void ApplyLook()
        {
            bool live = Settings.Current.Theme == "HiperCristal";
            _glassOk = Glass.Live(this, live);
            var res = Application.Current.Resources;
            res["AccentBrush"] = Hex(Sweets[0]);
            res["AccentShine"] = Rainbow();
            res["CardBrush"] = Hex(live ? "#1FFFFFFF" : "#141414");
            res["CardLineBrush"] = Hex(live ? "#2EFFFFFF" : "#2A2A2A");
            res["FieldBrush"] = Hex(live ? "#24FFFFFF" : "#1F1F1F");
            res["MutedBrush"] = Hex(live ? "#E4E4E7" : "#B4B4BC");
            Root.Background = live ? Hex(_glassOk ? "#99100C18" : "#FF14111D") : Brushes.Black;
            Glow.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
            Glass.SetBorder(this, null);
        }
    }
}
