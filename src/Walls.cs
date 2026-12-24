using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace IconStudio
{
    public sealed class Wall
    {
        public string Name, Collection;
        public bool ReadOnly;
        /// <summary>El mismo dibujo en varios tamaños (ancho, alto, archivo). Los tuyos solo tienen uno.</summary>
        public List<(int w, int h, string file)> Files = new List<(int, int, string)>();
        public string Key => Collection + "/" + Name;
        public string Small => Files.OrderBy(f => f.w * (long)f.h).First().file;

        /// <summary>El que mejor encaja en una pantalla: primero la forma y después el tamaño.</summary>
        public string For(int w, int h)
        {
            if (Files.Count == 1 || w <= 0 || h <= 0) return Files.OrderByDescending(f => (long)f.w * f.h).First().file;
            double shape = Math.Log((double)w / h);
            return Files.OrderBy(f => Math.Round(Math.Abs(Math.Log((double)f.w / f.h) - shape), 2)).ThenBy(f => f.w >= w ? f.w - w : 100000 + w - f.w).First().file;
        }
    }

    public sealed class Screen { public string Id, Name; public int X, Y, W, H; }

    public sealed class WallBackup
    {
        public int Position { get; set; }
        public int Kind { get; set; }               // 0 imagen, 1 color, 2 pase de fotos, 3 lo que elige Windows
        public string Folder { get; set; }          // la del pase de fotos
        public int Options { get; set; }
        public int Every { get; set; }
        public uint Color { get; set; }
        public Dictionary<string, string> Screens { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, string> Copies { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>Fondos de pantalla con la función oficial de Windows (IDesktopWallpaper).</summary>
    public static class Walls
    {
        public static readonly string[] Fits = { "Rellenar", "Ajustar", "Estirar", "Centrar", "Mosaico", "Todas las pantallas" };
        static readonly int[] FitCodes = { 4, 3, 2, 0, 1, 5 };
        public static readonly string[] Types = { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tif", ".tiff", ".gif" };

        static string BuiltIn => Path.Combine(AppContext.BaseDirectory, "Fondos");
        public static string Mine => Path.Combine(Path.GetDirectoryName(Packs.Mine), "Mis fondos");
        static string SlideFolder => Path.Combine(Engine.Home, "Pase de fondos");

        public static List<Wall> All()
        {
            var list = new List<Wall>();
            foreach (var root in new[] { BuiltIn, Mine }.Where(Directory.Exists))
                foreach (var set in Directory.GetDirectories(root).OrderBy(d => Path.GetFileName(d) switch { "PinkTara Relax" => 0, "PinkTara 3D" => 1, _ => 2 }).ThenBy(d => d))
                    foreach (var size in Directory.GetDirectories(set))
                    {
                        var wh = Path.GetFileName(size).Split('x');
                        if (wh.Length != 2 || !int.TryParse(wh[0], out int w) || !int.TryParse(wh[1], out int h)) continue;
                        foreach (var f in Directory.GetFiles(size, "*.jpg").OrderBy(f => f))
                        {
                            string name = Path.GetFileNameWithoutExtension(f), c = Path.GetFileName(set);
                            var wall = list.FirstOrDefault(x => x.Name == name && x.Collection == c);
                            if (wall == null) list.Add(wall = new Wall { Name = name, Collection = c, ReadOnly = root == BuiltIn });
                            wall.Files.Add((w, h, f));
                        }
                    }
            if (Directory.Exists(Mine))
                foreach (var f in Directory.GetFiles(Mine).Where(f => Types.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderByDescending(File.GetCreationTimeUtc))
                    list.Add(new Wall { Name = Path.GetFileNameWithoutExtension(f), Collection = "Mis fondos", Files = { (1, 1, f) } });
            return list;
        }

        public static BitmapSource Picture(string file, int width)
        {
            using var s = File.OpenRead(file);
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            b.StreamSource = s;
            if (width > 0) b.DecodePixelWidth = width;
            b.EndInit();
            b.Freeze();
            return b;
        }

        static bool Broken(Exception ex) => Engine.IsError(ex) || ex is FileFormatException || ex is InvalidOperationException || ex is OverflowException || ex is InvalidDataException;

        /// <summary>Copia imágenes a «Mis fondos». Devuelve cuántas han entrado y cuáles no.</summary>
        public static (int ok, List<string> bad) Import(string[] paths, Action<string> tell = null)
        {
            Directory.CreateDirectory(Mine);
            int ok = 0;
            var bad = new List<string>();
            var files = paths.SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 }).Where(f => Types.Contains(Path.GetExtension(f).ToLowerInvariant())) : new[] { p }).Take(1000).ToList();
            foreach (var f in files)
            {
                string name = Path.GetFileName(f);
                tell?.Invoke(name);
                try
                {
                    if (!Types.Contains(Path.GetExtension(f).ToLowerInvariant())) throw new InvalidDataException("no es una imagen");
                    Picture(f, 64);     // si no se puede abrir aquí, tampoco serviría de fondo
                    string stem = Path.GetFileNameWithoutExtension(f), to = Path.Combine(Mine, name);
                    for (int n = 2; File.Exists(to) && new FileInfo(to).Length != new FileInfo(f).Length; n++) to = Path.Combine(Mine, stem + " " + n + Path.GetExtension(f));
                    if (!File.Exists(to)) File.Copy(f, to);
                    ok++;
                }
                catch (Exception ex) when (Broken(ex)) { bad.Add(name); }
            }
            return (ok, bad);
        }

        // ---------- Windows ----------

        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }

        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
            uint GetMonitorDevicePathCount();
            [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Rect rect);
            void SetBackgroundColor(uint color);
            uint GetBackgroundColor();
            void SetPosition(int position);
            int GetPosition();
            void SetSlideshow([MarshalAs(UnmanagedType.IUnknown)] object items);
            [PreserveSig] int GetSlideshow(out IShellItemArray items);
            void SetSlideshowOptions(int options, uint tick);
            [PreserveSig] int GetSlideshowOptions(out int options, out uint tick);
            [PreserveSig] int AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string monitor, int direction);
            [PreserveSig] int GetStatus(out int state);
            void Enable([MarshalAs(UnmanagedType.Bool)] bool on);
        }

        [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemArray { void a(); void b(); void c(); void d(); uint GetCount(); IShellItem GetItemAt(uint i); }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem { void a(); void b(); [return: MarshalAs(UnmanagedType.LPWStr)] string GetDisplayName(uint form); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr context, [In] ref Guid id, out IShellItem item);
        [DllImport("shell32.dll", PreserveSig = false)] static extern void SHCreateShellItemArrayFromShellItem(IShellItem item, [In] ref Guid id, out IShellItemArray items);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint a, string b, uint flags);

        static T Desk<T>(Func<IDesktopWallpaper, T> job)
        {
            object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
            try { return job((IDesktopWallpaper)o); } finally { Marshal.ReleaseComObject(o); }
        }

        static bool NoCom(Exception ex) => ex is COMException || ex is InvalidCastException || ex is NotImplementedException;

        public static List<Screen> Screens()
        {
            try
            {
                return Desk(d =>
                {
                    var list = new List<Screen>();
                    uint n = d.GetMonitorDevicePathCount();
                    for (uint i = 0; i < n; i++)
                    {
                        string id = d.GetMonitorDevicePathAt(i);
                        if (d.GetMonitorRECT(id, out var r) == 0 && r.R > r.L) list.Add(new Screen { Id = id, X = r.L, Y = r.T, W = r.R - r.L, H = r.B - r.T });
                    }
                    list = list.OrderBy(s => s.X).ThenBy(s => s.Y).ToList();
                    for (int i = 0; i < list.Count; i++) list[i].Name = L.F("Pantalla {0} · {1} × {2}", i + 1, list[i].W, list[i].H);
                    return list;
                });
            }
            catch (Exception ex) when (NoCom(ex))
            {
                int w = (int)System.Windows.SystemParameters.PrimaryScreenWidth, h = (int)System.Windows.SystemParameters.PrimaryScreenHeight;
                return new List<Screen> { new Screen { W = w, H = h, Name = L.F("Pantalla · {0} × {1}", w, h) } };
            }
        }

        static void Remember(LookBackup b)
        {
            if (b.Wall != null) return;
            var w = new WallBackup();
            using (var root = Engine.Root("HKCU"))
            {
                using var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers");
                w.Kind = k?.GetValue("BackgroundType") is int i ? i : 0;
                using var desk = root.OpenSubKey(@"Control Panel\Desktop");
                w.Screens[""] = desk?.GetValue("WallPaper") as string ?? "";
                w.Position = 4;
            }
            try
            {
                Desk(d =>
                {
                    w.Position = d.GetPosition();
                    w.Color = d.GetBackgroundColor();
                    uint n = d.GetMonitorDevicePathCount();
                    for (uint i = 0; i < n; i++) { string id = d.GetMonitorDevicePathAt(i); if (d.GetMonitorRECT(id, out _) == 0) w.Screens[id] = d.GetWallpaper(id) ?? ""; }
                    if (d.GetStatus(out int state) == 0 && (state & 2) != 0 && d.GetSlideshow(out var items) == 0 && items != null)
                    {
                        w.Kind = 2;
                        string first = items.GetCount() > 0 ? items.GetItemAt(0).GetDisplayName(0x80058000) : null;
                        w.Folder = first == null ? null : Directory.Exists(first) ? first : Path.GetDirectoryName(first);
                        if (d.GetSlideshowOptions(out int o, out uint t) == 0) { w.Options = o; w.Every = (int)t; }
                    }
                    return 0;
                });
            }
            catch (Exception ex) when (NoCom(ex)) { }
            // Una copia de la imagen, por si Windows o la persona la borra después.
            string keep = Path.Combine(Engine.Home, "Fondo original");
            Directory.CreateDirectory(keep);
            foreach (var (id, file) in w.Screens.ToList())
            {
                string from = File.Exists(file) ? file : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
                if (file.Length == 0 || !File.Exists(from)) continue;
                string ext = Path.GetExtension(file), to = Path.Combine(keep, "fondo" + w.Copies.Count + (ext.Length is > 1 and < 6 ? ext : ".jpg"));
                try { File.Copy(from, to, true); w.Copies[id] = to; } catch (Exception ex) when (Packs.IsFileError(ex)) { }
            }
            b.Wall = w;
            Look.Save(b);
        }

        /// <summary>Pone un fondo. screen = null: en todas, cada una con el tamaño que le va.</summary>
        public static void Apply(Wall wall, int fit, Screen screen = null)
        {
            Remember(Look.Load());
            int code = FitCodes[Math.Clamp(fit, 0, FitCodes.Length - 1)];
            var all = Screens();
            try
            {
                Desk(d =>
                {
                    d.SetPosition(code);
                    if (code == 5)
                    {
                        int l = all.Min(s => s.X), t = all.Min(s => s.Y);
                        d.SetWallpaper(null, wall.For(all.Max(s => s.X + s.W) - l, all.Max(s => s.Y + s.H) - t));
                    }
                    else foreach (var s in screen == null ? all : all.Where(x => x.Id == screen.Id)) d.SetWallpaper(s.Id, wall.For(s.W, s.H));
                    return 0;
                });
            }
            catch (Exception ex) when (NoCom(ex)) { Simple(wall.For(all[0].W, all[0].H), code); }
        }

        /// <summary>El fondo que se ve ahora en cada pantalla, para que el cristal de los widgets lo desenfoque.</summary>
        public static (List<(Screen screen, string file)> all, int position) Showing()
        {
            var list = new List<(Screen, string)>();
            int pos = 4;
            var screens = Screens();
            try { Desk(d => { pos = d.GetPosition(); foreach (var s in screens) list.Add((s, d.GetWallpaper(s.Id))); return 0; }); }
            catch (Exception ex) when (NoCom(ex)) { using var root = Engine.Root("HKCU"); using var k = root.OpenSubKey(@"Control Panel\Desktop"); foreach (var s in screens) list.Add((s, k?.GetValue("WallPaper") as string)); }
            string cached = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return (list.Select(x => (x.Item1, File.Exists(x.Item2) ? x.Item2 : File.Exists(cached) ? cached : null)).ToList(), pos);
        }

        /// <summary>El fondo azul con el que viene Windows 11 (el oscuro si usas los programas en oscuro).</summary>
        public static string FactoryFile()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows");
            var names = Look.Now().Dark ? new[] { "img19.jpg", "img0.jpg" } : new[] { "img0.jpg", "img19.jpg" };
            return names.Select(n => Path.Combine(dir, n)).FirstOrDefault(File.Exists);
        }

        public static void Factory()
        {
            string f = FactoryFile() ?? throw new FileNotFoundException("No encuentro el fondo de Windows en su carpeta. Puedes elegirlo en la ventana de fondos.");
            Apply(new Wall { Name = "Windows", Collection = "Windows", Files = { (1, 1, f) } }, 0);
        }

        static void Simple(string file, int code)
        {
            using (var root = Engine.Root("HKCU"))
            using (var k = root.CreateSubKey(@"Control Panel\Desktop"))
            {
                k.SetValue("WallpaperStyle", code switch { 4 => "10", 3 => "6", 2 => "2", 5 => "22", _ => "0" });
                k.SetValue("TileWallpaper", code == 1 ? "1" : "0");
            }
            SystemParametersInfo(20, 0, file, 3);
        }

        static void Slides(string folder, int options, int every) => Desk(d =>
        {
            var item = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            var array = new Guid("B63EA76D-1F85-456F-A19C-48159EFA858B");
            SHCreateItemFromParsingName(folder, IntPtr.Zero, ref item, out var one);
            SHCreateShellItemArrayFromShellItem(one, ref array, out var many);
            d.SetSlideshow(many);
            d.SetSlideshowOptions(options, (uint)every);
            return 0;
        });

        /// <summary>Pase de fondos de Windows: lo lleva el propio Windows, esta app no se queda abierta.</summary>
        public static void SlideShow(List<Wall> walls, int minutes, bool shuffle)
        {
            Remember(Look.Load());
            var big = Screens().OrderByDescending(s => s.W * (long)s.H).First();
            Directory.CreateDirectory(SlideFolder);
            foreach (var old in Directory.GetFiles(SlideFolder)) File.Delete(old);
            int n = 0;
            foreach (var w in walls) { string f = w.For(big.W, big.H); File.Copy(f, Path.Combine(SlideFolder, (++n).ToString("000") + " " + w.Name + Path.GetExtension(f)), true); }
            Slides(SlideFolder, shuffle ? 1 : 0, minutes * 60000);
            Desk(d => { d.SetPosition(4); return 0; });
        }

        public static void PutBack(WallBackup w)
        {
            string Real(string id) { string f = w.Screens[id]; return File.Exists(f) && !f.Contains("TranscodedWallpaper") ? f : w.Copies.TryGetValue(id, out var c) && File.Exists(c) ? c : f.Length == 0 ? "" : f; }
            try
            {
                if (w.Kind == 2 && w.Folder != null && Directory.Exists(w.Folder)) { Slides(w.Folder, w.Options, Math.Max(w.Every, 60000)); Desk(d => { d.SetPosition(w.Position); return 0; }); return; }
                Desk(d =>
                {
                    d.SetPosition(w.Position);
                    d.SetBackgroundColor(w.Color);
                    var here = new HashSet<string>();
                    uint n = d.GetMonitorDevicePathCount();
                    for (uint i = 0; i < n; i++) here.Add(d.GetMonitorDevicePathAt(i));
                    foreach (var id in w.Screens.Keys.Where(k => k.Length > 0 && here.Contains(k))) { string f = Real(id); if (f.Length > 0) d.SetWallpaper(id, f); }
                    if (w.Kind == 1 || w.Screens.Values.All(v => v.Length == 0)) d.Enable(false);
                    return 0;
                });
            }
            catch (Exception ex) when (NoCom(ex)) { Simple(Real(""), w.Position); }
        }
    }
}
