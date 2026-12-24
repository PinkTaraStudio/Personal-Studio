using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media;
using Microsoft.Win32;

namespace IconStudio
{
    /// <summary>Cómo estaban cursores, fondo, colores y barra antes de que la app los tocara. Cada parte se devuelve por separado.</summary>
    public sealed class LookBackup
    {
        public Dictionary<string, List<SavedValue>> Parts { get; set; } = new Dictionary<string, List<SavedValue>>();
        public WallBackup Wall { get; set; }
        public int? AutoHide { get; set; }
    }

    public static class Look
    {
        public const string Cursors = "Cursores", Wall = "Fondo", Colors = "Colores", Bar = "Barra", Orb = "Botón de Inicio";
        static string BackupPath => Path.Combine(Engine.Home, "copia-apariencia.json");

        public static LookBackup Load()
        {
            if (!File.Exists(BackupPath)) return new LookBackup();
            return JsonSerializer.Deserialize<LookBackup>(File.ReadAllText(BackupPath)) ?? throw new InvalidDataException(L.F("La copia de la apariencia original está estropeada: {0}", BackupPath));
        }

        public static void Save(LookBackup b)
        {
            Directory.CreateDirectory(Engine.Home);
            if (b.Parts.Values.All(p => p.Count == 0) && b.Wall == null && b.AutoHide == null) { if (File.Exists(BackupPath)) File.Delete(BackupPath); return; }
            string temp = BackupPath + ".nuevo";
            File.WriteAllText(temp, JsonSerializer.Serialize(b, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, BackupPath, true);
        }

        public static bool Has(LookBackup b, string part) => (b.Parts.TryGetValue(part, out var l) && l.Count > 0) || (part == Wall && b.Wall != null) || (part == Bar && b.AutoHide != null);

        /// <summary>Apunta cómo estaba (solo la primera vez) y después escribe. Siempre en el usuario actual.</summary>
        public static void Set(LookBackup b, string part, string path, string name, object value, RegistryValueKind kind)
        {
            if (!b.Parts.TryGetValue(part, out var list)) b.Parts[part] = list = new List<SavedValue>();
            using var root = Engine.Root("HKCU");
            if (!list.Any(v => string.Equals(v.Path, path, StringComparison.OrdinalIgnoreCase) && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                var saved = new SavedValue { Hive = "HKCU", Path = path, Name = name };
                using (var key = root.OpenSubKey(path))
                {
                    object data = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (data != null)
                    {
                        var was = key.GetValueKind(name);
                        saved.Existed = true;
                        saved.Kind = was.ToString();
                        saved.Data = Engine.Pack(data, was);
                    }
                }
                list.Add(saved);
                Save(b);
            }
            using var to = root.CreateSubKey(path) ?? throw new UnauthorizedAccessException("Windows no deja escribir ahí");
            to.SetValue(name, value, kind);
        }

        static void PutBack(LookBackup b, string part)
        {
            if (!b.Parts.TryGetValue(part, out var list)) return;
            using var root = Engine.Root("HKCU");
            foreach (var v in list.ToList())
            {
                if (v.Existed)
                {
                    using var key = root.CreateSubKey(v.Path);
                    var kind = Enum.Parse<RegistryValueKind>(v.Kind);
                    key.SetValue(v.Name, Engine.Unpack(v.Data, kind), kind);
                }
                else using (var key = root.OpenSubKey(v.Path, true)) key?.DeleteValue(v.Name, false);
                list.Remove(v);
            }
            b.Parts.Remove(part);
        }

        /// <summary>Devuelve una parte a como estaba. Si algo falla, lo que falta sigue apuntado.</summary>
        /// <summary>Un solo valor, apuntando antes el que había.</summary>
        public static void SetOne(string part, string path, string name, object value, RegistryValueKind kind) { var b = Load(); Set(b, part, path, name, value, kind); }

        public static void Restore(string part)
        {
            var b = Load();
            try
            {
                if (part == Wall && b.Wall != null) { Walls.PutBack(b.Wall); b.Wall = null; }
                if (part == Bar && b.AutoHide is int hide) { SetAutoHideNow(hide == 1); b.AutoHide = null; }
                PutBack(b, part);
            }
            finally { Save(b); }
            if (part == Cursors) CursorPacks.Reload(null);
            if (part == Colors) Tell("ImmersiveColorSet");
            if (part == Bar) Tell("TraySettings");
        }

        static int ReadInt(string path, string name, int usual)
        {
            using var root = Engine.Root("HKCU");
            using var k = root.OpenSubKey(path);
            return k?.GetValue(name) is int i ? i : usual;
        }

        // ---------- Colores ----------

        const string Personal = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", Dwm = @"Software\Microsoft\Windows\DWM", Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";

        public sealed class Paint
        {
            public string Name { get; set; }
            public string Color { get; set; }       // color de énfasis, #RRGGBB
            public bool Dark { get; set; }          // ventanas y programas
            public bool DarkBar { get; set; }       // barra y menú Inicio
            public bool Glass { get; set; }         // transparencia
            public bool OnBar { get; set; }         // énfasis en la barra
            public bool OnTitles { get; set; }      // énfasis en las ventanas
            public string[] Show { get; set; }      // solo para enseñar la paleta
            public Paint Copy() => (Paint)MemberwiseClone();
        }

        public static readonly Paint[] Palettes =
        {
            new Paint { Name = "Kawaii Rainbow", Color = "#E07BC0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#FDA4CF", "#C4A7FF", "#8FD3FF", "#98F0C4", "#FFE08A" } },
            new Paint { Name = "Rosa pastel", Color = "#EC8BB8", Dark = false, DarkBar = false, Glass = true, OnTitles = true, Show = new[] { "#FFE3F0", "#FFC2DD", "#F9A8D4", "#EC8BB8", "#D96BA0" } },
            new Paint { Name = "Zen Pastel", Color = "#9C8FD9", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#1B1730", "#6F64B0", "#9C8FD9", "#E7A9CF", "#FFD9A8" } },
            new Paint { Name = "Black & White", Color = "#8A8A8A", Dark = true, DarkBar = true, Glass = false, Show = new[] { "#000000", "#2B2B2B", "#8A8A8A", "#D6D6D6", "#FFFFFF" } },
            new Paint { Name = "HiperCristal", Color = "#7CB8F2", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#0D1626", "#4B7BB5", "#7CB8F2", "#B9E3FF", "#E9F7FF" } },
            new Paint { Name = "Gaming Neon", Color = "#B13CFF", Dark = true, DarkBar = true, Glass = true, OnBar = false, OnTitles = true, Show = new[] { "#07060D", "#B13CFF", "#FF2FA0", "#22D3FF", "#5BFF9C" } },
            new Paint { Name = "Minimal Light", Color = "#7FA9C9", Dark = false, DarkBar = false, Glass = false, Show = new[] { "#FFFFFF", "#F2F4F7", "#DDE5EC", "#A9C4D9", "#7FA9C9" } },
            new Paint { Name = "Red Flame", Color = "#C8303A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#1C0305", "#C4101C", "#FF4A3D", "#2A2023", "#FFB02E" } },
            new Paint { Name = "Orange Sunset", Color = "#E07A3A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#2E0F05", "#F2661B", "#FFA14A", "#E0457B", "#FFD23F" } },
            new Paint { Name = "Ocean Blue", Color = "#3A8FD9", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#03112B", "#0F5FC0", "#45B4F5", "#5A7BFF", "#7FF0E6" } },
            new Paint { Name = "Jade Green", Color = "#3FA878", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#04200F", "#13905A", "#55CF92", "#7FBF4D", "#F2D36B" } },
            new Paint { Name = "Galaxy Dream", Color = "#8F6CE0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#0F0430", "#6A35D9", "#A884FF", "#FF8FD8", "#FFD86B" } },
            new Paint { Name = "Rose Floral", Color = "#C4607C", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#28060F", "#A83255", "#E0869C", "#8FA97A", "#E9B872" } },
            new Paint { Name = "Pastel Rainbow", Color = "#B79AE8", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#4A3F73", "#FF9FCB", "#C9B5FF", "#B9A4FF", "#FFE58F" } },
            new Paint { Name = "Cyberpunk Neon", Color = "#D8269F", Dark = true, DarkBar = true, Glass = true, OnTitles = true, Show = new[] { "#07040F", "#FF2BD0", "#7A4BFF", "#19C8FF", "#2AFFD5" } },
            new Paint { Name = "Ruby Noir", Color = "#C8283A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#0D0B0F", "#1F1C22", "#D8202C", "#FFB3B0", "#FFFFFF" } },
            new Paint { Name = "Sapphire Noir", Color = "#2F74D8", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#060A14", "#14203C", "#2F7BE8", "#CFE4FF", "#8FE0FF" } },
            new Paint { Name = "Emerald Noir", Color = "#2F9A5A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#06100A", "#12261B", "#2FAE62", "#C9F5CF", "#FFE08A" } },
            new Paint { Name = "Sky Noir", Color = "#3F9FCC", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#070D12", "#16252F", "#6FD0FA", "#DFF5FF", "#FFE9A0" } },
            new Paint { Name = "Honey Bee", Color = "#C98A14", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#120C04", "#241A0C", "#F7B020", "#FFE9B0", "#FFD23F" } },
            new Paint { Name = "Pastel Pink", Color = "#E07FAB", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#5A2A45", "#F08FBB", "#FFC4DC", "#FFF0F6", "#E8B8F0" } },
            new Paint { Name = "Cherry Blossom", Color = "#D9709A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#3A1626", "#E06A98", "#FFB3CC", "#FFE6EE", "#FFE0A0" } },
            new Paint { Name = "Butterfly Glow", Color = "#A050E0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#0D0720", "#7A3FE0", "#FF6FD0", "#FFD6F5", "#FFE08A" } },
            new Paint { Name = "Strawberry Milk", Color = "#DC5A74", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#3A0F18", "#E8405C", "#FFB8C4", "#FFF3E8", "#FFD98A" } },
            new Paint { Name = "Midnight Moon", Color = "#7A7F96", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#060608", "#2A2B36", "#C9CCDA", "#F2F3F9", "#F4F0DC" } },
            new Paint { Name = "Cozy Matcha", Color = "#6F9A48", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#1C2A12", "#6F9A45", "#B9D68A", "#F6F2DF", "#F0D890" } },
            new Paint { Name = "Crystal Luxury", Color = "#9A84E0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#12101F", "#A88CF0", "#DCD4FF", "#FFFFFF", "#FFE6B0" } },
            new Paint { Name = "Cozy Autumn", Color = "#C8602A", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#2A1208", "#C4501E", "#F0A045", "#FFE6C4", "#F7C545" } },
            new Paint { Name = "Christmas Magic", Color = "#C22F3C", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#14100E", "#C21F2E", "#2F9A5A", "#FFF2EA", "#FFCF5A" } },
            new Paint { Name = "Halloween Night", Color = "#E07A20", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#120A1C", "#5A2F9C", "#F58A26", "#FFE0B8", "#FFC93A" } },
            new Paint { Name = "Valentine Love", Color = "#D83A64", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#300816", "#D81E50", "#FF8FB0", "#FFE4EC", "#FFD08A" } },
            new Paint { Name = "Summer Vibes", Color = "#2FA0BC", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#123A4A", "#FF6F8F", "#FFB35A", "#FFF3D8", "#FFD93F" } },
            new Paint { Name = "Winter Snow", Color = "#4A92D0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#0A1828", "#3F86C8", "#A8D8F8", "#F2FAFF", "#FFE2A8" } },
            new Paint { Name = "Cartoon Candy", Color = "#EC6FA4", Dark = false, DarkBar = false, Glass = true, Show = new[] { "#3A1836", "#FF6FA8", "#FFB0D0", "#7FE0CF", "#FFE07A" } },
            new Paint { Name = "Cartoon Sky", Color = "#4B9BE8", Dark = false, DarkBar = false, Glass = true, Show = new[] { "#1B2450", "#4FA9FF", "#A5DCFF", "#B9A6FF", "#FFDF6B" } },
            new Paint { Name = "Cartoon Grape", Color = "#9070E0", Dark = true, DarkBar = true, Glass = true, Show = new[] { "#2A1650", "#9A6CF0", "#CDB2FF", "#FF9BD2", "#FFDB70" } },
            new Paint { Name = "Cartoon Peach", Color = "#E8865C", Dark = false, DarkBar = false, Glass = true, Show = new[] { "#4A1D1A", "#FF8A5C", "#FFC7A3", "#8FE3C6", "#FFE27A" } },
        };

        public static Paint Now()
        {
            int c = ReadInt(Dwm, "AccentColor", unchecked((int)0xFFD47800));
            return new Paint
            {
                Name = "Ahora", Color = $"#{c & 255:X2}{c >> 8 & 255:X2}{c >> 16 & 255:X2}", Dark = ReadInt(Personal, "AppsUseLightTheme", 1) == 0, DarkBar = ReadInt(Personal, "SystemUsesLightTheme", 1) == 0,
                Glass = ReadInt(Personal, "EnableTransparency", 1) == 1, OnBar = ReadInt(Personal, "ColorPrevalence", 0) == 1, OnTitles = ReadInt(Dwm, "ColorPrevalence", 0) == 1
            };
        }

        static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        /// <summary>Los mismos valores que escribe Configuración → Colores. Windows solo usa el énfasis en la barra si está oscura.</summary>
        public static void Apply(Paint p)
        {
            var c = (Color)ColorConverter.ConvertFromString(p.Color);
            var b = Load();
            const RegistryValueKind D = RegistryValueKind.DWord;
            int Abgr(Color x) => unchecked((int)(0xFF000000u | (uint)x.B << 16 | (uint)x.G << 8 | x.R));
            Color white = System.Windows.Media.Colors.White, black = System.Windows.Media.Colors.Black;
            // De claro a oscuro: Windows coge de aquí los tonos para botones, enlaces y barra.
            var shades = new[] { Mix(c, white, .66), Mix(c, white, .44), Mix(c, white, .22), c, Mix(c, black, .2), Mix(c, black, .4), Mix(c, black, .6), Color.FromRgb(247, 99, 12) };
            var palette = new byte[32];
            for (int i = 0; i < 8; i++) { palette[i * 4] = shades[i].R; palette[i * 4 + 1] = shades[i].G; palette[i * 4 + 2] = shades[i].B; }
            Set(b, Colors, @"Control Panel\Desktop", "AutoColorization", 0, D);
            Set(b, Colors, Accent, "AccentPalette", palette, RegistryValueKind.Binary);
            Set(b, Colors, Accent, "AccentColorMenu", Abgr(c), D);
            Set(b, Colors, Accent, "StartColorMenu", Abgr(shades[4]), D);
            Set(b, Colors, Dwm, "AccentColor", Abgr(c), D);
            Set(b, Colors, Dwm, "ColorizationColor", unchecked((int)(0xC4000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B)), D);
            Set(b, Colors, Dwm, "ColorizationAfterglow", unchecked((int)(0xC4000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B)), D);
            Set(b, Colors, Dwm, "ColorPrevalence", p.OnTitles ? 1 : 0, D);
            Set(b, Colors, Personal, "AppsUseLightTheme", p.Dark ? 0 : 1, D);
            if (!BarIsOff())
            {
                // Estos tres también cambian la barra: con la protección puesta no se tocan.
                Set(b, Colors, Personal, "ColorPrevalence", p.OnBar && p.DarkBar ? 1 : 0, D);
                Set(b, Colors, Personal, "SystemUsesLightTheme", p.DarkBar ? 0 : 1, D);
                Set(b, Colors, Personal, "EnableTransparency", p.Glass ? 1 : 0, D);
            }
            Tell("ImmersiveColorSet");
        }

        /// <summary>Los colores con los que se estrena Windows 11. La barra, solo si no está protegida.</summary>
        public static readonly Paint Windows11 = new Paint { Name = "De fábrica", Color = "#0078D4", Dark = false, DarkBar = false, Glass = true };

        // ---------- Barra de tareas ----------

        static bool? _sab;
        public static bool HasStartAllBack => _sab ??= StartAllBackExe() != null || Engine.StartAllBack() != null;
        /// <summary>true = la barra la lleva StartAllBack y la app no toca nada suyo.</summary>
        public static bool BarIsOff() => HasStartAllBack && Settings.Current.LeaveBar;

        const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", Search = @"Software\Microsoft\Windows\CurrentVersion\Search";

        public sealed class BarOption { public string Name, Note, Path, Value; public int Usual, On = 1, Off; public bool OwnedByStartAllBack; }

        public static readonly BarOption[] BarOptions =
        {
            new BarOption { Name = "Iconos en el centro", Note = "Apagado: a la izquierda", Path = Advanced, Value = "TaskbarAl", Usual = 1, OwnedByStartAllBack = true },
            new BarOption { Name = "Cuadro de búsqueda", Path = Search, Value = "SearchboxTaskbarMode", Usual = 2, On = 2, OwnedByStartAllBack = true },
            new BarOption { Name = "Vista de tareas", Note = "El botón de los escritorios", Path = Advanced, Value = "ShowTaskViewButton", Usual = 1 },
            new BarOption { Name = "Juntar los botones de cada programa", Note = "Apagado: cada ventana con su nombre", Path = Advanced, Value = "TaskbarGlomLevel", Usual = 0, On = 0, Off = 2, OwnedByStartAllBack = true },
            new BarOption { Name = "Avisos en los iconos", Note = "Los numeritos de mensajes sin leer", Path = Advanced, Value = "TaskbarBadges", Usual = 1 },
            new BarOption { Name = "Barra en todas las pantallas", Path = Advanced, Value = "MMTaskbarEnabled", Usual = 1 },
            new BarOption { Name = "Segundos en el reloj", Path = Advanced, Value = "ShowSecondsInSystemClock", Usual = 0, OwnedByStartAllBack = true },
        };

        public static bool Get(BarOption o) => ReadInt(o.Path, o.Value, o.Usual) != o.Off;
        public static void SetBar(BarOption o, bool on)
        {
            Set(Load(), Bar, o.Path, o.Value, on ? o.On : o.Off, RegistryValueKind.DWord);
            Tell("TraySettings");
        }

        [StructLayout(LayoutKind.Sequential)]
        struct AppBar { public int Size; public IntPtr Hwnd; public uint Message, Edge; public int L, T, R, B; public IntPtr Param; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint message, ref AppBar data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint ms, out IntPtr result);

        public static bool AutoHide() { var d = new AppBar { Size = Marshal.SizeOf<AppBar>() }; return ((long)SHAppBarMessage(4, ref d) & 1) == 1; }
        static void SetAutoHideNow(bool on)
        {
            var d = new AppBar { Size = Marshal.SizeOf<AppBar>(), Hwnd = FindWindow("Shell_TrayWnd", null) };
            long state = (long)SHAppBarMessage(4, ref d);
            d.Param = (IntPtr)(on ? state | 1 : state & ~1L);
            SHAppBarMessage(10, ref d);
        }
        public static void SetAutoHide(bool on)
        {
            var b = Load();
            if (b.AutoHide == null) { b.AutoHide = AutoHide() ? 1 : 0; Save(b); }
            SetAutoHideNow(on);
        }

        /// <summary>El aviso normal de Windows de que ha cambiado un ajuste. Con límite de tiempo por si un programa está colgado.</summary>
        public static void Tell(string what) => SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, what, 2, 1500, out _);

        // ---------- Programas y ventanas de Windows ----------

        static string Installed(string word, params string[] exes)
        {
            foreach (var e in exes) { var p = Environment.ExpandEnvironmentVariables(e); if (File.Exists(p)) return p; }
            foreach (var hive in new[] { "HKCU", "HKLM" })
            {
                using var root = Engine.Root(hive);
                foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                {
                    using var list = root.OpenSubKey(path);
                    if (list == null) continue;
                    foreach (var id in list.GetSubKeyNames())
                        try
                        {
                            using var k = list.OpenSubKey(id);
                            if (!(k?.GetValue("DisplayName") is string name) || !name.Contains(word, StringComparison.OrdinalIgnoreCase)) continue;
                            string dir = k.GetValue("InstallLocation") as string;
                            if (string.IsNullOrEmpty(dir) && k.GetValue("UninstallString") is string u) { string f = u.StartsWith('"') ? u.Split('"')[1] : u.Split(new[] { " /" }, StringSplitOptions.None)[0]; dir = Path.GetDirectoryName(f); }
                            if (string.IsNullOrEmpty(dir)) continue;
                            foreach (var e in exes) { var p = Path.Combine(dir, Path.GetFileName(e)); if (File.Exists(p)) return p; }
                        }
                        catch (Exception ex) when (Engine.IsError(ex)) { }
                }
            }
            return null;
        }

        public static string StartAllBackExe() => Installed("StartAllBack", @"%LOCALAPPDATA%\StartAllBack\StartAllBackCfg.exe", @"%ProgramFiles%\StartAllBack\StartAllBackCfg.exe");
        public static string WindhawkExe() => Installed("Windhawk", @"%ProgramFiles%\Windhawk\windhawk.exe", @"%LOCALAPPDATA%\Programs\Windhawk\windhawk.exe");

        public sealed class Door { public string Name, Note, Icon, Open, Args; }

        /// <summary>Puertas directas a las ventanas de Windows.</summary>
        public static List<Door> Doors()
        {
            string sys = Environment.SystemDirectory;
            var list = new List<Door>
            {
                new Door { Name = "Personalización", Note = "Todo junto", Icon = "\uE771", Open = "ms-settings:personalization" },
                new Door { Name = "Fondos", Note = "Fondo de escritorio", Icon = "\uE91B", Open = "ms-settings:personalization-background" },
                new Door { Name = "Cursores", Note = "La ventana de punteros", Icon = "\uE8B0", Open = Path.Combine(sys, "rundll32.exe"), Args = "shell32.dll,Control_RunDLL main.cpl,,1" },
                new Door { Name = "Tamaño del puntero", Note = "Grande, pequeño y color", Icon = "\uE7C9", Open = "ms-settings:easeofaccess-mousepointer" },
                new Door { Name = "Ratón", Note = "Velocidad y rueda", Icon = "\uE962", Open = "ms-settings:mousetouchpad" },
                new Door { Name = "Temas", Note = "Los de Windows", Icon = "\uE790", Open = "ms-settings:themes" },
                new Door { Name = "Colores", Note = "Claro, oscuro y énfasis", Icon = "\uE2B1", Open = "ms-settings:colors" },
                new Door { Name = "Pantalla de bloqueo", Note = "Lo que ves al encender", Icon = "\uE72E", Open = "ms-settings:lockscreen" },
                new Door { Name = "Barra de tareas", Note = "Iconos y comportamiento", Icon = "\uE75B", Open = "ms-settings:taskbar" },
                new Door { Name = "Menú Inicio", Note = "Qué sale en Inicio", Icon = "\uE782", Open = "ms-settings:personalization-start" },
                new Door { Name = "Fuentes", Note = "Tipos de letra", Icon = "\uE8D2", Open = "ms-settings:fonts" },
                new Door { Name = "Pantalla", Note = "Tamaño, brillo y monitores", Icon = "\uE7F4", Open = "ms-settings:display" },
                new Door { Name = "Iconos del escritorio", Note = "Este equipo, Papelera…", Icon = "\uE8FC", Open = Path.Combine(sys, "rundll32.exe"), Args = "shell32.dll,Control_RunDLL desk.cpl,,0" },
                new Door { Name = "Sonidos", Note = "Avisos de Windows", Icon = "\uE767", Open = Path.Combine(sys, "rundll32.exe"), Args = "shell32.dll,Control_RunDLL mmsys.cpl,,2" },
                new Door { Name = "Accesibilidad", Note = "Texto, contraste y más", Icon = "\uE776", Open = "ms-settings:easeofaccess" },
            };
            if (StartAllBackExe() is string s) list.Add(new Door { Name = "StartAllBack", Note = "Barra y botón de inicio", Icon = "\uE700", Open = s });
            if (WindhawkExe() is string w) list.Add(new Door { Name = "Windhawk", Note = "Sus mods", Icon = "\uEC7A", Open = w });
            return list;
        }

        public static string Go(Door d)
        {
            try { Process.Start(new ProcessStartInfo(d.Open, d.Args ?? "") { UseShellExecute = true })?.Dispose(); return null; }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || Engine.IsError(ex) || ex is InvalidOperationException) { return ex.Message; }
        }
        public static string Go(string name) { var d = Doors().FirstOrDefault(x => x.Name == name); return d == null ? L.F("{0} no está instalado", name) : Go(d); }
    }
}
