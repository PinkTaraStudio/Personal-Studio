using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace IconStudio
{
    /// <summary>Un valor del registro tal como estaba antes de tocarlo.</summary>
    public sealed class SavedValue
    {
        public string Hive { get; set; }        // HKCU o HKLM
        public string Path { get; set; }
        public string Name { get; set; }
        public bool Existed { get; set; }
        public string Kind { get; set; }
        public string Data { get; set; }
        public string Parent { get; set; }      // hasta dónde existía la clave: lo de debajo lo creó la app
    }

    /// <summary>Un archivo pequeño (desktop.ini o acceso directo) tal como estaba.</summary>
    public sealed class SavedFile
    {
        public string Path { get; set; }
        public bool Existed { get; set; }
        public string Bytes { get; set; }
        public int Attributes { get; set; }
        public string Folder { get; set; }      // solo desktop.ini
        public int FolderAttributes { get; set; }
    }

    public sealed class Backup
    {
        public DateTime When { get; set; }
        public string Applied { get; set; }     // pack puesto ahora
        public List<SavedValue> Values { get; set; } = new List<SavedValue>();
        public List<SavedFile> Files { get; set; } = new List<SavedFile>();
    }

    public sealed class Line { public bool Ok; public bool Warn; public string Name, Text; }

    public sealed class Report
    {
        public List<Line> Lines = new List<Line>();
        public bool NeedsExplorer;              // algo solo se ve al reiniciar el Explorador
        public int Good => Lines.Count(l => l.Ok);
        public int Bad => Lines.Count(l => !l.Ok);
        public void Add(string name, string text = "", bool warn = false) => Lines.Add(new Line { Ok = true, Warn = warn, Name = name, Text = text });
        public void Fail(string name, string text) => Lines.Add(new Line { Name = name, Text = text });
    }

    /// <summary>Pone y quita iconos. Solo escribe valores del registro pensados para esto; nunca toca archivos de Windows.</summary>
    public static class Engine
    {
        public static readonly string Home = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PinkTara Studio", "Personal Studio");
        static string Active => System.IO.Path.Combine(Home, "Activo");
        static string BackupPath => System.IO.Path.Combine(Home, "copia-original.json");

        const string ShellIcons = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";
        const string UserClsid = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\";
        const string Classes = @"Software\Classes\";
        const string AllFolders = @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell";
        const string OldKit = @"\Iconos Windows 3D\";       // los archivos .reg que se usaban antes de esta app
        static readonly string[] AllowedShell = { "0", "3", "4", "7", "8", "9", "11", "29" };

        // Lo que trae Windows, por si la app se estrena con los iconos ya cambiados a mano.
        static readonly Dictionary<string, string> WindowsDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}|"] = "-109", ["{59031a47-3f72-44a7-89c5-5595fe6b30ee}|"] = "-123",
            ["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}|"] = "-25", ["{645FF040-5081-101B-9F08-00AA002F954E}|"] = "-55",
            ["{645FF040-5081-101B-9F08-00AA002F954E}|empty"] = "-55", ["{645FF040-5081-101B-9F08-00AA002F954E}|full"] = "-54",
        };

        internal static bool IsError(Exception ex) => Packs.IsFileError(ex) || ex is System.Security.SecurityException || ex is System.Runtime.InteropServices.COMException || ex is ArgumentException;
        static bool Ours(string value) => value != null && (value.Contains(Active, StringComparison.OrdinalIgnoreCase) || value.Contains(OldKit, StringComparison.OrdinalIgnoreCase));

        // ---------- Copia de lo original ----------

        static readonly JsonSerializerOptions Format = new JsonSerializerOptions { WriteIndented = true };

        public static Backup LoadBackup()
        {
            if (!File.Exists(BackupPath)) return new Backup();
            // Si está estropeada, se dice: seguir como si nada perdería lo original.
            return JsonSerializer.Deserialize<Backup>(File.ReadAllText(BackupPath)) ?? throw new InvalidDataException(L.F("La copia de los iconos originales está estropeada: {0}", BackupPath));
        }

        static void SaveBackup(Backup b)
        {
            Directory.CreateDirectory(Home);
            string temp = BackupPath + ".nuevo";
            File.WriteAllText(temp, JsonSerializer.Serialize(b, Format));
            File.Move(temp, BackupPath, true);
        }

        internal static RegistryKey Root(string hive) => hive == "HKLM" ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64) : RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);

        internal static string Pack(object data, RegistryValueKind kind) => kind switch
        {
            RegistryValueKind.Binary or RegistryValueKind.None => Convert.ToBase64String((byte[])data),
            RegistryValueKind.MultiString => JsonSerializer.Serialize((string[])data),
            _ => Convert.ToString(data, System.Globalization.CultureInfo.InvariantCulture)
        };

        internal static object Unpack(string data, RegistryValueKind kind) => kind switch
        {
            RegistryValueKind.Binary or RegistryValueKind.None => Convert.FromBase64String(data),
            RegistryValueKind.MultiString => JsonSerializer.Deserialize<string[]>(data),
            RegistryValueKind.DWord => int.Parse(data, System.Globalization.CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => long.Parse(data, System.Globalization.CultureInfo.InvariantCulture),
            _ => data
        };

        /// <summary>Apunta cómo estaba un valor. Solo la primera vez: después ya no sería el original.</summary>
        static void Remember(Backup b, string hive, string path, string name)
        {
            if (b.Values.Any(v => v.Hive == hive && string.Equals(v.Path, path, StringComparison.OrdinalIgnoreCase) && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))) return;
            var saved = new SavedValue { Hive = hive, Path = path, Name = name };
            using var root = Root(hive);
            string parent = path;
            while (parent.Length > 0)
            {
                using var k = root.OpenSubKey(parent);
                if (k != null) break;
                int cut = parent.LastIndexOf('\\');
                parent = cut < 0 ? "" : parent[..cut];
            }
            saved.Parent = parent;
            using (var key = root.OpenSubKey(path))
            {
                object data = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (data != null && !(data is string s && (Ours(s) || (name == "Logo" && s == "none"))))
                {
                    var kind = key.GetValueKind(name);
                    saved.Existed = true;
                    saved.Kind = kind.ToString();
                    saved.Data = Pack(data, kind);
                }
                else if (data != null)
                {
                    // Era de los archivos .reg de antes: lo original es lo de Windows.
                    string id = path.StartsWith(UserClsid, StringComparison.OrdinalIgnoreCase) ? path[UserClsid.Length..].Split('\\')[0] : "";
                    if (WindowsDefaults.TryGetValue(id + "|" + name, out var index))
                    {
                        saved.Existed = true;
                        saved.Kind = nameof(RegistryValueKind.ExpandString);
                        saved.Data = @"%SystemRoot%\System32\imageres.dll," + index;
                    }
                }
            }
            b.Values.Add(saved);
        }

        static void SetUser(Backup b, string path, string name, string value)
        {
            Remember(b, "HKCU", path, name);
            SaveBackup(b);                      // primero la copia, después el cambio
            using var root = Root("HKCU");
            using var key = root.CreateSubKey(path) ?? throw new UnauthorizedAccessException("Windows no deja escribir ahí");
            key.SetValue(name, value, RegistryValueKind.String);
        }

        // ---------- Lo que hay en este equipo ----------

        /// <summary>Qué icono le toca a cada unidad.</summary>
        public static List<(string letter, string slot)> Drives()
        {
            string system = Environment.GetFolderPath(Environment.SpecialFolder.Windows)[..1].ToUpperInvariant();
            var list = new List<(string, string)>();
            foreach (var d in DriveInfo.GetDrives())
            {
                string letter = d.Name[..1].ToUpperInvariant();
                string slot = letter == system ? "disco_windows" : d.DriveType switch
                {
                    DriveType.Removable => "usb",
                    DriveType.CDRom => "dvd",
                    DriveType.Network => "disco_red",
                    DriveType.Fixed => Native.IsUsb(letter) ? "usb" : Native.IsSsd(letter) == true ? "ssd" : "hdd",
                    _ => null
                };
                if (slot != null) list.Add((letter, slot));
            }
            return list;
        }

        public sealed class Shortcut { public string Path, Name, Target; public bool Shared; }

        /// <summary>Accesos directos del escritorio, el menú Inicio y la barra de tareas.</summary>
        public static List<Shortcut> Shortcuts()
        {
            var list = new List<Shortcut>();
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var places = new[]
            {
                (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false),
                (Environment.GetFolderPath(Environment.SpecialFolder.Programs), false),
                (System.IO.Path.Combine(roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"), false),
                (System.IO.Path.Combine(roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\StartMenu"), false),     // lo anclado al menú Inicio (StartAllBack)
                (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), true),
                (Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), true)
            };
            foreach (var (dir, shared) in places)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 5 }))
                {
                    string target = "";
                    try { target = Native.ReadLink(f).target; } catch (Exception ex) when (IsError(ex)) { }
                    list.Add(new Shortcut { Path = f, Name = System.IO.Path.GetFileNameWithoutExtension(f), Target = target, Shared = shared });
                }
            }
            return list;
        }

        public static bool Matches(PackIcon icon, Shortcut s)
        {
            string name = Slots.Plain(s.Name), exe = "";
            try { exe = Slots.Plain(System.IO.Path.GetFileNameWithoutExtension(s.Target)); } catch (ArgumentException) { }
            return (icon.Words ?? new[] { icon.Name }).Select(Slots.Plain).Any(w => w.Length > 1 && (name == w || exe == w || name.Replace("_", "") == w.Replace("_", "") || exe.Replace("_", "") == w.Replace("_", "") || (w.Length > 5 && name.StartsWith(w))));
        }

        public static string StartAllBack()
        {
            foreach (var hive in new[] { "HKCU", "HKLM" })
            {
                using var root = Root(hive);
                using var k = root.OpenSubKey(@"SOFTWARE\StartIsBack");
                if (k != null) return "StartAllBack";
            }
            return null;
        }

        // ---------- Poner un pack ----------

        /// <summary>Pone el pack entero. off = sitios que la persona ha pedido no tocar.</summary>
        public static Report Apply(Pack pack, ICollection<string> off, Action<string> tell = null)
        {
            var report = new Report();
            var b = LoadBackup();
            if (b.Values.Count + b.Files.Count == 0) b.When = DateTime.Now;

            // Los iconos se copian a una carpeta nueva cada vez: así Windows no enseña los viejos que tenga guardados.
            string dir = System.IO.Path.Combine(Active, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            var files = new Dictionary<string, string>();
            foreach (var icon in pack.Icons.Where(i => i.Slot != null && !off.Contains(i.Slot)))
            {
                try
                {
                    byte[] data = pack.Read(icon);
                    if (icon.Slot == "flecha") data = Overlay(data);
                    string to = System.IO.Path.Combine(dir, Slots.Plain(icon.Slot) + ".ico");
                    File.WriteAllBytes(to, data);
                    files[icon.Slot] = to;
                }
                catch (Exception ex) when (IsError(ex) || ex is FileFormatException) { report.Fail(Slots.Find(icon.Slot)?.Name ?? icon.Name, L.F("el icono no se puede leer: {0}", ex.Message)); }
            }

            // Lo que este pack no trae vuelve a lo de Windows, para no mezclar dos packs.
            Undo(b, new Report(), keep: null, admin: false);

            var shell = new Dictionary<string, string>();
            var usedTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var drives = Drives();
            foreach (var slot in Slots.All)
            {
                if (!files.TryGetValue(slot.Id, out string ico)) continue;
                tell?.Invoke(slot.Name);
                foreach (int id in slot.ShellIds) shell[id.ToString()] = ico + ",0";
                try
                {
                    switch (slot.Way)
                    {
                        case Way.Clsid:
                            string value = ico + ",0";
                            SetUser(b, UserClsid + slot.Clsid + @"\DefaultIcon", slot.Value, value);
                            SetUser(b, Classes + @"CLSID\" + slot.Clsid + @"\DefaultIcon", slot.Value, value);
                            if (slot.Id == "papelera" || slot.Id == "papelera_llena") SetBinNow(b, files, slot);
                            report.Add(slot.Name, slot.Unsure ? "puesto; en algunas versiones de Windows no cambia" : "", slot.Unsure);
                            break;
                        case Way.Known: ApplyKnown(b, slot, ico, report); break;
                        case Way.Drive:
                            var mine = drives.Where(d => d.slot == slot.Id).Select(d => d.letter).ToList();
                            foreach (var letter in mine) SetUser(b, Classes + @"Applications\Explorer.exe\Drives\" + letter + @"\DefaultIcon", "", ico);
                            if (mine.Count > 0) report.Add(slot.Name, string.Join(", ", mine.Select(l => l + ":")));
                            else if (!slot.NeedsAdmin) report.Add(slot.Name, "ahora mismo no tienes ninguno conectado");
                            break;
                        case Way.Files: ApplyTypes(b, slot, ico, usedTypes, report); break;
                    }
                    if (slot.Id == "archivo") SetUser(b, Classes + @"Unknown\DefaultIcon", "", ico + ",0");
                }
                catch (Exception ex) when (IsError(ex)) { report.Fail(slot.Name, Explain(ex)); }
            }

            if (files.TryGetValue("carpeta", out string plain)) ApplyOwnFolders(b, plain, files.TryGetValue("usuario", out string me) ? me : plain, report);

            ApplyShortcuts(b, pack, files, report, tell);
            ApplyWinRar(pack, report);
            ApplyShell(b, shell, report, tell);

            b.Applied = pack.Name;
            SaveBackup(b);
            CleanOld(dir);
            Refresh();
            return report;
        }

        const string FontsClsid = "{BD84B380-8CA2-1069-AB1D-08000948F534}";
        // Contactos, Favoritos, Vínculos, Juegos guardados y Búsquedas: Windows les pone su propio dibujo amarillo.
        static readonly string[] OwnIcon = { "56784854-C6CB-462B-8169-88E350ACB882", "1777F761-68AD-4D8A-87BD-30B759FA33DD", "BFB9D5E0-C6A9-404C-B2B2-AE6DB6AF4968", "4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4", "7D1D3A04-DEBB-4115-95CF-2F29DA2920DA" };

        /// <summary>Las carpetas que se quedaban amarillas: las que enseñan una miniatura, las del escritorio, la del usuario y Fuentes.</summary>
        static void ApplyOwnFolders(Backup b, string plain, string user, Report report)
        {
            void Try(string name, Action what) { try { what(); } catch (Exception ex) when (IsError(ex)) { report.Fail(name, Explain(ex)); } }

            // Con un dibujo, Windows lo mete DENTRO de la carpeta amarilla. Con uno que no existe, deja de hacer miniaturas de carpetas y usa el icono del tema.
            Try("Carpetas con miniatura", () => { SetUser(b, AllFolders, "Logo", System.IO.Path.Combine(Active, "sin-miniatura.png")); report.NeedsExplorer = true; });
            Try("Fuentes", () => SetUser(b, Classes + @"CLSID\" + FontsClsid + @"\DefaultIcon", "", plain + ",0"));

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (Directory.Exists(home)) Try("Tu usuario", () => SetFolderIcon(b, home, user));
            foreach (var id in OwnIcon)
            {
                string folder = Native.KnownFolder(new Guid(id));
                if (folder != null && Directory.Exists(folder)) Try(System.IO.Path.GetFileName(folder), () => SetFolderIcon(b, folder, plain));
            }

            // Windows pinta siempre de amarillo las carpetas con algo dentro en las vistas de iconos grandes.
            // Lo único que respeta es el icono de cada carpeta, así que se le pone a las que se ven a diario.
            Try("Carpetas de tus discos", () =>
            {
                var list = EveryDay().Where(f => CanDress(f)).Take(1500).ToList();
                foreach (var folder in list)
                {
                    string ini = System.IO.Path.Combine(folder, "desktop.ini");
                    if (b.Files.Any(f => string.Equals(f.Path, ini, StringComparison.OrdinalIgnoreCase))) continue;
                    byte[] old = File.Exists(ini) ? File.ReadAllBytes(ini) : null;
                    b.Files.Add(new SavedFile { Path = ini, Existed = old != null, Bytes = old == null ? null : Convert.ToBase64String(old), Attributes = old == null ? 0 : (int)File.GetAttributes(ini), Folder = folder, FolderAttributes = (int)File.GetAttributes(folder) });
                }
                SaveBackup(b);                  // primero la copia de todas, después los cambios
                int done = 0;
                foreach (var folder in list) try { SetFolderIcon(b, folder, plain); done++; } catch (Exception ex) when (IsError(ex)) { }   // las que Windows protege se quedan como están
                report.Add("Carpetas de tus discos", done.ToString());
            });
        }

        static readonly HashSet<string> NotMine = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData", "Users", "PerfLogs", "Recovery", "WindowsApps", "System Volume Information", "$RECYCLE.BIN", "node_modules" };

        /// <summary>Las de la raíz de cada disco, las de dentro de esas (menos en el disco de Windows) y las de Escritorio, Documentos, Descargas, Imágenes, Música y Vídeos.</summary>
        static IEnumerable<string> EveryDay()
        {
            string system = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
            foreach (var id in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos })
                foreach (var f in Inside(Environment.GetFolderPath(id))) yield return f;
            foreach (var f in Inside(Native.KnownFolder(new Guid("374DE290-123F-4565-9164-39C4925E467B")))) yield return f;
            var disks = DriveInfo.GetDrives().Where(d => { try { return d.DriveType == DriveType.Fixed && d.IsReady; } catch (IOException) { return false; } }).Select(d => d.RootDirectory.FullName).ToList();
            var top = disks.ToDictionary(d => d, d => Inside(d).ToList());
            foreach (var d in disks) foreach (var f in top[d]) yield return f;
            foreach (var d in disks.Where(d => !string.Equals(d, system, StringComparison.OrdinalIgnoreCase)))
                foreach (var f in top[d]) foreach (var g in Inside(f)) yield return g;
        }

        static IEnumerable<string> Inside(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return Array.Empty<string>();
            string root = System.IO.Path.GetPathRoot(folder);
            bool isRoot = string.Equals(root.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            bool system = string.Equals(root, System.IO.Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);
            try
            {
                return Directory.GetDirectories(folder).Where(d =>
                {
                    string name = System.IO.Path.GetFileName(d);
                    // «Program Files» de un disco de juegos sí se cambia; la de Windows, no.
                    if (name.StartsWith(".") || name.StartsWith("$")) return false;
                    return !(isRoot && NotMine.Contains(name) && (system || !name.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase)));
                }).ToList();
            }
            catch (Exception ex) when (IsError(ex)) { return Array.Empty<string>(); }
        }

        /// <summary>Ni ocultas ni de sistema ni enlaces, y si ya tiene un icono elegido por la persona, se respeta.</summary>
        static bool CanDress(string folder)
        {
            try
            {
                if ((File.GetAttributes(folder) & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) return false;
                if (Directory.Exists(System.IO.Path.Combine(folder, ".git"))) return false;      // para no meter un archivo en sus proyectos
                string ini = System.IO.Path.Combine(folder, "desktop.ini");
                if (!File.Exists(ini)) return true;
                string now = ReadIni(ini);
                return !now.Contains("Icon", StringComparison.OrdinalIgnoreCase) || Ours(now);
            }
            catch (Exception ex) when (IsError(ex)) { return false; }
        }

        /// <summary>El icono «normal» de la Papelera es el del estado en que esté ahora.</summary>
        static void SetBinNow(Backup b, Dictionary<string, string> files, Slot slot)
        {
            string path = UserClsid + slot.Clsid + @"\DefaultIcon";
            bool full = BinHasFiles();
            if (full == (slot.Id == "papelera_llena")) SetUser(b, path, "", files[slot.Id] + ",0");
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct BinInfo { public int Size; public long Bytes, Items; }
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string root, ref BinInfo info);
        static bool BinHasFiles()
        {
            var i = new BinInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<BinInfo>() };
            return SHQueryRecycleBin(null, ref i) == 0 && i.Items > 0;
        }

        internal static string Explain(Exception ex) => ex is UnauthorizedAccessException || ex is System.Security.SecurityException
            ? "Windows no ha dado permiso. Si usas la protección contra ransomware, permite Personal Studio en Seguridad de Windows → Protección contra ransomware → Permitir una aplicación."
            : ex is FileNotFoundException || ex is DirectoryNotFoundException
                ? "Windows ha bloqueado el cambio (suele ser la protección contra ransomware). Puedes permitir Personal Studio en Seguridad de Windows."
                : ex.Message;

        // ---------- Carpetas personales ----------

        static void ApplyKnown(Backup b, Slot slot, string ico, Report report)
        {
            // La del panel izquierdo del Explorador.
            SetUser(b, Classes + @"CLSID\" + slot.Clsid + @"\DefaultIcon", "", ico + ",0");
            string folder = Native.KnownFolder(slot.Folder);
            if (folder == null || !Directory.Exists(folder)) { report.Add(slot.Name, "solo en el panel: la carpeta no existe", true); return; }
            try
            {
                SetFolderIcon(b, folder, ico);
                report.Add(slot.Name);
            }
            catch (Exception ex) when (IsError(ex)) { report.Fail(slot.Name, Explain(ex)); }
        }

        static void SetFolderIcon(Backup b, string folder, string ico)
        {
            string ini = System.IO.Path.Combine(folder, "desktop.ini");
            byte[] old = File.Exists(ini) ? File.ReadAllBytes(ini) : null;
            if (!b.Files.Any(f => string.Equals(f.Path, ini, StringComparison.OrdinalIgnoreCase)))
            {
                b.Files.Add(new SavedFile
                {
                    Path = ini, Existed = old != null, Bytes = old == null ? null : Convert.ToBase64String(old),
                    Attributes = old == null ? 0 : (int)File.GetAttributes(ini), Folder = folder, FolderAttributes = (int)File.GetAttributes(folder)
                });
                SaveBackup(b);
            }
            WriteHidden(ini, WithIcon(old, ico), FileAttributes.Hidden | FileAttributes.System);
            // Windows solo lee desktop.ini si la carpeta está marcada así. No impide guardar nada dentro.
            File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);
            Native.FolderChanged(folder);
        }

        static void WriteHidden(string path, byte[] data, FileAttributes attributes)
        {
            if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);     // a un archivo oculto no se le puede escribir encima
            File.WriteAllBytes(path, data);
            File.SetAttributes(path, attributes);
        }

        /// <summary>El mismo desktop.ini cambiando solo la línea del icono (el nombre traducido de la carpeta va ahí también).</summary>
        public static byte[] WithIcon(byte[] old, string ico)
        {
            bool wide = old != null && old.Length > 1 && old[0] == 0xFF && old[1] == 0xFE;
            string text = old == null ? "" : wide ? Encoding.Unicode.GetString(old, 2, old.Length - 2) : Encoding.Latin1.GetString(old);
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            int at = lines.FindIndex(l => l.Trim().Equals("[.ShellClassInfo]", StringComparison.OrdinalIgnoreCase));
            if (at < 0) { lines.Insert(0, "[.ShellClassInfo]"); at = 0; }
            int end = lines.FindIndex(at + 1, l => l.TrimStart().StartsWith("["));
            if (end < 0) end = lines.Count;
            for (int i = end - 1; i > at; i--)
            {
                string key = lines[i].Split('=')[0].Trim();
                if (key.Equals("IconResource", StringComparison.OrdinalIgnoreCase) || key.Equals("IconFile", StringComparison.OrdinalIgnoreCase) || key.Equals("IconIndex", StringComparison.OrdinalIgnoreCase)) lines.RemoveAt(i);
            }
            lines.Insert(at + 1, "IconResource=" + ico + ",0");
            string done = string.Join("\r\n", lines);
            // Con letras fuera de lo normal en la ruta, siempre en Unicode.
            return Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(done)).ToArray();
        }

        // ---------- Tipos de archivo ----------

        static readonly HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "exefile", "Folder", "Directory", "Drive", "lnkfile", "*", "AllFilesystemObjects" };

        static void ApplyTypes(Backup b, Slot slot, string ico, Dictionary<string, string> used, Report report)
        {
            var shared = new List<string>();
            int store = 0, done = 0;
            foreach (var ext in slot.Ext)
            {
                string id = Native.ProgId(ext);
                if (string.IsNullOrEmpty(id)) id = ext;
                if (Never.Contains(id) || id.Contains("..") || id.StartsWith("\\")) continue;
                if (used.TryGetValue(id, out var owner))
                {
                    if (owner != slot.Id) shared.Add(ext); else done++;
                    continue;
                }
                used[id] = slot.Id;
                SetUser(b, Classes + id + @"\DefaultIcon", "", ico + ",0");
                done++;
                if (id.StartsWith("AppX", StringComparison.OrdinalIgnoreCase)) store++;
            }
            var notes = new List<string>();
            if (store > 0) notes.Add("algunos los abre una app de la Tienda y puede que sigan igual");
            if (shared.Count > 0) notes.Add(L.F("{0} comparten icono con otro tipo", string.Join(" ", shared)));
            if (done == 0) report.Fail(slot.Name, "comparten icono con otro tipo de archivo");
            else report.Add(slot.Name, string.Join("; ", notes), notes.Count > 0);
        }

        // ---------- Accesos directos ----------

        /// <summary>Un nombre exacto gana a uno parecido: «Discord Temas» no es de «Discord».</summary>
        static bool Exact(PackIcon icon, Shortcut s) => (icon.Words ?? new[] { icon.Name }).Any(w => Slots.Plain(w) == Slots.Plain(s.Name));
        static List<Shortcut> Mine(PackIcon app, List<PackIcon> apps, List<Shortcut> all) => all.Where(s => Matches(app, s) && (Exact(app, s) || !apps.Any(o => o != app && Exact(o, s)))).ToList();

        static readonly string LinkIcons = System.IO.Path.Combine(Home, "Accesos");

        /// <summary>Cambia solo los accesos directos de un programa, también los anclados a la barra. No pide permiso.</summary>
        public static Report ApplyApp(Pack pack, PackIcon app)
        {
            var report = new Report();
            var b = LoadBackup();
            if (b.Values.Count + b.Files.Count == 0) b.When = DateTime.Now;
            string dir = System.IO.Path.Combine(Active, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")), ico = System.IO.Path.Combine(dir, Slots.Plain(app.Slot) + ".ico");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(ico, pack.Read(app));
            var one = new Pack { Name = pack.Name, Dir = pack.Dir, Icons = { app } };
            ApplyShortcuts(b, one, new Dictionary<string, string> { [app.Slot] = ico }, report, null, pack.Icons.Where(i => i.Slot != null && i.Slot.StartsWith("app:")).ToList());
            SaveBackup(b);
            Native.IconsChanged();
            return report;
        }

        /// <summary>Los accesos de un programa en el escritorio y anclados a la barra que aún no llevan el icono de la app.</summary>
        public static List<string> Bare(PackIcon app)
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var list = new List<string>();
            foreach (var dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), System.IO.Path.Combine(roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"), System.IO.Path.Combine(roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\StartMenu") }.Where(Directory.Exists))
                foreach (var f in Directory.GetFiles(dir, "*.lnk"))
                    try
                    {
                        var (target, icon) = Native.ReadLink(f);
                        if (!Ours(icon) && Matches(app, new Shortcut { Path = f, Name = System.IO.Path.GetFileNameWithoutExtension(f), Target = target })) list.Add(f);
                    }
                    catch (Exception ex) when (IsError(ex)) { }
            return list;
        }

        /// <summary>Un acceso directo nuevo en el escritorio, listo para anclar. El programa no se toca.</summary>
        public static string MakeShortcut(Pack pack, PackIcon app)
        {
            var apps = pack.Icons.Where(i => i.Slot != null && i.Slot.StartsWith("app:")).ToList();
            // Mejor el suyo que uno nuevo: lleva dentro lo que Windows necesita para no duplicar el botón de la barra.
            var from = Mine(app, apps, Shortcuts()).Where(s => File.Exists(Environment.ExpandEnvironmentVariables(s.Target))).OrderBy(s => s.Path.Contains("TaskBar") ? 1 : 0).FirstOrDefault();
            bool self = app.Slot == "app:iconstudio";
            if (from == null && app.Slot != "app:p_ajustes" && !self) return null;
            Directory.CreateDirectory(LinkIcons);
            string ico = System.IO.Path.Combine(LinkIcons, Slots.Plain(app.Slot) + "-" + DateTime.Now.ToString("yyMMddHHmmss") + ".ico");
            File.WriteAllBytes(ico, pack.Read(app));
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), path = System.IO.Path.Combine(desk, app.Name + ".lnk");
            for (int n = 2; File.Exists(path); n++) path = System.IO.Path.Combine(desk, app.Name + " " + n + ".lnk");
            if (from != null) { File.Copy(from.Path, path); Native.SetLinkIcon(path, ico); }
            else if (self) Native.MakeLink(path, Environment.ProcessPath, null, AppContext.BaseDirectory, ico);
            else Native.MakeLink(path, System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "ms-settings:", null, ico);
            Native.FileChanged(path);
            return path;
        }

        /// <summary>Iconos de fábrica: quita lo de la app y también lo que quedara de los archivos .reg de antes.</summary>
        public static Report Factory()
        {
            var b = LoadBackup();
            using (var root = Root("HKCU"))
            {
                void Look(string path, string name) { using var k = root.OpenSubKey(path); if (k?.GetValue(name) is string v && Ours(v)) Remember(b, "HKCU", path, name); }
                foreach (var slot in Slots.All)
                {
                    if (slot.Clsid != null) foreach (var name in new[] { "", "empty", "full" }) { Look(UserClsid + slot.Clsid + @"\DefaultIcon", name); Look(Classes + @"CLSID\" + slot.Clsid + @"\DefaultIcon", name); }
                    foreach (var ext in slot.Ext ?? new string[0]) { string id = Native.ProgId(ext); Look(Classes + (string.IsNullOrEmpty(id) ? ext : id) + @"\DefaultIcon", ""); Look(Classes + ext + @"\DefaultIcon", ""); }
                }
                foreach (var id in new[] { "Folder", "Directory", "Drive", "Unknown" }) Look(Classes + id + @"\DefaultIcon", "");
            }
            foreach (var n in AllowedShell) if (Ours(CurrentShell(n))) Remember(b, "HKLM", ShellIcons, n);
            SaveBackup(b);
            return Restore();
        }

        static void ApplyShortcuts(Backup b, Pack pack, Dictionary<string, string> files, Report report, Action<string> tell, List<PackIcon> rivals = null)
        {
            var apps = pack.Icons.Where(i => i.Slot != null && i.Slot.StartsWith("app:") && files.ContainsKey(i.Slot)).ToList();
            if (apps.Count == 0) return;
            rivals ??= apps;
            var all = Shortcuts();
            foreach (var app in apps)
            {
                tell?.Invoke(app.Name);
                var mine = Mine(app, rivals, all);
                if (mine.Count == 0) continue;      // ese programa no tiene acceso directo: no hay nada que cambiar
                int done = 0;
                string error = null;
                foreach (var s in mine.Where(s => !s.Shared))
                {
                    try
                    {
                        if (!b.Files.Any(f => string.Equals(f.Path, s.Path, StringComparison.OrdinalIgnoreCase)))
                        {
                            b.Files.Add(new SavedFile { Path = s.Path, Existed = true, Bytes = Convert.ToBase64String(File.ReadAllBytes(s.Path)), Attributes = (int)File.GetAttributes(s.Path) });
                            SaveBackup(b);
                        }
                        Native.SetLinkIcon(s.Path, files[app.Slot]);
                        Native.FileChanged(s.Path);
                        done++;
                    }
                    catch (Exception ex) when (IsError(ex)) { error = Explain(ex); }
                }
                if (done > 0) report.Add(app.Name, done == 1 ? "1 acceso directo" : L.F("{0} accesos directos", done));
                else report.Fail(app.Name, error ?? "su acceso directo es para todos los usuarios y la app no lo toca");
            }
        }

        // ---------- WinRAR ----------

        const string RarName = "Personal Studio";
        static string RarHome => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinRAR");
        static string RarTheme => System.IO.Path.Combine(RarHome, "Themes", RarName);
        const string RarKey = @"Software\WinRAR\Interface\Themes";

        public static string RarFolder(Pack p) => string.IsNullOrEmpty(p?.Dir) ? null : System.IO.Path.Combine(p.Dir, "WinRAR");
        public static bool HasRar(Pack p) => RarFolder(p) is string d && File.Exists(System.IO.Path.Combine(d, "Toolbar", "Add.png"));

        public static string WinRarExe()
        {
            foreach (var root in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string exe = System.IO.Path.Combine(Environment.GetFolderPath(root), "WinRAR", "WinRAR.exe");
                if (File.Exists(exe)) return exe;
            }
            return null;
        }

        /// <summary>WinRAR tiene un solo tema nuestro, «Personal Studio», y aquí se le cambian los dibujos. Los demás temas no se tocan.</summary>
        public static void PutWinRar(Pack pack)
        {
            string from = RarFolder(pack);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string to = System.IO.Path.Combine(RarTheme, System.IO.Path.GetRelativePath(from, f));
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
                File.Copy(f, to, true);
            }
            Settings.Current.NowWinRar = pack.Name;
        }

        /// <summary>true = WinRAR ya usa nuestro tema; null = no se sabe.</summary>
        public static bool? RarChosen()
        {
            using var k = Registry.CurrentUser.OpenSubKey(RarKey);
            return k?.GetValue("ActivePath") is string v ? v.TrimEnd('\\').EndsWith("\\" + RarName, StringComparison.OrdinalIgnoreCase) : null;
        }

        static void ApplyWinRar(Pack pack, Report report)
        {
            if (!Settings.Current.WinRar || !HasRar(pack) || WinRarExe() == null) return;
            try { PutWinRar(pack); report.Add("WinRAR", "se ve al abrirlo otra vez"); }
            catch (Exception ex) when (IsError(ex)) { report.Fail("WinRAR", Explain(ex)); }
        }

        /// <summary>La flecha va encima de otros iconos: se reduce y se pone en la esquina de abajo a la izquierda.</summary>
        static byte[] Overlay(byte[] ico)
        {
            var image = Ico.Load(ico);
            var visual = new System.Windows.Media.DrawingVisual();
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(visual, System.Windows.Media.BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen()) dc.DrawImage(image, new System.Windows.Rect(6, 150, 100, 100));
            var target = new System.Windows.Media.Imaging.RenderTargetBitmap(256, 256, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(visual);
            return Ico.Build(target, trim: false);
        }

        // ---------- Parte que necesita permiso de administrador ----------

        static void ApplyShell(Backup b, Dictionary<string, string> want, Report report, Action<string> tell)
        {
            var names = Slots.All.Where(s => s.NeedsAdmin).ToDictionary(s => s.ShellIds[0].ToString(), s => s);
            var changes = new Dictionary<string, string>();
            // Lo que puso otro pack y este no trae se quita también.
            foreach (var v in b.Values.Where(v => v.Hive == "HKLM" && !want.ContainsKey(v.Name))) changes[v.Name] = v.Existed ? v.Data : null;
            foreach (var w in want) { Remember(b, "HKLM", ShellIcons, w.Key); changes[w.Key] = w.Value; }
            if (changes.Count == 0) return;
            SaveBackup(b);
            tell?.Invoke("las carpetas (Windows te pedirá permiso)");
            string error = RunAdmin(changes);
            foreach (var w in want)
            {
                var slot = names[w.Key];
                bool already = report.Lines.Any(l => l.Name == slot.Name);
                if (error != null) report.Fail(slot.Name, already ? L.F("en los que conectes nuevos no saldrá: {0}", error) : error);
                else if (!already) report.Add(slot.Name);
            }
            if (error == null) report.NeedsExplorer = true;
        }

        /// <summary>Abre la app otra vez con permiso, solo para escribir unos pocos valores, y espera a que termine.</summary>
        static string RunAdmin(Dictionary<string, string> changes)
        {
            string job = System.IO.Path.Combine(Home, "permiso.json");
            try
            {
                if (changes.All(c => CurrentShell(c.Key) == c.Value)) return null;       // ya está así
                Directory.CreateDirectory(Home);
                File.WriteAllText(job, JsonSerializer.Serialize(changes));
                using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--permiso \"" + job + "\"") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                if (p == null) return "Windows no ha dado permiso";
                p.WaitForExit(60000);
                return changes.All(c => CurrentShell(c.Key) == c.Value) ? null : "Windows no ha guardado el cambio";
            }
            catch (System.ComponentModel.Win32Exception) { return "no has dado permiso, así que se queda como estaba"; }
            catch (Exception ex) when (IsError(ex)) { return ex.Message; }
            finally { try { File.Delete(job); } catch (Exception ex) when (IsError(ex)) { } }
        }

        static string CurrentShell(string name)
        {
            using var root = Root("HKLM");
            using var k = root.OpenSubKey(ShellIcons);
            return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
        }

        /// <summary>Con permiso: solo valores conocidos de Shell Icons. Cualquier otra cosa se ignora.</summary>
        public static int AdminJob(string job)
        {
            try
            {
                var changes = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(job));
                using var root = Root("HKLM");
                using (var key = root.CreateSubKey(ShellIcons))
                    foreach (var c in changes)
                    {
                        if (!AllowedShell.Contains(c.Key) || (c.Value != null && c.Value.Length > 600)) continue;
                        if (c.Value == null) key.DeleteValue(c.Key, false);
                        else key.SetValue(c.Key, c.Value, c.Value.Contains('%') ? RegistryValueKind.ExpandString : RegistryValueKind.String);
                    }
                bool empty;
                using (var key = root.OpenSubKey(ShellIcons)) empty = key != null && key.ValueCount == 0 && key.SubKeyCount == 0;
                if (empty) root.DeleteSubKey(ShellIcons, false);
                return 0;
            }
            catch (Exception ex) when (IsError(ex) || ex is JsonException) { return 1; }
        }

        // ---------- Volver a lo de Windows ----------

        public static Report Restore()
        {
            var report = new Report();
            var b = LoadBackup();
            Undo(b, report, keep: null, admin: true);
            b.Applied = null;
            if (b.Values.Count + b.Files.Count == 0)
            {
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                CleanOld(null);
            }
            else SaveBackup(b);         // lo que no se ha podido devolver sigue apuntado para otro intento
            Refresh();
            return report;
        }

        static void Undo(Backup b, Report report, object keep, bool admin)
        {
            foreach (var f in b.Files.ToList())
            {
                string name = f.Folder != null ? System.IO.Path.GetFileName(f.Folder) : System.IO.Path.GetFileNameWithoutExtension(f.Path);
                try
                {
                    if (f.Folder != null)
                    {
                        if (Directory.Exists(f.Folder))
                        {
                            // Si otra persona o programa lo ha cambiado después, se respeta.
                            bool ours = File.Exists(f.Path) && Ours(ReadIni(f.Path));
                            if (ours && f.Existed) WriteHidden(f.Path, Convert.FromBase64String(f.Bytes), (FileAttributes)f.Attributes);
                            else if (ours) { File.SetAttributes(f.Path, FileAttributes.Normal); File.Delete(f.Path); }
                            if (ours) File.SetAttributes(f.Folder, (File.GetAttributes(f.Folder) & ~FileAttributes.ReadOnly) | ((FileAttributes)f.FolderAttributes & FileAttributes.ReadOnly));
                            Native.FolderChanged(f.Folder);
                        }
                    }
                    else if (File.Exists(f.Path) && Ours(Native.ReadLink(f.Path).icon))
                    {
                        File.WriteAllBytes(f.Path, Convert.FromBase64String(f.Bytes));
                        Native.FileChanged(f.Path);
                    }
                    b.Files.Remove(f);
                    report.Add(name);
                }
                catch (Exception ex) when (IsError(ex)) { report.Fail(name, Explain(ex)); }
            }

            using (var root = Root("HKCU"))
                foreach (var v in b.Values.Where(v => v.Hive == "HKCU").Reverse().ToList())
                {
                    try
                    {
                        RestoreValue(root, v);
                        b.Values.Remove(v);
                        report.Add(v.Path);
                    }
                    catch (Exception ex) when (IsError(ex)) { report.Fail(v.Path, Explain(ex)); }
                }

            if (admin)
            {
                var shell = b.Values.Where(v => v.Hive == "HKLM").ToList();
                if (shell.Count > 0)
                {
                    string error = RunAdmin(shell.ToDictionary(v => v.Name, v => Ours(CurrentShell(v.Name)) || CurrentShell(v.Name) == null ? (v.Existed ? v.Data : null) : CurrentShell(v.Name)));
                    if (error == null) { b.Values.RemoveAll(v => v.Hive == "HKLM"); report.Add("Carpetas normales"); report.NeedsExplorer = true; }
                    else report.Fail("Carpetas normales", error);
                }
            }
            SaveBackup(b);
        }

        static string ReadIni(string path)
        {
            var d = File.ReadAllBytes(path);
            return d.Length > 1 && d[0] == 0xFF && d[1] == 0xFE ? Encoding.Unicode.GetString(d) : Encoding.Latin1.GetString(d);
        }

        static void RestoreValue(RegistryKey root, SavedValue v)
        {
            using (var key = root.OpenSubKey(v.Path, true))
            {
                if (key != null)
                {
                    var now = key.GetValue(v.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    bool changedByOther = now is string s ? !Ours(s) : now != null;
                    if (!changedByOther)
                    {
                        if (v.Existed) { var kind = Enum.Parse<RegistryValueKind>(v.Kind); key.SetValue(v.Name, Unpack(v.Data, kind), kind); }
                        else key.DeleteValue(v.Name, false);
                    }
                }
                else if (v.Existed)
                {
                    using var made = root.CreateSubKey(v.Path);
                    var kind = Enum.Parse<RegistryValueKind>(v.Kind);
                    made.SetValue(v.Name, Unpack(v.Data, kind), kind);
                }
            }
            // Las claves que creó la app se quitan si se han quedado vacías.
            string path = v.Path;
            while (path.Length > v.Parent.Length && v.Parent.Length > 0)
            {
                bool empty;
                using (var key = root.OpenSubKey(path)) empty = key != null && key.ValueCount == 0 && key.SubKeyCount == 0;
                if (empty) root.DeleteSubKey(path, false);
                else { using var still = root.OpenSubKey(path); if (still != null) break; }
                path = path[..path.LastIndexOf('\\')];
            }
        }

        // ---------- Caché ----------

        /// <summary>Que Windows vuelva a mirar los iconos.</summary>
        public static void Refresh()
        {
            Native.IconsChanged();
            try
            {
                string tool = System.IO.Path.Combine(Environment.SystemDirectory, "ie4uinit.exe");
                if (File.Exists(tool)) using (var p = Process.Start(new ProcessStartInfo(tool, "-show") { UseShellExecute = false, CreateNoWindow = true })) p?.WaitForExit(8000);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsError(ex)) { }
            Native.IconsChanged();
        }

        /// <summary>Vacía la caché de iconos y reinicia el Explorador. Windows la vuelve a crear sola.</summary>
        public static string RestartExplorer()
        {
            int session = Process.GetCurrentProcess().SessionId;
            var size = DesktopSize.Read(); DesktopSize.Note(size);
            foreach (var p in Process.GetProcessesByName("explorer"))
                using (p)
                    try { if (p.SessionId == session) { p.Kill(); p.WaitForExit(5000); } }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), cache = System.IO.Path.Combine(local, @"Microsoft\Windows\Explorer");
            var old = new List<string> { System.IO.Path.Combine(local, "IconCache.db") };
            if (Directory.Exists(cache)) { old.AddRange(Directory.GetFiles(cache, "iconcache_*.db")); old.AddRange(Directory.GetFiles(cache, "thumbcache_*.db")); }
            foreach (var f in old) try { if (File.Exists(f)) File.Delete(f); } catch (Exception ex) when (IsError(ex)) { }
            for (int i = 0; i < 15; i++)
            {
                if (Process.GetProcessesByName("explorer").Any(p => p.SessionId == session)) { DesktopSize.Restore(size); return null; }    // Windows lo ha abierto solo
                System.Threading.Thread.Sleep(200);
            }
            try { Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = true })?.Dispose(); DesktopSize.Restore(size); return null; }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsError(ex)) { return ex.Message; }
        }

        static void CleanOld(string keep)
        {
            if (!Directory.Exists(Active)) return;
            // Si algún valor aún apunta a una carpeta vieja (no se dio permiso), esa se queda.
            var used = AllowedShell.Select(CurrentShell).Where(v => v != null).ToList();
            foreach (var d in Directory.GetDirectories(Active))
                if (!string.Equals(d, keep, StringComparison.OrdinalIgnoreCase) && !used.Any(u => u.Contains(d, StringComparison.OrdinalIgnoreCase)))
                    try { Directory.Delete(d, true); } catch (Exception ex) when (IsError(ex)) { }
        }
    }
}
