using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace IconStudio
{
    /// <summary>El escritorio de muestra. Lo que un tema no trae se enseña como está ahora en Windows.</summary>
    public partial class MainWindow
    {
        /// <summary>La forma de la pantalla principal, para que la muestra sea como la de verdad.</summary>
        static double Shape => Math.Clamp(SystemParameters.PrimaryScreenWidth / Math.Max(1, SystemParameters.PrimaryScreenHeight), 1.5, 2.6);

        /// <summary>Cómo quedaría todo al poner el tema con las piezas que están marcadas.</summary>
        Theme After(Theme t)
        {
            var now = Current();
            var r = t.Copy();
            if (!My.Parts.Contains("Fondo") || r.Wall == null) r.Wall = now.Wall;
            if (!My.Parts.Contains("Cursores") || r.Cursors == null) r.Cursors = now.Cursors;
            if (!My.Parts.Contains("Colores") || r.Paint == null) r.Paint = now.Paint;
            if (!My.Parts.Contains("Iconos") || r.Icons == null) r.Icons = now.Icons;
            if (!My.Parts.Contains("Widgets")) r.Widgets = null;
            if (StartOrb.Ready() && !My.Parts.Contains("Botón")) r.Orb = now.Orb;
            r.Orb ??= now.Orb;
            return r;
        }

        /// <summary>El ancho de la muestra grande: lo que deja la ventana, para que lo de al lado no se corte.</summary>
        double Big(double beside)
        {
            double room = Room, tall = ActualHeight > 0 ? ActualHeight : Height;
            // En pantallas anchas crece, sin comerse el alto ni lo que va al lado.
            double most = Roomy ? Math.Min(room * (_page == "Inicio" ? .5 : .38), tall * .5 * Shape) : Math.Min(room * .5, tall * .42 * Shape);
            return Math.Round(Math.Clamp(room - beside, 300, Math.Max(640, most)) / 20) * 20;
        }
        double Room => (ActualWidth > 0 ? ActualWidth : Width) - (Folded ? 134 : 300);
        /// <summary>Ventana muy ancha (ultrawide a pantalla completa): caben dos columnas.</summary>
        bool Roomy => Room > 1900;
        double _roomWas;
        string NowName()
        {
            if (My.NowTheme != null) return My.NowTheme;
            var now = Current();
            string arrow = RealCursor("Arrow"), windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            bool mine = now.Icons != null || now.Cursors != null || now.Wall != null || (arrow != null && !arrow.StartsWith(windows, StringComparison.OrdinalIgnoreCase));
            return mine ? "Tu combinación" : "Lo de Windows";
        }
        RealBar.Shot _bar;
        RealBar.Shot Bar()
        {
            try { return RealBar.Take() ?? _bar; } catch (Exception ex) when (Trouble(ex) || ex is COMException || ex is OverflowException) { return _bar; }
        }
        /// <summary>El menú, solo con los dibujos. Se pliega solo en ventanas estrechas, salvo que la persona diga otra cosa.</summary>
        bool Folded => Settings.Current.Folded ?? (ActualWidth > 0 ? ActualWidth : Width) < 960;
        bool _foldedWas;
        void Fold_Click(object sender, RoutedEventArgs e) { Settings.Current.Folded = !Folded; Settings.Save(); ShowPage(_page); }

        /// <summary>Una sección que se abre y se cierra pulsando su título. Se recuerda.</summary>
        FrameworkElement Section(string key, string name, Func<UIElement> body, int count = 0, string note = null)
        {
            var mark = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L6,6 L11,1"), Stroke = Hex(Sweets[0]), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 12, 0), RenderTransformOrigin = new Point(.5, .5) };
            var hold = new ContentControl { Focusable = false };
            var title = With(new StackPanel { Orientation = Orientation.Horizontal }, mark, Text(name, 18, null, true), count > 0 ? Gap(Muted(count.ToString(), 13), 10, 4, 0, 0) : null, note == null ? null : Gap(Muted(note, 13), 10, 4, 0, 0));
            var head = new Button { Style = StyleOf("FlatButton"), Height = 42, Content = title, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 0, 10), HorizontalContentAlignment = HorizontalAlignment.Left, HorizontalAlignment = HorizontalAlignment.Stretch };
            void Show()
            {
                bool shut = My.Shut.Contains(key);
                mark.RenderTransform = new RotateTransform(shut ? -90 : 0);
                hold.Content = shut ? null : body();        // cerrada no se dibuja: así también va más ligera
                head.ToolTip = L.T(shut ? "Abrir" : "Cerrar");
            }
            head.Click += (s, e) => { if (!My.Shut.Remove(key)) My.Shut.Add(key); Settings.Save(); Show(); };
            Show();
            return Gap(With(new StackPanel(), head, hold), 0, 0, 0, 8);
        }

        double _bigWas;
        DispatcherTimer _fit;
        void Refit()
        {
            if (Folded == _foldedWas && (_page is not ("Inicio" or "Temas completos") || Big(330) == _bigWas) && (_page != "Cursores" || Room > 1900 == _roomWas > 1900)) return;
            if (_fit == null) { _fit = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; _fit.Tick += (s, e) => { _fit.Stop(); if (!_busy) ShowPage(_page); }; }
            _fit.Stop(); _fit.Start();
        }

        BitmapSource _realWall;
        /// <summary>El fondo que se ve ahora mismo, lo haya puesto quien lo haya puesto.</summary>
        BitmapSource RealWall()
        {
            if (_realWall != null) return _realWall;
            try
            {
                var (all, _) = Walls.Showing();
                string f = all.OrderBy(s => Math.Abs(s.screen.X) + Math.Abs(s.screen.Y)).Select(s => s.file).FirstOrDefault(x => x != null);
                if (f != null) _realWall = Walls.Picture(f, 1290);
            }
            catch (Exception ex) when (Trouble(ex) || ex is COMException || ex is OverflowException) { }
            return _realWall;
        }

        /// <summary>El cursor que hay puesto en Windows.</summary>
        static string RealCursor(string role)
        {
            try
            {
                using var root = Engine.Root("HKCU");
                using var k = root.OpenSubKey(@"Control Panel\Cursors");
                string f = Environment.ExpandEnvironmentVariables(k?.GetValue(role) as string ?? "");
                if (File.Exists(f)) return f;
                f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors", role switch { "Arrow" => "aero_arrow.cur", "Hand" => "aero_link.cur", "Wait" => "aero_busy.ani", _ => "aero_working.ani" });
                return File.Exists(f) ? f : null;
            }
            catch (Exception ex) when (Trouble(ex)) { return null; }
        }

        // ---------- Los iconos que enseña Windows ahora ----------

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileInfo2 { public IntPtr Icon; public int Index; public uint Attributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")] static extern IntPtr InfoOf(string path, uint attributes, ref FileInfo2 info, uint size, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")] static extern IntPtr InfoOf(IntPtr pidl, uint attributes, ref FileInfo2 info, uint size, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, IntPtr bind, out IntPtr pidl, uint ask, out uint got);
        [DllImport("shell32.dll")] static extern int SHGetImageList(int size, ref Guid id, out IntPtr list);
        [DllImport("comctl32.dll")] static extern IntPtr ImageList_GetIcon(IntPtr list, int index, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

        readonly Dictionary<string, BitmapSource> _shown = new Dictionary<string, BitmapSource>();

        BitmapSource RealIcon(string slot)
        {
            if (_shown.TryGetValue(slot, out var done)) return done;
            BitmapSource pic = null;
            try
            {
                const uint index = 0x4000, byName = 0x10, byPidl = 0x8;
                var info = new FileInfo2();
                uint size = (uint)Marshal.SizeOf<FileInfo2>();
                string Home(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
                string special = slot switch { "equipo" => "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "papelera_llena" => "::{645FF040-5081-101B-9F08-00AA002F954E}", _ => null };
                string path = slot switch
                {
                    "documentos" => Home(Environment.SpecialFolder.MyDocuments), "musica" => Home(Environment.SpecialFolder.MyMusic), "imagenes" => Home(Environment.SpecialFolder.MyPictures), "videos" => Home(Environment.SpecialFolder.MyVideos),
                    "descargas" => Path.Combine(Home(Environment.SpecialFolder.UserProfile), "Downloads"), "disco_windows" => Path.GetPathRoot(Home(Environment.SpecialFolder.Windows)), _ => null
                };
                IntPtr ok;
                if (special != null)
                {
                    if (SHParseDisplayName(special, IntPtr.Zero, out var pidl, 0, out _) != 0) return null;
                    try { ok = InfoOf(pidl, 0, ref info, size, index | byPidl); } finally { Marshal.FreeCoTaskMem(pidl); }
                }
                else if (path != null && Directory.Exists(path)) ok = InfoOf(path, 0, ref info, size, index);
                else ok = InfoOf(slot switch { "pdf" => "a.pdf", "audio" => "a.mp3", "zip" => "a.zip", _ => "carpeta" }, slot is "pdf" or "audio" or "zip" ? 0x80u : 0x10u, ref info, size, index | byName);
                var id = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                if (ok != IntPtr.Zero && SHGetImageList(2, ref id, out var list) == 0)
                {
                    var icon = ImageList_GetIcon(list, info.Index, 1);
                    Marshal.Release(list);
                    if (icon != IntPtr.Zero) try { pic = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); pic.Freeze(); } finally { DestroyIcon(icon); }
                }
            }
            catch (Exception ex) when (Trouble(ex) || ex is COMException || ex is EntryPointNotFoundException) { }
            return _shown[slot] = pic;
        }

        void LookAgain() { _realWall = null; _shown.Clear(); }

        /// <summary>Al volver a la app, por si has cambiado algo desde Windows.</summary>
        void ComeBack()
        {
            if (_busy || Veil.Visibility == Visibility.Visible || _page is not ("Inicio" or "Temas completos")) return;
            string was = _lookNow;
            LookAgain();
            if (was != (_lookNow = Fingerprint())) ShowPage(_page);
        }
        string _lookNow;
        string Fingerprint()
        {
            try
            {
                var p = Look.Now();
                var f = WidgetStore.Load();
                return string.Join("|", string.Join(";", Walls.Showing().all.Select(s => s.file + (s.file != null && File.Exists(s.file) ? File.GetLastWriteTimeUtc(s.file).Ticks : 0))), RealCursor("Arrow"), p.Color, p.Dark, p.DarkBar, p.Glass, p.OnBar, f.On, f.On ? System.Text.Json.JsonSerializer.Serialize(f.Items.Select(i => new { i.Kind, i.X, i.Y, i.W, i.H })) + f.Look.Name : "");
            }
            catch (Exception ex) when (Trouble(ex) || ex is COMException) { return null; }
        }

        // ---------- El dibujo ----------

        /// <summary>Un escritorio de mentira con la combinación: así se ve antes de cambiar nada. En grande lleva dentro la forma de tu pantalla, un programa y tus widgets.</summary>
        FrameworkElement Desktop(Theme t, double width, bool big = false, bool real = false)
        {
            double wide = big ? Math.Round(540 * Shape) : 960;
            var wall = AllWalls.FirstOrDefault(w => w.Key == t.Wall);
            var pack = _packs.FirstOrDefault(p => p.Name == t.Icons);
            var cursor = Cursors.FirstOrDefault(c => c.Name == t.Cursors);
            var paint = t.Paint ?? Look.Now();
            if (Look.BarIsOff()) { var now = Look.Now(); paint = paint.Copy(); paint.DarkBar = now.DarkBar; paint.Glass = now.Glass; paint.OnBar = now.OnBar; }
            // Si la barra la lleva otro programa (StartAllBack, Windhawk…), el color de Windows no la pinta.
            bool clear = false;
            if (Look.BarIsOff() || Look.WindhawkExe() != null)
            {
                if (big || _bar == null) _bar = Bar();
                clear = _bar != null && Look.Now() is var w0 && w0.OnBar && w0.DarkBar && !RealBar.Wears(_bar, Hex(w0.Color).Color);
            }
            var pic = wall == null ? RealWall() : big ? Thumb(wall, 1290, wall.For((int)wide * 2, 1080)) : Thumb(wall, 480);
            var c = new Canvas { Width = wide, Height = 540, ClipToBounds = true };
            void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            Put(Rounded(pic, wide, 540, 0), 0, 0);
            Image Icon(string slot, double s) => Picture(pack == null ? RealIcon(slot) : pack.Get(slot) is PackIcon i ? PictureOf(pack, i, big ? 96 : 32) : null, s);
            Image Point(string role, double s) => CursorImage(cursor?.PathOf(role) ?? RealCursor(role), 48, s);
            bool lightWall = wall != null && wall.Name.Contains("clar", StringComparison.OrdinalIgnoreCase);
            int n = 0;
            foreach (var (slot, name) in new[] { ("equipo", "Este equipo"), ("papelera_llena", "Papelera"), ("carpeta", "Mis cosas"), ("musica", "Música"), ("imagenes", "Imágenes") })
            {
                var l = Text(name, 12, lightWall ? Hex("#333333") : Brushes.White);
                l.TextAlignment = TextAlignment.Center;
                Put(With(new StackPanel { Width = 86 }, Icon(slot, 58), l), 14, 12 + 92 * n++);
            }

            // Los widgets: los tuyos si están encendidos; si no, un reloj de muestra con el estilo del tema.
            BitmapSource Under(double x, double y, double w, double h)
            {
                if (pic == null) return null;
                double k = Math.Max(wide / pic.PixelWidth, 540.0 / pic.PixelHeight), ox = (pic.PixelWidth * k - wide) / 2, oy = (pic.PixelHeight * k - 540) / 2;
                int L = Math.Clamp((int)((x + ox) / k), 0, pic.PixelWidth - 2), T = Math.Clamp((int)((y + oy) / k), 0, pic.PixelHeight - 2);
                return new CroppedBitmap(pic, new Int32Rect(L, T, Math.Clamp((int)(w / k), 1, pic.PixelWidth - L), Math.Clamp((int)(h / k), 1, pic.PixelHeight - T)));
            }
            WidgetFile mine = null;
            if (big) try { mine = WidgetStore.Load(); } catch (Exception ex) when (Trouble(ex)) { }
            void Widget(WidgetItem w, WidgetLook look, double x, double y, double k)
            {
                var f = new WidgetFace(w, look, null) { IsHitTestVisible = false, Width = w.W, Height = w.H, RenderTransform = new ScaleTransform(k, k) };
                if (look.Solid < 1) f.Behind(Under(x, y, w.W * k, w.H * k));
                Put(f, x, y);
            }
            bool yours = mine != null && (mine.On || t.Widgets != null) && mine.Items.Count > 0;
            if (yours)
            {
                double k = 540 / SystemParameters.PrimaryScreenHeight;
                foreach (var w in mine.Items.Where(w => w.X >= 0 && w.Y >= 0 && w.X < SystemParameters.PrimaryScreenWidth && w.Y < SystemParameters.PrimaryScreenHeight)) Widget(w, t.Widgets != null ? WidgetLook.Of(t.Widgets) : w.Look ?? mine.Look, w.X * k, w.Y * k, k);
            }
            else if (t.Widgets != null) Widget(WidgetKind.Of("reloj").New(), WidgetLook.Of(t.Widgets), big ? 130 : 180, big ? 20 : 24, big ? .8 : .86);

            Brush glass = Hex(paint.DarkBar ? paint.Glass ? "#B3141418" : "#FF1C1C20" : paint.Glass ? "#CCF6F4F8" : "#FFF1F0F4");
            var accent = Hex(paint.Color);
            Brush face = Hex(paint.Dark ? "#F21E1E22" : "#F7FFFFFF"), ink = paint.Dark ? Brushes.White : Hex("#26262B"), soft = Hex(paint.Dark ? "#FF2C2C32" : "#FFF0EEF4");
            Border Window(string title, double w, double h, UIElement body, UIElement foot = null)
            {
                var d = new DockPanel();
                var marks = Text("—   ▢   ✕", 9, ink);
                marks.HorizontalAlignment = HorizontalAlignment.Right;
                marks.Margin = new Thickness(0, 11, 12, 0);
                var bar = With(new Grid { Height = 34 }, Gap(Text(title, 12.5, ink, true), 14, 9, 0, 0), marks);
                DockPanel.SetDock(bar, Dock.Top);
                d.Children.Add(bar);
                if (foot != null) { DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot); }
                d.Children.Add(body);
                return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(12), Background = face, BorderThickness = new Thickness(1.5), BorderBrush = paint.OnTitles ? accent : Hex("#33888888"), Child = d };
            }
            double right = wide - 394;
            if (big)
            {
                // Un programa abierto, con las piezas del tema.
                var side = new StackPanel { Width = 104, Margin = new Thickness(10, 4, 8, 0) };
                foreach (var (name, on) in new[] { ("Inicio", false), ("Temas", true), ("Fondos", false), ("Cursores", false), ("Iconos", false) })
                    side.Children.Add(new Border { Height = 28, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 0, 4), Background = on ? accent : Brushes.Transparent, Child = Gap(Text(name, 12, on ? Brushes.White : ink, on), 10, 6, 0, 0) });
                Border Tile(UIElement e) => new Border { Width = 86, Height = 68, CornerRadius = new CornerRadius(9), Background = soft, Margin = new Thickness(0, 0, 7, 7), Child = e };
                var strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                foreach (var hex in (paint.Show ?? Look.Palettes.FirstOrDefault(p => Same(p, paint))?.Show ?? new[] { paint.Color }).Take(5)) strip.Children.Add(new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Fill = Hex(hex), Stroke = Hex("#55888888"), Margin = new Thickness(-2, 0, -2, 0) });
                var orbs = OrbFace(t.Orb);
                var tiles = With(new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }, Tile(Rounded(pic, 86, 68, 9)), Tile(Icon("carpeta", 48)), Tile(Point("Arrow", 42)), Tile(strip), orbs == null ? null : Tile(Picture(orbs, 44)), Tile(Icon("documentos", 48)));
                var go = new Border { Background = accent, CornerRadius = new CornerRadius(7), Padding = new Thickness(16, 6, 16, 6), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0), Child = Text("Poner este tema", 12, Brushes.White, true) };
                var body = new DockPanel();
                DockPanel.SetDock(side, Dock.Left);
                With(body, side, With(new StackPanel(), tiles, go));
                // Se aparta de tus widgets si hay sitio.
                double at = Math.Max(128, right - 440);
                Put(Window("Personal Studio", 420, 256, body), at, 206);
            }
            // El Explorador.
            var files = new WrapPanel { Margin = new Thickness(14, 12, 8, 0) };
            foreach (var s in new[] { "documentos", "descargas", "videos", "pdf", "audio", "zip" }.Where(s => pack == null || pack.Get(s) != null)) files.Children.Add(Gap(Icon(s, 62), 6, 2, 12, 10));
            var ok = new Border { Background = accent, CornerRadius = new CornerRadius(7), Padding = new Thickness(18, 7, 18, 7), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 14, 12), Child = Text("Aceptar", 12, Brushes.White, true) };
            Put(Window("Explorador", 330, 262, files, ok), right, 92);
            Put(Point("Arrow", 48), right + 312, 330);
            Put(Point("Hand", 42), right + 60, 392); Put(Point("Wait", 42), right + 120, 392); Put(Point("AppStarting", 42), right + 180, 392);

            // La barra. En «así lo tienes ahora» es la tuya de verdad, con tus iconos.
            Image photo = null;
            if (real && (_bar = Bar()) is RealBar.Shot shot)
            {
                photo = new Image { Source = shot.Picture, Width = wide, Height = Math.Max(1, shot.Height * 540), Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            }
            var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (OrbFace(t.Orb) is BitmapSource orb) icons.Children.Add(Gap(Picture(orb, 42), 5, 0, 5, 0));
            foreach (var s in new[] { "carpeta", "disco_windows", "usb" }) icons.Children.Add(Gap(Icon(s, 32), 7, 0, 7, 0));
            if (big && pack != null) foreach (var s in new[] { "app:p_navegador", "app:p_chat", "app:p_musica", "app:p_juegos", "app:p_ajustes" }) if (pack.Get(s) != null) icons.Children.Add(Gap(Icon(s, 32), 7, 0, 7, 0));
            var clock = Text("", 11, paint.DarkBar ? Brushes.White : Hex("#26262B"));
            void Hour() => clock.Text = DateTime.Now.ToString("HH:mm") + "\n" + DateTime.Now.ToString("d", L.Culture);
            Hour();
            clock.TextAlignment = TextAlignment.Right;
            clock.HorizontalAlignment = HorizontalAlignment.Right;
            clock.VerticalAlignment = VerticalAlignment.Center;
            clock.Margin = new Thickness(0, 0, 14, 0);
            if (photo != null) Put(photo, 0, _bar.Top * 540);
            else Put(new Border { Width = wide, Height = 48, Background = clear ? Hex("#26000000") : paint.OnBar && paint.DarkBar ? accent : glass, Child = With(new Grid(), icons, clock, new Border { Width = 26, Height = 3, CornerRadius = new CornerRadius(2), Background = accent, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) }) }, 0, 492);
            var view = new Viewbox { FlowDirection = FlowDirection.LeftToRight, Width = width, Child = c, Stretch = Stretch.Uniform };
            view.Clip = new RectangleGeometry(new Rect(0, 0, width, width * 540 / wide), big ? 16 : 10, big ? 16 : 10);
            if (big)
            {
                var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                tick.Tick += (s, e) => { Hour(); if (photo != null && IsActive && Bar() is RealBar.Shot again) { _bar = again; photo.Source = again.Picture; } };
                view.Loaded += (s, e) => { tick.Start(); view.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.35, 1, TimeSpan.FromMilliseconds(260))); };
                view.Unloaded += (s, e) => tick.Stop();
            }
            return view;
        }
    }
}
