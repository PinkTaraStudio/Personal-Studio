using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace IconStudio
{
    public partial class MainWindow
    {
        static bool Trouble(Exception ex) => Expected(ex) || ex is System.Runtime.InteropServices.COMException || ex is InvalidOperationException;
        static Settings My => Settings.Current;

        /// <summary>Un cambio con su aviso de espera y su mensaje si falla.</summary>
        async Task<bool> Do(string title, Action<Action<string>> job, string where)
        {
            if (_busy) return false;
            _busy = true;
            var tell = Working(title);
            string error = null;
            try { await Work(() => { job(tell); return 0; }); }
            catch (Exception ex) when (Trouble(ex)) { error = ex.Message; }
            _busy = false;
            HideVeil();
            Settings.Save();
            ShowPage(_page);
            if (error == null) return true;
            Ask("Windows no lo ha dejado cambiar", L.T(error) + (where == null ? "" : L.T("\n\nPuedes hacerlo tú en la ventana de Windows.")), where == null ? "Vale" : "Abrir la ventana de Windows", where == null ? null : () => OpenDoor(where), where == null ? null : "Cerrar");
            return false;
        }

        void OpenDoor(string name) { string e = Look.Go(name); if (e != null) Tell("No se ha podido abrir", e); }
        void OpenMine(string dir) { Directory.CreateDirectory(dir); OpenFolder(dir); }
        static string Cap(string s, int n) => s.Length <= n ? s : s[..n] + "…";

        UIElement Doors(IEnumerable<Look.Door> doors)
        {
            var p = new WrapPanel();
            int i = 0;
            foreach (var d in doors)
            {
                var icon = Glyph(d.Icon, 20, Hex(Sweets[i++ % Sweets.Length]));
                icon.Width = 34;
                var b = Btn(d.Name, () => { string e = Look.Go(d); if (e != null) Tell("No se ha podido abrir", e); });
                b.Content = With(new StackPanel { Orientation = Orientation.Horizontal }, icon, With(new StackPanel { Width = 166 }, Short(Text(d.Name, 14, null, true)), Short(Muted(d.Note, 12))));
                b.ToolTip = L.T(d.Note);
                b.Width = 232;
                b.Height = 62;
                b.Padding = new Thickness(14, 0, 8, 0);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.Margin = new Thickness(0, 0, 10, 10);
                p.Children.Add(b);
            }
            return p;
        }

        static TextBlock Short(TextBlock t) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }

        UIElement SwitchRow(string name, string note, bool on, Action<bool> set)
        {
            var g = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(With(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) }, Text(name, 14, null, true), note == null ? null : Muted(note, 12)));
            var s = new CheckBox { Style = StyleOf("Switch"), IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
            bool back = false;     // con Checked y no con Click: así también vale con teclado y lectores de pantalla
            void Turn() { if (back) return; if (_busy) { back = true; s.IsChecked = !s.IsChecked; back = false; } else set(s.IsChecked == true); }
            s.Checked += (o, e) => Turn(); s.Unchecked += (o, e) => Turn();
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
            return g;
        }

        ComboBox Combo(IEnumerable<string> items, int at, double width, Action<int> pick)
        {
            var c = new ComboBox { Style = StyleOf("GlassCombo"), Width = width };
            foreach (var i in items) c.Items.Add(L.T(i));
            c.SelectedIndex = at;
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0) pick(c.SelectedIndex); };
            return c;
        }

        // ---------- Aviso de reinicio ----------

        void IconsWaiting() { My.IconsChanged = DateTime.Now; Settings.Save(); }

        /// <summary>El aviso de abajo: sale si el Explorador lleva abierto desde antes de cambiar los iconos.</summary>
        void ShowRestart()
        {
            bool wait = false;
            if (My.IconsChanged is DateTime when)
            {
                int session = System.Diagnostics.Process.GetCurrentProcess().SessionId;
                foreach (var p in System.Diagnostics.Process.GetProcessesByName("explorer"))
                    using (p) try { if (p.SessionId == session && p.StartTime < when) wait = true; } catch (Exception ex) when (Trouble(ex)) { }
                if (!wait) { My.IconsChanged = null; Settings.Save(); }
            }
            RestartBar.Visibility = wait ? Visibility.Visible : Visibility.Collapsed;
            RestartBar.BorderBrush = Rainbow();
        }

        void Restart_Click(object sender, RoutedEventArgs e)
        {
            if (!_busy) Ask("¿Reiniciar el Explorador?", "La barra desaparece unos segundos y se cierran las carpetas abiertas. Tus programas siguen abiertos.", "Reiniciar", RestartShell);
        }

        // ---------- El icono de Personal Studio ----------

        /// <summary>La propia app va con el pack que tienes puesto: su ventana y, si acabas de anclarla a la barra, también su acceso.</summary>
        async void Dress()
        {
            try
            {
                string applied = Engine.LoadBackup().Applied;
                var pack = _packs.FirstOrDefault(p => p.Name == applied);
                var icon = pack?.Get("app:iconstudio");
                Icon = (icon == null ? null : PictureOf(pack, icon, 256)) ?? _plain;
                if (icon == null || _busy) return;
                var links = await Task.Run(() => Engine.Bare(icon));
                if (_busy || links.All(My.Dressed.Contains)) return;
                foreach (var l in links) My.Dressed.Add(l);
                Settings.Save();
                var r = await Task.Run(() => Engine.ApplyApp(pack, icon));
                if (r.Lines.Any(l => l.Ok)) IconsWaiting();
                ShowRestart();
            }
            catch (Exception ex) when (Trouble(ex)) { }
        }

        // ---------- Iconos de aplicaciones ----------

        async void ApplyAppIcon(PackIcon icon)
        {
            var pack = _pack;
            Report r = null;
            if (!await Do(L.F("Poniendo {0}", icon.Name), t => r = Engine.ApplyApp(pack, icon), null)) return;
            if (r.Lines.Count == 0) { Ask("No he encontrado ese programa", "No veo ningún acceso directo suyo en tu escritorio, tu menú Inicio ni tu barra. Puedes crear uno con este icono y anclarlo.", "Crear acceso directo", () => MakeLink(icon)); return; }
            if (r.Bad > 0) { Tell("No se ha podido", string.Join("\n", r.Lines.Where(l => !l.Ok).Select(l => l.Text))); return; }
            IconsWaiting();
            ShowNow();
            Tell("Puesto", L.F("{0} de {1}. Si en la barra sigue el de antes, usa el botón de abajo.", r.Lines[0].Text, string.Join(", ", (icon.Words ?? new[] { icon.Name }).Take(2))));
        }

        void MakeLink(PackIcon icon) => Try(() =>
        {
            string path = Engine.MakeShortcut(_pack, icon);
            if (path == null) Tell("No encuentro ese programa", L.F("No veo ningún acceso directo de {0} en este PC.", string.Join(", ", (icon.Words ?? new[] { icon.Name }).Take(3))));
            else Tell("Está en tu escritorio", L.F("«{0}». Para tenerlo en la barra: clic derecho → Mostrar más opciones → Anclar a la barra de tareas, y quita el de antes.", Path.GetFileNameWithoutExtension(path)));
        });

        // ---------- Cursores ----------

        List<CursorPack> _cursors;
        string _cursorPack, _role = "Arrow";
        List<CursorPack> Cursors => _cursors ??= CursorPacks.All();
        readonly Dictionary<string, CursorFile.Frames> _frames = new Dictionary<string, CursorFile.Frames>();

        CursorFile.Frames FramesOf(string path, int size)
        {
            string key = path + "|" + size;
            if (_frames.TryGetValue(key, out var f)) return f;
            try { f = CursorFile.Read(path, size); } catch (Exception ex) when (Trouble(ex) || ex is OverflowException) { f = null; }
            return _frames[key] = f;
        }

        /// <summary>El cursor, moviéndose si es animado.</summary>
        Image CursorImage(string path, int size, double show)
        {
            var f = path == null ? null : FramesOf(path, size);
            var img = Picture(f?.Pictures[0], show);
            if (f == null || f.Pictures.Count < 2) return img;
            var a = new ObjectAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            int t = 0;
            for (int i = 0; i < f.Pictures.Count; i++) { a.KeyFrames.Add(new DiscreteObjectKeyFrame(f.Pictures[i], TimeSpan.FromMilliseconds(t))); t += Math.Max(16, f.Milliseconds[i]); }
            a.Duration = TimeSpan.FromMilliseconds(t);
            img.Loaded += (s, e) => img.BeginAnimation(Image.SourceProperty, a);
            img.Unloaded += (s, e) => img.BeginAnimation(Image.SourceProperty, null);
            return img;
        }

        UIElement CursorsPage()
        {
            var pack = Cursors.FirstOrDefault(p => p.Name == _cursorPack) ?? Cursors.FirstOrDefault(p => p.Name == My.NowCursors) ?? Cursors.FirstOrDefault();
            _cursorPack = pack?.Name;
            var top = With(new StackPanel(), Head("Cursores"), Gap(Muted("Cambian al momento, sin reiniciar nada.", 14), 0, 4, 0, 14));
            var tools = new WrapPanel();
            if (pack != null)
            {
                var which = Combo(Cursors.Select(p => p.Name), Cursors.IndexOf(pack), 210, i => { _cursorPack = Cursors[i].Name; ShowPage("Cursores"); });
                which.Margin = new Thickness(0, 0, 10, 10);
                tools.Children.Add(which);
                tools.Children.Add(Btn("Poner estos cursores", () => ApplyCursors(pack), true));
            }
            tools.Children.Add(Btn("Importar pack…", () =>
            {
                var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige un ZIP o varios cursores"), Filter = L.T("Cursores|*.zip;*.cur;*.ani;*.inf") };
                if (d.ShowDialog(this) == true) ImportCursors(d.FileNames);
            }));
            tools.Children.Add(Btn("Ventana de cursores de Windows", () => OpenDoor("Cursores"), false, "La de siempre, con la lista de punteros"));
            foreach (FrameworkElement e in tools.Children) e.Margin = new Thickness(0, 0, 10, 10);
            top.Children.Add(tools);

            int now = CursorPacks.Size();
            var sizes = new WrapPanel { Margin = new Thickness(0, 4, 0, 8) };
            sizes.Children.Add(Gap(Text("Tamaño", 14, null, true), 0, 7, 12, 0));
            foreach (var (n, s) in new[] { ("Normal", 32), ("Mediano", 48), ("Grande", 64), ("Muy grande", 96), ("Gigante", 128) }) sizes.Children.Add(Chip(n, s == now, async () => await Do("Cambiando el tamaño", t => CursorPacks.SetSize(s), "Tamaño del puntero")));
            top.Children.Add(sizes);
            if (pack == null) { top.Children.Add(Muted("Todavía no hay ningún pack de cursores.", 14)); return Scroll(top); }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            Grid.SetColumnSpan(top, 2);
            grid.Children.Add(top);
            var tiles = new WrapPanel();
            int face64 = Roomy ? 112 : 64;
            foreach (var r in CursorRole.All)
            {
                string f = pack.PathOf(r.Id);
                var label = Text(r.Name, 12.5, null, true);
                label.TextAlignment = TextAlignment.Center;
                UIElement face = f == null ? new Border { Width = face64, Height = face64, Child = Center(Muted("El de Windows", 11)) } : CursorImage(f, face64, face64);
                var b = new Button { Style = StyleOf("Tile"), ToolTip = r.Name, Content = With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, face, Gap(label, 0, 10, 0, 0)) };
                if (Roomy) { b.Width = 200; b.Height = 196; label.FontSize = 14; }
                if (r.Id == _role) b.BorderBrush = Rainbow();
                b.Click += (s, e) => { if (_busy) return; _role = r.Id; ShowPage("Cursores"); };
                tiles.Children.Add(b);
            }
            var scroll = Scroll(tiles);
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);
            var role = CursorRole.All.First(r => r.Id == _role);
            string path = pack.PathOf(_role);
            var side = new StackPanel();
            // Mitad negra y mitad blanca: tiene que verse bien en las dos.
            var stage = new UniformGrid { Columns = 2 };
            stage.Children.Add(new Border { Background = Brushes.Black, Height = 130, CornerRadius = new CornerRadius(14, 0, 0, 14), Child = CursorImage(path, 96, 96) });
            stage.Children.Add(new Border { Background = Brushes.White, Height = 130, CornerRadius = new CornerRadius(0, 14, 14, 0), Child = CursorImage(path, 96, 96) });
            side.Children.Add(stage);
            side.Children.Add(Gap(Text(role.Name, 19, null, true), 0, 14, 0, 4));
            if (path != null) side.Children.Add(Gap(Muted(Path.GetExtension(path).ToUpperInvariant() == ".ANI" ? "Animado" : "Fijo"), 0, 0, 0, 12));
            void Wide(Button b) { b.Margin = new Thickness(0, 0, 0, 8); b.HorizontalAlignment = HorizontalAlignment.Stretch; side.Children.Add(b); }
            Wide(Btn("Cambiar este…", () => ChangeCursor(pack, role)));
            if (role.Id == "Wait" && File.Exists(Path.Combine(pack.Dir, "Loading.ani"))) Wide(Btn(Path.GetFileName(path) == "Loading.ani" ? "Usar el corazón" : "Usar la flor que gira", () => Edit(pack, p => p.Files["Wait"] = Path.GetFileName(path) == "Loading.ani" ? "Wait.ani" : "Loading.ani")));
            if (path != null) Wide(Btn("Dejar el de Windows", () => Edit(pack, p => p.Files.Remove(role.Id))));
            Wide(Btn("Guardar el pack en ZIP…", () =>
            {
                var d = new SaveFileDialog { FileName = L.F("{0} cursores.zip", pack.Name), Filter = L.T("Pack de cursores (*.zip)|*.zip") };
                if (d.ShowDialog(this) == true) Try(() => { CursorPacks.Export(pack, d.FileName); Tell("Guardado", "Lleva todos los cursores del pack."); });
            }));
            if (!pack.ReadOnly) Wide(Btn("Borrar este pack", () => Ask(L.F("¿Borrar «{0}»?", pack.Name), "Si lo tienes puesto, seguirá puesto.", "Borrar", () => Try(() => { Directory.Delete(pack.Dir, true); _cursors = null; _cursorPack = null; ShowPage("Cursores"); }))));
            var card = Card(side, 16);
            card.VerticalAlignment = VerticalAlignment.Top;
            var holder = Scroll(card);
            holder.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetRow(holder, 1);
            Grid.SetColumn(holder, 1);
            grid.Children.Add(holder);
            return grid;
        }

        /// <summary>El pack que viene con la app no se toca: el cambio se hace en una copia tuya.</summary>
        void Edit(CursorPack pack, Action<CursorPack> change) => Try(() =>
        {
            if (pack.ReadOnly) pack = CursorPacks.Copy(pack, L.F("{0} mío", pack.Name));
            change(pack);
            pack.Save();
            _cursors = null;
            _frames.Clear();
            _cursorPack = pack.Name;
            ShowPage("Cursores");
        });

        void ChangeCursor(CursorPack pack, CursorRole role)
        {
            var d = new OpenFileDialog { Title = L.F("Elige el cursor para «{0}»", role.Name), Filter = L.T("Cursores|*.cur;*.ani") };
            if (d.ShowDialog(this) != true) return;
            Edit(pack, p =>
            {
                CursorFile.Read(d.FileName, 32, 1);
                string name = Path.GetFileNameWithoutExtension(d.FileName), ext = Path.GetExtension(d.FileName), file = name + ext;
                for (int n = 2; File.Exists(Path.Combine(p.Dir, file)); n++) file = name + " " + n + ext;
                File.Copy(d.FileName, Path.Combine(p.Dir, file));
                p.Files[role.Id] = file;
            });
        }

        async void ImportCursors(string[] files)
        {
            CursorPack p = null;
            if (!await Do("Importando cursores", t => p = CursorPacks.Import(files), null)) return;
            _cursors = null;
            if (p == null) { Tell("No he encontrado cursores", "Ahí no hay archivos CUR ni ANI que se puedan leer."); return; }
            _cursorPack = p.Name;
            ShowPage("Cursores");
            Tell("Importado", L.F("{0} cursores colocados. Los que falten se quedan con el de Windows.", p.Files.Count));
        }

        async void ApplyCursors(CursorPack pack)
        {
            if (await Do("Poniendo los cursores", t => CursorPacks.Apply(pack), "Cursores")) { My.NowCursors = pack.Name; My.NowTheme = null; Settings.Save(); ShowPage(_page); }
        }

        // ---------- Fondos ----------

        List<Wall> _walls;
        string _wallSet = "Todos", _wall;
        int _screen;
        List<Wall> AllWalls => _walls ??= Walls.All();
        readonly Dictionary<string, BitmapSource> _thumbs = new Dictionary<string, BitmapSource>();

        BitmapSource Thumb(Wall w, int width = 480, string file = null)
        {
            file ??= w.Small;
            string key = file + "|" + width;
            if (_thumbs.TryGetValue(key, out var b)) return b;
            try { b = Walls.Picture(file, width); } catch (Exception ex) when (Trouble(ex) || ex is OverflowException) { }
            Keep(key, b, width > 600);
            return b;
        }

        readonly List<string> _large = new List<string>();
        /// <summary>Las miniaturas se guardan todas; de las imágenes grandes, solo las tres últimas.</summary>
        void Keep(string key, BitmapSource b, bool large)
        {
            _thumbs[key] = b;
            if (!large) return;
            _large.Remove(key); _large.Add(key);
            while (_large.Count > 3) { _thumbs.Remove(_large[0]); _large.RemoveAt(0); }
        }

        static Border Rounded(BitmapSource picture, double w, double h, double r) => new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = picture == null ? Hex("#222222") : new ImageBrush(picture) { Stretch = Stretch.UniformToFill } };

        static string Like(Wall w) => "fondo:" + w.Key;
        List<Wall> ShownWalls() => AllWalls.Where(w => _wallSet == "Todos" || (_wallSet == "♥ Favoritos" ? My.Likes.Contains(Like(w)) : w.Collection == _wallSet)).ToList();

        UIElement WallsPage()
        {
            var shown = ShownWalls();
            if (shown.Count == 0 && _wallSet != "Todos" && _wallSet != "♥ Favoritos") { _wallSet = "Todos"; shown = ShownWalls(); }
            var pick = shown.FirstOrDefault(w => w.Key == _wall) ?? shown.FirstOrDefault(w => w.Key == My.NowWall) ?? shown.FirstOrDefault();
            _wall = pick?.Key;
            var tools = With(new WrapPanel(), Btn("Importar imágenes…", () =>
                {
                    var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige tus fondos"), Filter = L.T("Imágenes|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.tif;*.tiff") };
                    if (d.ShowDialog(this) == true) ImportWalls(d.FileNames);
                }, true), Btn("Importar carpeta…", () => { var d = new OpenFolderDialog { Title = L.T("Elige la carpeta con tus fondos") }; if (d.ShowDialog(this) == true) ImportWalls(new[] { d.FolderName }); }),
                Btn("Pase de fondos…", SlideDialog, false, "Que Windows los vaya cambiando solo"), Btn("Fondos de Windows", () => OpenDoor("Fondos"), false, "Abre Configuración → Fondo"));
            foreach (FrameworkElement e in tools.Children) e.Margin = new Thickness(0, 0, 10, 10);
            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
            foreach (var c in new[] { "Todos", "♥ Favoritos" }.Concat(AllWalls.Select(w => w.Collection).Distinct())) chips.Children.Add(Chip(c, c == _wallSet, () => { _wallSet = c; ShowPage("Fondos de pantalla"); }));
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            var top = With(new StackPanel(), Head("Fondos de pantalla"), Gap(Muted("Cada pantalla recibe el tamaño que le va, también las ultrawide.", 14), 0, 4, 0, 14), tools, chips);
            Grid.SetColumnSpan(top, 2);
            grid.Children.Add(top);
            var tiles = new WrapPanel();
            foreach (var w in shown)
            {
                var name = Text((My.Likes.Contains(Like(w)) ? "♥ " : "") + L.T(w.Name), 13, null, true);
                name.TextWrapping = TextWrapping.NoWrap;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.MaxWidth = 192;
                var b = new Button { Style = StyleOf("Tile"), Width = 212, Height = 152, ToolTip = L.T("Doble clic: ponerlo"), Content = With(new StackPanel(), Rounded(Thumb(w), 192, 108, 10), Gap(name, 2, 8, 0, 0)) };
                if (w.Key == _wall) b.BorderBrush = Rainbow();
                b.Click += (s, e) => { if (_busy) return; _wall = w.Key; ShowPageKeep(tiles); };
                b.MouseDoubleClick += (s, e) => { e.Handled = true; ApplyWall(w); };
                tiles.Children.Add(b);
            }
            if (shown.Count == 0) tiles.Children.Add(Muted(_wallSet == "♥ Favoritos" ? "Todavía no tienes favoritos. Pulsa el corazón de un fondo." : "No hay fondos.", 14));
            var scroll = Scroll(tiles);
            scroll.Tag = "lista";
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);
            if (_keepScroll > 0) { double k = _keepScroll; _keepScroll = 0; scroll.Loaded += (s, e) => scroll.ScrollToVerticalOffset(k); }
            if (pick == null) return grid;

            var screens = Walls.Screens();
            if (_screen > screens.Count) _screen = 0;
            var side = new StackPanel();
            var target = _screen == 0 ? screens[0] : screens[_screen - 1];
            double ratio = Math.Clamp((double)target.H / Math.Max(1, target.W), .25, .75);
            BitmapSource big = null;
            try { string f = pick.For(target.W, target.H); string key = f + "|700"; if (!_thumbs.TryGetValue(key, out big)) Keep(key, big = Walls.Picture(f, 700), true); } catch (Exception ex) when (Trouble(ex)) { }
            side.Children.Add(Rounded(big, 300, 300 * ratio, 12));
            side.Children.Add(Gap(Text(pick.Name, 19, null, true), 0, 12, 0, 2));
            side.Children.Add(Gap(Muted(pick.Files.Count > 1 ? string.Join(" · ", pick.Files.OrderBy(f => f.w * (long)f.h).Select(f => f.w + "×" + f.h)) : pick.Collection, 12), 0, 0, 0, 12));
            if (screens.Count > 1) side.Children.Add(Gap(Combo(new[] { "Todas las pantallas" }.Concat(screens.Select(s => s.Name)), _screen, 300, i => { _screen = i; ShowPage("Fondos de pantalla"); }), 0, 0, 0, 8));
            side.Children.Add(Gap(Combo(Walls.Fits, Math.Clamp(My.WallFit, 0, Walls.Fits.Length - 1), 300, i => { My.WallFit = i; Settings.Save(); }), 0, 0, 0, 12));
            void Wide(Button b) { b.Margin = new Thickness(0, 0, 0, 8); side.Children.Add(b); }
            Wide(Btn("Poner de fondo", () => ApplyWall(pick), true));
            Wide(Btn(My.Likes.Contains(Like(pick)) ? "♥ Quitar de favoritos" : "♡ Añadir a favoritos", () => { if (!My.Likes.Remove(Like(pick))) My.Likes.Add(Like(pick)); Settings.Save(); ShowPageKeep(tiles); }));
            if (!pick.ReadOnly) Wide(Btn("Borrar de la app", () => Ask("¿Borrar este fondo?", "Se borra la copia de «Mis fondos». Tu imagen original no se toca.", "Borrar", () => Try(() => { foreach (var f in pick.Files) File.Delete(f.file); _walls = null; ShowPage("Fondos de pantalla"); }))));
            var card = Card(side, 18);
            card.VerticalAlignment = VerticalAlignment.Top;
            var holder = Scroll(card);
            Grid.SetRow(holder, 1);
            Grid.SetColumn(holder, 1);
            grid.Children.Add(holder);
            return grid;
        }

        double _keepScroll;
        void ShowPageKeep(DependencyObject inside)
        {
            for (var p = inside; p != null; p = VisualTreeHelper.GetParent(p)) if (p is ScrollViewer s) { _keepScroll = s.VerticalOffset; break; }
            ShowPage(_page);
        }

        async void ApplyWall(Wall w)
        {
            var screens = Walls.Screens();
            var one = _screen > 0 && _screen <= screens.Count ? screens[_screen - 1] : null;
            if (await Do("Poniendo el fondo", t => Walls.Apply(w, My.WallFit, one), "Fondos")) { My.NowWall = w.Key; My.NowTheme = null; Settings.Save(); ShowNow(); }
        }

        async void ImportWalls(string[] files)
        {
            (int ok, List<string> bad) r = (0, new List<string>());
            if (!await Do("Importando fondos", t => r = Walls.Import(files, t), null)) return;
            _walls = null;
            _wallSet = r.ok > 0 ? "Mis fondos" : _wallSet;
            _wall = null;
            ShowPage("Fondos de pantalla");
            if (r.bad.Count > 0) Tell(r.ok > 0 ? L.F("{0} fondos importados", r.ok) : "No se han podido abrir", L.F("Estos no son imágenes que Windows pueda abrir:\n{0}", string.Join("\n", r.bad.Take(10))));
        }

        void SlideDialog()
        {
            var list = ShownWalls();
            if (list.Count < 2) { Tell("Hacen falta al menos dos", "Elige una colección con más fondos, o marca varios como favoritos."); return; }
            var times = new[] { (1, "1 minuto"), (10, "10 minutos"), (30, "30 minutos"), (60, "1 hora"), (360, "6 horas"), (1440, "1 día") };
            int at = 2;
            bool shuffle = true;
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var ok = Btn("Empezar", async () => { HideVeil(); if (await Do("Preparando el pase", t => Walls.SlideShow(list, times[at].Item1, shuffle), "Fondos")) { My.NowTheme = null; My.NowWall = null; Settings.Save(); } }, true);
            ok.Margin = new Thickness(0);
            With(row, Btn("Cancelar", HideVeil), ok);
            ShowVeil(With(new StackPanel { Width = 400 }, Gap(Text("Pase de fondos", 20, null, true), 0, 0, 0, 6), Gap(Muted(L.F("Con los {0} de «{1}». Los cambia el propio Windows: esta app no se queda abierta.", list.Count, _wallSet.Replace("♥ ", "")), 14), 0, 0, 0, 14),
                Text("Cambiar cada", 14, null, true), Gap(Combo(times.Select(t => t.Item2), at, 400, i => at = i), 0, 6, 0, 8), SwitchRow("En orden aleatorio", null, true, on => shuffle = on), row));
        }

        // ---------- Botón de inicio ----------

        void PickOrbs()
        {
            var d = new OpenFileDialog { Multiselect = true, Title = L.T("Elige botones de inicio"), Filter = L.T("Botones|*.png") };
            if (d.ShowDialog(this) == true) ImportOrbs(d.FileNames);
        }

        void ImportOrbs(string[] files) => Try(() =>
        {
            Directory.CreateDirectory(MyOrbs);
            var bad = new List<string>();
            foreach (var f in files)
            {
                try
                {
                    var i = Ico.Load(File.ReadAllBytes(f));
                    string stem = Path.GetFileNameWithoutExtension(f), name = stem;
                    for (int n = 2; OrbFile(name) != null; n++) name = stem + " " + n;
                    // Una tira de tres se guarda tal cual; de una imagen normal se hacen los tres dibujos.
                    if (i.PixelHeight == i.PixelWidth * 3) File.Copy(f, Path.Combine(MyOrbs, name + ".png"));
                    else
                    {
                        File.WriteAllBytes(Path.Combine(MyOrbs, name + ".png"), StartOrb.Strip(i, 54));
                        File.WriteAllBytes(Path.Combine(MyOrbs, name + " grande.png"), StartOrb.Strip(i, 108));
                    }
                }
                catch (Exception ex) when (Trouble(ex)) { bad.Add(Path.GetFileName(f)); }
            }
            ShowPage("Botones de inicio");
            if (bad.Count > 0) Tell("Algunos no valen", L.F("No se han podido abrir como imagen:\n{0}", Together(bad)));
        });

        /// <summary>Cambia el dibujo del botón de inicio en StartAllBack. Usa el tamaño más parecido al que ya tenías.</summary>
        void PutOrb(string name)
        {
            string f = OrbFile(name) ?? throw new FileNotFoundException(L.F("No encuentro el botón «{0}».", name)), big = f[..^4] + " grande.png";
            try { if (File.Exists(big) && Ico.Load(File.ReadAllBytes(StartOrb.Now())).PixelWidth > 60) f = big; } catch (Exception ex) when (Trouble(ex)) { }
            StartOrb.Set(f);
        }

        async void ApplyOrb(string name)
        {
            if (!await Do("Poniendo el botón", t => PutOrb(name), null)) return;
            My.NowOrb = name;
            IconsWaiting();
            ShowPage(_page);
            Ask("Botón puesto", L.F("«{0}» se ve al reiniciar el Explorador: la barra desaparece unos segundos y se cierran las carpetas abiertas.", name.Replace("Boton ", "")), "Reiniciar el Explorador", RestartShell, "Luego");
        }

        /// <summary>Lo que puede cambiar un tema en este PC. El botón, solo si StartAllBack se reconoce.</summary>
        static string[] PartNames() => StartOrb.Ready() ? new[] { "Fondo", "Cursores", "Colores", "Iconos", "Widgets", "Botón" } : new[] { "Fondo", "Cursores", "Colores", "Iconos", "Widgets" };

        void ExportOrb(string f)
        {
            var d = new SaveFileDialog { FileName = Path.GetFileName(f), Filter = L.T("Botón de StartAllBack (*.png)|*.png") };
            if (d.ShowDialog(this) == true) Try(() => { if (!string.Equals(d.FileName, f, StringComparison.OrdinalIgnoreCase)) File.Copy(f, d.FileName, true); });
        }

        static List<string> Orbs() => OrbFiles().Select(Path.GetFileNameWithoutExtension).ToList();

        BitmapSource OrbFace(string name)
        {
            if (name == null) return null;
            string key = "orb|" + name;
            if (_thumbs.TryGetValue(key, out var b)) return b;
            string f = OrbFile(name);
            if (f == null) return null;
            if (File.Exists(f[..^4] + " grande.png")) f = f[..^4] + " grande.png";
            try { var i = Ico.Load(File.ReadAllBytes(f)); b = new CroppedBitmap(i, new Int32Rect(0, 0, i.PixelWidth, Math.Min(i.PixelWidth, i.PixelHeight))); } catch (Exception ex) when (Trouble(ex)) { }
            return _thumbs[key] = b;
        }

        // ---------- Barra de tareas ----------

        UIElement BarPage()
        {
            bool sab = Look.HasStartAllBack, off = Look.BarIsOff(), hawk = Look.WindhawkExe() != null;
            var page = With(new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left }, Head("Barra de tareas"), Gap(Muted("Los cambios se ven al momento o al reiniciar el Explorador.", 14), 0, 4, 0, 16));
            if (sab || hawk)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                if (Look.StartAllBackExe() != null) row.Children.Add(Btn("Abrir StartAllBack", () => OpenDoor("StartAllBack"), true));
                if (hawk) row.Children.Add(Btn("Abrir Windhawk", () => OpenDoor("Windhawk"), !sab));
                page.Children.Add(Gap(Card(With(new StackPanel(), Text(sab ? "StartAllBack lleva tu barra" : "Tienes Windhawk", 17, null, true),
                    Gap(Muted(L.T(sab ? off ? "Personal Studio no toca nada de tu barra: ni posición, ni color, ni transparencia. Cámbiala allí." : "Has quitado la protección: los cambios de aquí pueden mezclarse con los suyos." : "Si algún mod suyo cambia la barra, manda él.") + (sab && hawk ? L.T(" Los mods de Windhawk también mandan sobre lo de aquí.") : ""), 13), 0, 4, 0, 0), row, sab ? Gap(SwitchRow("Dejar mi barra tranquila", "Tampoco la cambian los temas ni las paletas", My.LeaveBar, on => { My.LeaveBar = on; Settings.Save(); ShowPage(_page); }) as FrameworkElement, 0, 12, 0, 0) : null)), 0, 0, 0, 16));
            }
            if (off) { page.Children.Add(With(new WrapPanel(), Btn("Barra de tareas de Windows", () => OpenDoor("Barra de tareas")))); return Scroll(page); }
            var list = new StackPanel();
            list.Children.Add(SwitchRow("Ocultar la barra sola", "Sale al acercar el ratón al borde", Look.AutoHide(), on => Quick(() => Look.SetAutoHide(on), "Barra de tareas")));
            foreach (var o in Look.BarOptions.Where(o => !(sab && o.OwnedByStartAllBack))) list.Children.Add(SwitchRow(o.Name, o.Note, Look.Get(o), on => Quick(() => Look.SetBar(o, on), "Barra de tareas")));
            page.Children.Add(Gap(Card(list), 0, 0, 0, 16));
            var now = Look.Now();
            page.Children.Add(Gap(Card(With(new StackPanel(),
                SwitchRow("Transparencia", "La misma para barra, Inicio y menús", now.Glass, on => { now.Glass = on; Quick(() => Look.Apply(now), "Colores"); }),
                SwitchRow("Color de énfasis en la barra", now.DarkBar ? null : "Windows solo lo permite con la barra oscura", now.OnBar, on => { now.OnBar = on; Quick(() => Look.Apply(now), "Colores"); }))), 0, 0, 0, 16));
            page.Children.Add(With(new WrapPanel(), Btn("Barra de tareas de Windows", () => OpenDoor("Barra de tareas")), Btn("Reiniciar el Explorador", () => Ask("¿Reiniciar el Explorador?", "La barra desaparece unos segundos y se cierran las carpetas abiertas. Tus programas siguen abiertos.", "Reiniciar", RestartShell))));
            return Scroll(page);
        }

        /// <summary>Cambios pequeños, sin ventana de espera.</summary>
        void Quick(Action a, string where)
        {
            try { a(); ShowPage(_page); }
            catch (Exception ex) when (Trouble(ex)) { ShowPage(_page); Ask("Windows no lo ha dejado cambiar", L.F("{0}\n\nPuedes hacerlo tú en su ventana.", ex.Message), "Abrir la ventana de Windows", () => OpenDoor(where), "Cerrar"); }
        }

        // ---------- Colores ----------

        UIElement ColorsPage()
        {
            var now = Look.Now();
            var page = With(new StackPanel(), Head("Colores y apariencia"), Gap(Muted("Una paleta cambia a la vez el énfasis, el modo claro u oscuro y la transparencia.", 14), 0, 4, 0, 16));
            WrapPanel Cards(IEnumerable<Look.Paint> some)
            {
            var cards = new WrapPanel();
            foreach (var p in some)
            {
                bool on = Same(p, now);
                var strip = new UniformGrid { Columns = p.Show.Length, Height = 46 };
                for (int i = 0; i < p.Show.Length; i++) strip.Children.Add(new Border { Background = Hex(p.Show[i]), CornerRadius = new CornerRadius(i == 0 ? 10 : 0, i == p.Show.Length - 1 ? 10 : 0, i == p.Show.Length - 1 ? 10 : 0, i == 0 ? 10 : 0) });
                var go = Btn(on ? "✓ Puesta" : "Poner", () => Quick(() => { Look.Apply(p); My.NowTheme = null; }, "Colores"), !on);
                go.Margin = new Thickness(0, 12, 0, 0);
                var c = Card(With(new StackPanel(), strip, Gap(Text(p.Name, 16, null, true), 0, 12, 0, 2), Muted(L.T(p.Dark ? "Oscuro" : "Claro") + L.T(p.Glass ? " · con transparencia" : " · sin transparencia"), 12), go), 16);
                c.Width = 228;
                c.Margin = new Thickness(0, 0, 14, 14);
                if (on) c.BorderBrush = Rainbow();
                cards.Children.Add(c);
            }
            return cards;
            }
            var filed = Themes.Groups.SelectMany(g => g.sets).ToHashSet();
            var mineNow = Look.Palettes.Where(p => Same(p, now)).Take(1).ToList();
            foreach (var (name, some) in new[] { ("Clásicas", Look.Palettes.Where(p => !filed.Contains(p.Name)).ToList()) }.Concat(Themes.Groups.Select(g => (g.name, Look.Palettes.Where(p => g.sets.Contains(p.Name)).ToList()))))
                page.Children.Add(Section("colores:" + name, name, () => Cards(some), some.Count, some.Any(p => mineNow.Contains(p)) ? L.F("· {0} puesta", mineNow[0].Name) : null));
            var dots = new WrapPanel { Margin = new Thickness(0, 10, 0, 4) };
            foreach (var hex in new[] { "#EC8BB8", "#E07BC0", "#B48BD0", "#9C8FD9", "#7CB8F2", "#4FB7C9", "#4FB79C", "#8CB86A", "#E0B24F", "#EE9670", "#E8707E", "#8A8A8A" })
            {
                var dot = new Button { Style = StyleOf("DotButton"), Width = 36, Height = 36, Background = Hex(hex), Margin = new Thickness(0, 0, 10, 8), ToolTip = hex, Content = LineArt.Label(string.Equals(hex, now.Color, StringComparison.OrdinalIgnoreCase) ? "✓" : "") };
                dot.Click += (s, e) => { if (_busy) return; now.Color = hex; Quick(() => Look.Apply(now), "Colores"); };
                dots.Children.Add(dot);
            }
            dots.Children.Add(Btn("Otro…", () => AskName("Escribe el color, por ejemplo #F9A8D4", now.Color, t =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(t, "^#?[0-9A-Fa-f]{6}$")) { Tell("Ese color no lo entiendo", "Son seis cifras o letras, como #F9A8D4."); return; }
                now.Color = "#" + t.TrimStart('#').ToUpperInvariant();
                Quick(() => Look.Apply(now), "Colores");
            })));
            void Row(StackPanel p, string n, string note, bool on, Action<bool> set) => p.Children.Add(SwitchRow(n, note, on, v => { set(v); Quick(() => { Look.Apply(now); My.NowTheme = null; }, "Colores"); }));
            var mine = With(new StackPanel(), Text("A tu gusto", 18, null, true), dots);
            Row(mine, "Programas en oscuro", null, now.Dark, v => now.Dark = v);
            if (Look.BarIsOff()) mine.Children.Add(Gap(Muted("Tu barra, el menú Inicio y la transparencia los lleva StartAllBack: aquí no se tocan.", 12.5), 0, 4, 0, 4));
            else
            {
                Row(mine, "Barra e Inicio en oscuro", null, now.DarkBar, v => now.DarkBar = v);
                Row(mine, "Transparencia", null, now.Glass, v => now.Glass = v);
                Row(mine, "Color en la barra y en Inicio", "Solo con la barra oscura", now.OnBar, v => now.OnBar = v);
            }
            Row(mine, "Color en los bordes de las ventanas", null, now.OnTitles, v => now.OnTitles = v);
            var box = Card(mine);
            box.MaxWidth = 760;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(Gap(box, 0, 4, 0, 14));
            page.Children.Add(With(new WrapPanel(), Btn("Colores de Windows", () => OpenDoor("Colores")), Btn("Temas de Windows", () => OpenDoor("Temas"))));
            return Scroll(page);
        }

        static bool Same(Look.Paint a, Look.Paint b) => string.Equals(a.Color, b.Color, StringComparison.OrdinalIgnoreCase) && a.Dark == b.Dark && (Look.BarIsOff() || (a.DarkBar == b.DarkBar && a.Glass == b.Glass));

        // ---------- Temas completos ----------

        Theme _theme;

        UIElement ThemesPage()
        {
            var all = Themes.All();
            // Se abre con lo que tienes puesto: así «Poner» no cambia nada sin querer.
            _theme ??= (all.FirstOrDefault(t => t.Name == My.NowTheme) ?? Themes.Collections[0]).Copy();
            var page = With(new StackPanel(), Head("Temas completos"), Gap(Muted("Iconos, cursores, fondo, botón y colores de una vez. Pruébalo aquí: Windows no cambia hasta que pulses Poner.", 14), 0, 4, 0, 14));
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { MaxWidth = 400 });
            {
                var shown = Desktop(After(_theme), Big(330), true);
                var kept = PartNames().Where(p => !My.Parts.Contains(p)).ToList();
                var left = With(new StackPanel { Width = Big(330), VerticalAlignment = VerticalAlignment.Top }, shown, Gap(Muted(kept.Count == 0 ? "Así quedaría tu pantalla." : L.F("Así quedaría tu pantalla. Se quedan como ahora: {0}. Márcalos al lado para incluirlos.", string.Join(", ", kept.Select(L.Low))), 12), 4, 8, 0, 0));
                top.Children.Add(Gap(left, 0, 0, 18, 0));
            }
            var mix = new StackPanel();
            if (Roomy) mix.Width = 400;     // en dos columnas nadie le dice cuánto sitio hay: sin esto se corta por la derecha
            void Pick(string label, List<string> names, List<string> show, string now, Action<string> set)
            {
                var g = new Grid { Margin = new Thickness(0, 0, 0, 7) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var l = Text(label, 13, null, true);
                l.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(l);
                var box = Combo(new[] { "No cambiar" }.Concat(show), names.IndexOf(now) + 1, double.NaN, i => { set(i == 0 ? null : names[i - 1]); _theme.Name = "Tu combinación"; _theme.File = null; ShowPage("Temas completos"); });
                Grid.SetColumn(box, 1);
                g.Children.Add(box);
                mix.Children.Add(g);
            }
            var title = Text(_theme.Name, 20, null, true);
            mix.Children.Add(Gap(title, 0, 0, 0, 12));
            var pk = _packs.Select(p => p.Name).ToList();
            var ck = Cursors.Select(p => p.Name).ToList();
            var ok = Orbs();
            var paints = Look.Palettes.Select(p => p.Name).ToList();
            Pick("Iconos", pk, pk, _theme.Icons, v => _theme.Icons = v);
            Pick("Cursores", ck, ck, _theme.Cursors, v => _theme.Cursors = v);
            Pick("Fondo", AllWalls.Select(w => w.Key).ToList(), AllWalls.Select(w => w.Name).ToList(), _theme.Wall, v => _theme.Wall = v);
            Pick("Colores", paints, paints, _theme.Paint?.Name, v => _theme.Paint = v == null ? null : Look.Palettes.First(p => p.Name == v).Copy());
            Pick("Botón", ok, ok.Select(o => o.Replace("Boton ", "")).ToList(), _theme.Orb, v => _theme.Orb = v);
            var looks = WidgetLook.Styles.Select(x => x.Name).ToList();
            Pick("Widgets", looks, looks, _theme.Widgets, v => _theme.Widgets = v);
            mix.Children.Add(Gap(Muted("Al poner un tema, cambiar:", 12.5), 0, 6, 0, 6));
            var parts = new WrapPanel();
            foreach (var part in PartNames())
            {
                var c = Chip(part, My.Parts.Contains(part), () => { if (!My.Parts.Remove(part)) My.Parts.Add(part); Settings.Save(); ShowPage("Temas completos"); });
                c.Height = 28; c.Padding = new Thickness(9, 0, 9, 0); c.Margin = new Thickness(0, 0, 6, 6);
                parts.Children.Add(c);
            }
            mix.Children.Add(parts);
            var main = Btn(_theme.Name is "Tu combinación" or "Al azar" or "Lo que tengo puesto" ? "Poner esta combinación" : L.F("Poner {0}", _theme.Name), () => ApplyTheme(_theme), true);
            main.Height = 46;
            main.Margin = new Thickness(0, 6, 0, 8);
            mix.Children.Add(main);
            var luck = Btn("Al azar", Shuffle, false, "Otra combinación, solo en la vista previa");
            var save = Btn("💾 Guardar", () => AskName("¿Cómo se llama tu tema?", _theme.Name == "Al azar" || _theme.File != null ? "Mi tema" : _theme.Name, n => Try(() => { _theme = Themes.Save(_theme, n); ShowPage("Temas completos"); })), false, "Lo guarda con tus temas");
            var two = With(new UniformGrid { Columns = 2 }, luck, save);
            luck.Margin = new Thickness(0, 0, 4, 0);
            save.Margin = new Thickness(4, 0, 0, 0);
            mix.Children.Add(two);
            Grid.SetColumn(mix, 1);
            top.Children.Add(mix);
            page.Children.Add(top);
            page.Children.Add(Gap(With(new WrapPanel(), Btn("Importar tema…", () => { var d = new OpenFileDialog { Title = L.T("Elige un tema"), Filter = L.T("Temas|*.zip") }; if (d.ShowDialog(this) == true) ImportTheme(d.FileName); }), Btn("Guardar este en un archivo…", () => ExportTheme(_theme)), Btn("Partir de lo que tengo puesto", () => { _theme = Current(); ShowPage("Temas completos"); })), 0, 18, 0, 18));

            void Group(string name, IEnumerable<Theme> themes)
            {
                var list = themes.ToList();
                if (list.Count == 0) return;
                page.Children.Add(Section("temas:" + name, name, () => { var p = new WrapPanel(); foreach (var t in list) p.Children.Add(ThemeCard(t)); return p; }, list.Count));
            }
            StackPanel left0 = page;
            if (Roomy) page = new StackPanel();
            Group("Tus temas", all.Where(t => !t.ReadOnly));
            Group("♥ Favoritos", all.Where(t => t.ReadOnly && My.Likes.Contains("tema:" + t.Name)));
            var sets = Themes.Collections.Select(c => c.Name).ToHashSet();
            var filed = Themes.Groups.SelectMany(g => g.sets).ToHashSet();
            foreach (var (name, names) in Themes.Groups) Group(name, names.Select(n => all.FirstOrDefault(t => t.ReadOnly && t.Name == n)).Where(t => t != null));
            Group("Colecciones", all.Where(t => t.ReadOnly && sets.Contains(t.Name) && !filed.Contains(t.Name)));
            Group("Perfiles", all.Where(t => t.ReadOnly && !sets.Contains(t.Name)));
            return Roomy ? Columns(left0, page) : Scroll(page);
        }

        readonly Dictionary<string, BitmapSource> _cards = new Dictionary<string, BitmapSource>();

        /// <summary>La miniatura de un tema. Se dibuja cuando la app está libre y se guarda, para que la página salga al momento.</summary>
        UIElement Later(Theme t)
        {
            const double w = 226, h = w * 9 / 16;
            string key = System.Text.Json.JsonSerializer.Serialize(t) + (t.Icons == null || t.Cursors == null || t.Wall == null ? DateTime.Now.Ticks.ToString() : "") + Look.BarIsOff();
            var box = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(10), Background = Hex("#1A1A1A") };
            void Show(BitmapSource b) => box.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
            if (_cards.TryGetValue(key, out var done)) { Show(done); return box; }
            bool gone = false;
            box.Unloaded += (s, e) => gone = true;
            box.Loaded += (s, e) =>
            {
                gone = false;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (gone || _cards.ContainsKey(key)) { if (_cards.TryGetValue(key, out var b)) Show(b); return; }
                    var d = Desktop(t, w);
                    d.Measure(new Size(w, h)); d.Arrange(new Rect(0, 0, w, h)); d.UpdateLayout();
                    var r = new RenderTargetBitmap((int)(w * 2), (int)(h * 2), 192, 192, PixelFormats.Pbgra32);
                    r.Render(d); r.Freeze();
                    Show(_cards[key] = r);
                    Sprites.Tidy();
                }), System.Windows.Threading.DispatcherPriority.Background);
            };
            return box;
        }

        UIElement ThemeCard(Theme t)
        {
            bool on = t.Name == My.NowTheme, liked = My.Likes.Contains("tema:" + t.Name);
            var name = Text(t.Name, 14, null, true);
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.MaxWidth = 184;
            name.HorizontalAlignment = HorizontalAlignment.Left;
            var open = new Button { Style = StyleOf("Tile"), Width = 246, Height = 190, Margin = new Thickness(0), ToolTip = L.T("Verlo arriba"), Content = With(new StackPanel(), Later(t), Gap(name, 2, 9, 0, 0), Gap(Muted(on ? "Puesto" : t.Paint?.Name ?? "", 11.5), 2, 1, 0, 0)) };
            if (on || (_theme != null && _theme.Name == t.Name && _theme.File == t.File)) open.BorderBrush = Rainbow();
            open.Click += (s, e) => { if (_busy) return; _theme = t.Copy(); ShowPage("Temas completos"); if (Page.Content is ScrollViewer v) v.Loaded += (o, a) => v.ScrollToTop(); };
            var heart = new Button { Style = StyleOf("FlatButton"), Width = 34, Height = 34, Padding = new Thickness(0), FontSize = 15, Content = LineArt.Label(t.ReadOnly ? liked ? "♥" : "♡" : "✕"), ToolTip = t.ReadOnly ? L.T("Favorito") : L.T("Borrar"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 10, 10) };
            heart.Click += (s, e) =>
            {
                if (_busy) return;
                if (!t.ReadOnly) { Ask(L.F("¿Borrar «{0}»?", t.Name), "Solo se borra la combinación guardada. Los iconos, cursores y fondos se quedan.", "Borrar", () => Try(() => { File.Delete(t.File); ShowPage("Temas completos"); })); return; }
                if (!My.Likes.Remove("tema:" + t.Name)) My.Likes.Add("tema:" + t.Name);
                Settings.Save();
                ShowPage("Temas completos");
            };
            return With(new Grid { Margin = new Thickness(0, 0, 12, 12) }, open, heart);
        }

        /// <summary>Dos columnas para pantallas anchas: la izquierda se queda quieta y la derecha se desplaza.</summary>
        static Grid Columns(UIElement left, UIElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var a = Scroll(left);
            var b = Scroll(right);
            b.Tag = "columna";
            b.Margin = new Thickness(26, 0, 0, 0);
            Grid.SetColumn(b, 1);
            return With(g, a, b);
        }

        Theme Current()
        {
            string icons = null;
            try { icons = Engine.LoadBackup().Applied; } catch (Exception ex) when (Expected(ex)) { }
            // Si has cambiado el fondo desde Windows, ya no es el de la app.
            string wall = My.NowWall;
            try
            {
                var seen = Walls.Showing().all.Select(x => x.file).Where(x => x != null).Select(Path.GetFileNameWithoutExtension).ToList();
                if (wall != null && seen.Count > 0 && !seen.Contains("TranscodedWallpaper") && !seen.Contains(wall.Split('/').Last())) wall = null;
            }
            catch (Exception ex) when (Trouble(ex) || ex is System.Runtime.InteropServices.COMException) { }
            var now = Look.Now();
            now.Name = Look.Palettes.FirstOrDefault(p => Same(p, now))?.Name ?? "Los tuyos";
            return new Theme { Name = "Lo que tengo puesto", Icons = icons, Cursors = My.NowCursors, Wall = wall, Orb = My.NowOrb, Paint = now, Fit = My.WallFit };
        }

        void Shuffle() { _theme = Themes.Random(_packs, Cursors, AllWalls, Orbs(), _theme?.Wall); ShowPage("Temas completos"); }

        void SurpriseMe() { _theme = Themes.Random(_packs, Cursors, AllWalls, Orbs(), My.NowWall); ApplyTheme(_theme, ask: false); }

        void ApplyTheme(Theme t, bool ask = true)
        {
            var pack = _packs.FirstOrDefault(p => p.Name == t.Icons);
            var rar = Engine.HasRar(pack) && Engine.WinRarExe() != null ? pack : null;
            string applied = null;
            try { applied = Engine.LoadBackup().Applied; } catch (Exception ex) when (Expected(ex)) { }
            if (applied == t.Icons || !My.Parts.Contains("Iconos")) pack = null;        // ya están: así no vuelve a pedir permiso
            async void Go()
            {
                _busy = true;
                var tell = Working(L.F("Poniendo {0}", t.Name));
                var cursors = My.Parts.Contains("Cursores") ? Cursors.FirstOrDefault(c => c.Name == t.Cursors) : null;
                var wall = My.Parts.Contains("Fondo") ? AllWalls.FirstOrDefault(w => w.Key == t.Wall) : null;
                bool paint = t.Paint != null && My.Parts.Contains("Colores"), widgets = t.Widgets != null && My.Parts.Contains("Widgets");
                var off = My.Off.ToHashSet();
                var bad = new List<string>();
                Report icons = null;
                await Work(() =>
                {
                    void Step(string name, Action a) { tell(name); try { a(); } catch (Exception ex) when (Trouble(ex)) { bad.Add(L.F("• {0}: {1}", name, ex.Message)); } }
                    if (wall != null) Step("Fondo", () => Walls.Apply(wall, t.Fit));
                    if (cursors != null) Step("Cursores", () => CursorPacks.Apply(cursors, t.CursorSize));
                    if (paint) Step("Colores", () => Look.Apply(t.Paint));
                    if (widgets) Step("Widgets", () => { WidgetStore.Change(f => { string font = f.Look.Font; f.Look = WidgetLook.Of(t.Widgets); f.Look.Font = font; foreach (var i in f.Items) i.Look = null; }); if (WidgetStore.Running()) WidgetStore.Ring(); });
                    if (pack != null) Step("Iconos", () => icons = Engine.Apply(pack, off, tell));
                    else if (My.WinRar && rar != null) Step("WinRAR", () => Engine.PutWinRar(rar));
                    return 0;
                });
                // El tema trae widgets: si estaban apagados se encienden, y si no había ninguno se pone un reloj, como en la vista previa.
                bool lit = false;
                if (widgets) try
                {
                    WidgetStore.Change(f =>
                    {
                        if (f.Items.Count == 0) { var w = WidgetKind.Of("reloj").New(); PlaceFree(w, f.Items); f.Items.Add(w); }
                        lit = !f.On;
                        f.On = true;
                    });
                    WidgetStore.Sync();
                }
                catch (Exception ex) when (Trouble(ex)) { bad.Add("• Widgets: " + ex.Message); }
                _busy = false;
                HideVeil();
                if (icons != null) { IconsWaiting(); _last = icons; bad.AddRange(icons.Lines.Where(l => !l.Ok).Select(l => L.F("• {0}: {1}", l.Name, l.Text)).Distinct()); }
                bool putOrb = false;
                if (t.Orb != null && My.Parts.Contains("Botón") && StartOrb.Ready())
                    try { PutOrb(t.Orb); putOrb = true; IconsWaiting(); } catch (Exception ex) when (Trouble(ex)) { bad.Add("• Botón de Inicio: " + ex.Message); }
                bool newOrb = !putOrb && t.Orb != null && t.Orb != My.NowOrb && Look.StartAllBackExe() != null;
                My.NowTheme = t.Name;
                if (wall != null) My.NowWall = wall.Key;
                if (cursors != null) My.NowCursors = cursors.Name;
                if (t.Orb != null) My.NowOrb = t.Orb;
                Settings.Save();
                ShowPage(_page);
                string text = bad.Count == 0 ? L.T("Ya está puesto.") : L.F("Casi todo está. Esto no se ha podido:\n{0}", Together(bad));
                if (lit) text += L.T("\n\nTus widgets están encendidos. Se apagan en Widgets.");
                if (newOrb) text += L.F("\n\nEl botón de inicio no se ha cambiado: ponlo en «Botón de Inicio», es «{0}».", t.Orb.Replace("Boton ", ""));
                if (icons != null || putOrb) { Ask(t.Name, L.F("{0}\n\nPara verlo todo hay que reiniciar el Explorador: la barra desaparece unos segundos y se cierran las carpetas abiertas.", text), "Reiniciar el Explorador", RestartShell, "Luego"); return; }
                if (bad.Count > 0 || lit) Tell(t.Name, text);
            }
            if (!ask) { Go(); return; }
            Ask(L.F("Poner «{0}»", t.Name), L.F("Se guarda cómo está Windows ahora y puedes volver atrás cuando quieras.{0}", pack == null ? "" : "\n\nPara las carpetas, Windows te pedirá permiso una vez."), "Poner", Go);
        }

        /// <summary>Si varias cosas fallan por lo mismo, se dice una sola vez: «Documentos, Descargas y Música: …».</summary>
        static string Together(List<string> bad)
        {
            var rows = bad.Select(x => x.TrimStart('•', ' ')).Select(x => x.IndexOf(": ") is int i && i > 0 ? (who: L.T(x[..i]), why: L.T(x[(i + 2)..])) : (who: "", why: L.T(x)));
            return string.Join("\n", rows.GroupBy(r => r.why).Take(6).Select(g =>
            {
                var who = g.Select(r => r.who).Where(w => w != "").ToList();
                return "• " + (who.Count == 0 ? "" : (who.Count == 1 ? who[0] : L.F("{0} y {1}", string.Join(", ", who.Take(who.Count - 1)), who[^1])) + ": ") + g.Key;
            }));
        }

        void ExportTheme(Theme t)
        {
            var d = new SaveFileDialog { FileName = t.Name + ".zip", Filter = L.T("Tema de Personal Studio (*.zip)|*.zip") };
            if (d.ShowDialog(this) != true) return;
            var walls = AllWalls; var cursors = Cursors; var packs = _packs;
            Save();
            async void Save() { if (await Do("Guardando el tema", x => Themes.Export(t, packs, cursors, walls, t.Orb != null && OrbFile(t.Orb) is string of ? Path.GetDirectoryName(of) : OrbDir, d.FileName), null)) Tell("Tema guardado", "Lleva dentro los iconos, los cursores, el fondo y el botón. Se abre en otro PC con «Importar tema»."); }
        }

        async void ImportTheme(string file)
        {
            Theme t = null;
            if (!await Do("Importando el tema", x => t = Themes.Import(file, MyOrbs), null)) return;
            _walls = null; _cursors = null; _thumbs.Clear();
            LoadPacks();
            _theme = t;
            ShowPage("Temas completos");
        }

        // ---------- Inicio ----------

        UIElement HomePage()
        {
            // La muestra es siempre lo que hay puesto ahora, aunque lo hayas cambiado por partes.
            var put = Themes.All().FirstOrDefault(t => t.Name == My.NowTheme);
            bool on = put != null;
            var page = With(new StackPanel(), Head("Tu Windows, a tu gusto"), Gap(Muted("Elige un tema entero o cambia cada cosa por separado. Siempre puedes volver atrás.", 14), 0, 4, 0, 16));
            var hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition());
            hero.Children.Add(Desktop(Current(), Big(300), true, true));
            var words = With(new StackPanel { Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 340, HorizontalAlignment = HorizontalAlignment.Left },
                Muted("Así tienes tu Windows ahora", 13), Gap(Text(on ? put.Name : NowName(), 24, null, true), 0, 4, 0, 16));
            foreach (var b in new[] { Btn("Cambiar de tema", () => ShowPage("Temas completos"), true), Btn("Tema al azar", SurpriseMe, false, "Cambia toda la estética con un clic"), Btn("💾 Guardar lo que tengo", () => AskName("¿Cómo se llama tu tema?", "Mi escritorio", n => Try(() => { _theme = Themes.Save(Current(), n); ShowPage("Temas completos"); })), false, "Lo guarda con tus temas"), Btn("Volver a lo de Windows", () => ShowPage("Copias y restauración")) })
            {
                b.Height = 44;
                b.Margin = new Thickness(0, 0, 0, 9);
                words.Children.Add(b);
            }
            Grid.SetColumn(words, 1);
            hero.Children.Add(words);
            page.Children.Add(Gap(Card(hero, 18), 0, 0, 0, 18));
            StackPanel left0 = page;
            if (Roomy) page = new StackPanel();
            page.Children.Add(Gap(Text("Fondos relajantes", 18, null, true), 0, 0, 0, 10));
            var strip = new WrapPanel();
            foreach (var w in AllWalls.Where(w => w.Collection == "PinkTara Relax").Take(5))
            {
                var b = new Button { Style = StyleOf("Tile"), Width = Roomy ? 296 : 196, Height = Roomy ? 180 : 124, Content = Rounded(Thumb(w), Roomy ? 278 : 178, Roomy ? 160 : 104, 10), ToolTip = w.Name };
                b.Click += (s, e) => { if (_busy) return; _wallSet = w.Collection; _wall = w.Key; ShowPage("Fondos de pantalla"); };
                strip.Children.Add(b);
            }
            page.Children.Add(strip);
            page.Children.Add(Gap(Text("Ventanas de Windows a un clic", 18, null, true), 0, 12, 0, 10));
            page.Children.Add(Doors(Look.Doors().Where(d => d.Name is "Cursores" or "Fondos" or "Colores" or "Temas" or "Pantalla de bloqueo" or "StartAllBack" or "Windhawk" or "Iconos del escritorio")));
            return Roomy ? Columns(left0, page) : Scroll(page);
        }

        // ---------- Copias ----------

        UIElement BackupPage()
        {
            var page = With(new StackPanel { MaxWidth = 780, HorizontalAlignment = HorizontalAlignment.Left }, Head("Copias y restauración"), Gap(Muted("Dos formas de volver: a como lo tenías tú antes de usar la app, o a como viene Windows de fábrica.", 14), 0, 4, 0, 16), Gap(Text("Como lo tenías antes", 18, null, true), 0, 0, 0, 10));
            var b = Look.Load();
            var icons = Engine.LoadBackup();
            bool anyIcons = icons.Values.Count + icons.Files.Count > 0;
            var list = new StackPanel();
            void Part(string name, string note, bool changed, Action back)
            {
                var g = new Grid { Margin = new Thickness(0, 8, 0, 8) };
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, Text(name, 15, null, true), Muted(changed ? note : "Sin cambios de la app", 12.5)));
                var u = Btn("Volver", back);
                u.IsEnabled = changed;
                u.Margin = new Thickness(0);
                Grid.SetColumn(u, 1);
                g.Children.Add(u);
                list.Children.Add(g);
            }
            async void One(string part) { if (await Do(L.F("Devolviendo {0}", L.Low(part)), t => Look.Restore(part), part == Look.Wall ? "Fondos" : part == Look.Bar ? "Barra de tareas" : part)) { Forget(part); ShowPage(_page); } }
            Part("Iconos", icons.Applied ?? "Cambiados", anyIcons, RestoreIcons);
            Part("Cursores", My.NowCursors ?? "Cambiados", Look.Has(b, Look.Cursors), () => One(Look.Cursors));
            Part("Fondo de pantalla", My.NowWall?.Split('/').Last() ?? "Cambiado", Look.Has(b, Look.Wall), () => One(Look.Wall));
            Part("Colores", "Cambiados con la app", Look.Has(b, Look.Colors), () => One(Look.Colors));
            Part("Barra de tareas", "Cambiada con la app", Look.Has(b, Look.Bar), () => One(Look.Bar));
            if (Look.HasStartAllBack) Part("Botón de Inicio", My.NowOrb?.Replace("Boton ", "") ?? "Cambiado", Look.Has(b, Look.Orb), () => One(Look.Orb));
            page.Children.Add(Gap(Card(list), 0, 0, 0, 16));
            bool any = anyIcons || new[] { Look.Cursors, Look.Wall, Look.Colors, Look.Bar, Look.Orb }.Any(p => Look.Has(b, p));
            var all = Btn("Devolver todo a como estaba", () => Ask("¿Volver a lo de Windows?", "Iconos, cursores, fondo, colores y barra vuelven a como estaban antes de usar la app. Tus packs, fondos y temas no se borran.", "Restaurar todo", RestoreAll), true);
            all.IsEnabled = any;
            page.Children.Add(With(new WrapPanel(), all, Btn("Ver la carpeta de copias", () => OpenMine(Engine.Home))));
            var plain = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Plain(string label, string ask, Action job, string where, string forget)
            {
                var u = Btn(label, () => Ask("¿Volver a eso?", ask, label, async () => { if (await Do("Volviendo a lo de fábrica", t => job(), where)) { if (forget != null) Forget(forget); else { My.NowTheme = null; IconsWaiting(); } ShowPage(_page); } }));
                u.Margin = new Thickness(0, 0, 10, 10);
                plain.Children.Add(u);
            }
            Plain("Fondo de Windows", "Pone el fondo azul que trae Windows 11.", Walls.Factory, "Fondos", Look.Wall);
            Plain("Cursor de Windows", "Pone la flecha blanca de siempre, a tamaño normal.", CursorPacks.Factory, "Cursores", Look.Cursors);
            Plain("Iconos de Windows", "Quita todos los iconos de la app y vuelven los amarillos de siempre.", () => Engine.Factory(), null, null);
            Plain("Colores de Windows", L.F("Azul y modo claro, como recién instalado.{0}", Look.BarIsOff() ? " Tu barra no se toca." : ""), () => Look.Apply(Look.Windows11), "Colores", Look.Colors);
            var every = Btn("Todo de fábrica", () => Ask("¿Dejar Windows como recién instalado?", L.F("Fondo, cursor, iconos y colores de Windows.{0} Tus packs, fondos y temas no se borran.", Look.HasStartAllBack ? " StartAllBack y tu barra no se tocan." : ""), "Todo de fábrica", FactoryAll), true);
            every.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(Gap(Text("Como recién instalado", 18, null, true), 0, 24, 0, 10));
            page.Children.Add(Card(With(new StackPanel(), Muted("Si un día te cansas: el fondo, el cursor, los iconos y los colores que trae Windows de fábrica. Tus packs, fondos y temas se quedan guardados aquí.", 13), plain, every)));
            page.Children.Add(Gap(Muted("El botón de Windows de siempre se elige en StartAllBack, porque el botón lo pone él."), 0, 14, 0, 0));
            return Scroll(page);
        }

        async void FactoryAll()
        {
            var bad = new List<string>();
            await Do("Volviendo a lo de fábrica", tell =>
            {
                foreach (var (name, job) in new (string, Action)[] { ("Fondo", Walls.Factory), ("Cursor", CursorPacks.Factory), ("Colores", () => Look.Apply(Look.Windows11)), ("Iconos", () => bad.AddRange(Engine.Factory().Lines.Where(l => !l.Ok).Select(l => L.F("• {0}: {1}", l.Name, l.Text)))) })
                {
                    tell(name);
                    try { job(); } catch (Exception ex) when (Trouble(ex)) { bad.Add(L.F("• {0}: {1}", name, ex.Message)); }
                }
            }, null);
            Forget(Look.Cursors);
            Forget(Look.Wall);
            IconsWaiting();
            ShowPage(_page);
            Tell(bad.Count == 0 ? "Windows como recién instalado" : "Casi todo", bad.Count == 0 ? "Para ver los iconos de siempre, usa el botón de abajo." : Together(bad));
        }

        void Forget(string part)
        {
            if (part == Look.Cursors) My.NowCursors = null;
            if (part == Look.Wall) My.NowWall = null;
            if (part == Look.Orb) { My.NowOrb = null; IconsWaiting(); }
            My.NowTheme = null;
            Settings.Save();
        }

        async void RestoreAll()
        {
            var bad = new List<string>();
            Report r = null;
            await Do("Devolviendo todo", tell =>
            {
                foreach (var p in new[] { Look.Wall, Look.Cursors, Look.Colors, Look.Bar, Look.Orb })
                {
                    tell(p);
                    try { if (Look.Has(Look.Load(), p)) Look.Restore(p); } catch (Exception ex) when (Trouble(ex)) { bad.Add(L.F("• {0}: {1}", p, ex.Message)); }
                }
                tell("Iconos");
                var b = Engine.LoadBackup();
                if (b.Values.Count + b.Files.Count > 0) r = Engine.Restore();
            }, null);
            Forget(Look.Cursors);
            Forget(Look.Wall);
            ShowPage(_page);
            if (r != null) IconsWaiting();
            ShowNow();
            if (r != null) bad.AddRange(r.Lines.Where(l => !l.Ok).Select(l => L.F("• {0}: {1}", l.Name, l.Text)));
            string text = bad.Count == 0 ? L.T("Está como antes de usar la app.") : L.F("Esto no se ha podido devolver; sigue apuntado para intentarlo otra vez:\n{0}", Together(bad));
            if (r != null) Ask("Hecho", L.F("{0}\n\nPara ver los iconos de siempre hay que reiniciar el Explorador.", text), "Reiniciar el Explorador", RestartShell, "Luego");
            else Tell("Hecho", text);
        }
    }
}
