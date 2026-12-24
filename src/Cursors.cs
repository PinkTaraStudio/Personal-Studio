using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace IconStudio
{
    public sealed class CursorRole
    {
        public string Id, Name, Inf;
        public string[] Words;
        public static readonly CursorRole[] All =
        {
            new CursorRole { Id = "Arrow", Name = "Normal", Inf = "pointer", Words = new[] { "arrow", "normal", "pointer", "default", "flecha", "select" } },
            new CursorRole { Id = "Hand", Name = "Enlaces", Inf = "link", Words = new[] { "hand", "link", "mano", "enlace" } },
            new CursorRole { Id = "AppStarting", Name = "Trabajando", Inf = "work", Words = new[] { "appstarting", "working", "work", "background", "trabajando", "progress" } },
            new CursorRole { Id = "Wait", Name = "Espera", Inf = "busy", Words = new[] { "wait", "busy", "ocupado", "espera", "loading", "cargando" } },
            new CursorRole { Id = "IBeam", Name = "Texto", Inf = "text", Words = new[] { "ibeam", "text", "beam", "texto" } },
            new CursorRole { Id = "NWPen", Name = "Escribir", Inf = "handwrt", Words = new[] { "nwpen", "handwriting", "pen", "pencil", "lapiz", "escribir" } },
            new CursorRole { Id = "Help", Name = "Ayuda", Inf = "help", Words = new[] { "help", "ayuda", "question" } },
            new CursorRole { Id = "No", Name = "No permitido", Inf = "unavailiable", Words = new[] { "unavailable", "unavailiable", "no", "forbidden", "prohibido", "notallowed" } },
            new CursorRole { Id = "Crosshair", Name = "Precisión", Inf = "cross", Words = new[] { "crosshair", "cross", "precision", "cruz" } },
            new CursorRole { Id = "SizeAll", Name = "Mover", Inf = "move", Words = new[] { "sizeall", "move", "mover" } },
            new CursorRole { Id = "SizeNS", Name = "Alto", Inf = "vert", Words = new[] { "sizens", "vertical", "vert", "ns" } },
            new CursorRole { Id = "SizeWE", Name = "Ancho", Inf = "horz", Words = new[] { "sizewe", "horizontal", "horz", "we", "ew" } },
            new CursorRole { Id = "SizeNWSE", Name = "Esquina 1", Inf = "dgn1", Words = new[] { "sizenwse", "dgn1", "diagonal1", "nwse" } },
            new CursorRole { Id = "SizeNESW", Name = "Esquina 2", Inf = "dgn2", Words = new[] { "sizenesw", "dgn2", "diagonal2", "nesw" } },
            new CursorRole { Id = "UpArrow", Name = "Alternativo", Inf = "alternate", Words = new[] { "uparrow", "alternate", "up", "alternativo" } },
            new CursorRole { Id = "Pin", Name = "Ubicación", Inf = "pin", Words = new[] { "pin", "location", "ubicacion" } },
            new CursorRole { Id = "Person", Name = "Persona", Inf = "person", Words = new[] { "person", "persona" } },
        };

        /// <summary>De quién es un archivo por su nombre.</summary>
        public static CursorRole Guess(string file)
        {
            var parts = Slots.Plain(Path.GetFileNameWithoutExtension(file)).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            string all = string.Concat(parts);
            CursorRole best = null;
            int score = 0;
            foreach (var r in All)
                for (int i = 0; i < r.Words.Length; i++)
                {
                    string w = r.Words[i];
                    int s = all == w ? 100 : parts.Contains(w) ? 60 - i + w.Length : w.Length > 3 && all.Contains(w) ? 20 + w.Length : 0;
                    if (s > score) { score = s; best = r; }
                }
            return best;
        }
    }

    public sealed class CursorPack
    {
        public string Name { get; set; }
        public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>();
        [JsonIgnore] public string Dir;
        [JsonIgnore] public bool ReadOnly;
        public string PathOf(string role) => Files.TryGetValue(role, out var f) && File.Exists(Path.Combine(Dir, Path.GetFileName(f))) ? Path.Combine(Dir, Path.GetFileName(f)) : null;
        public void Save() => File.WriteAllText(Path.Combine(Dir, "cursores.json"), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Lee CUR y ANI para enseñarlos moviéndose.</summary>
    public static class CursorFile
    {
        public sealed class Frames { public List<BitmapSource> Pictures = new List<BitmapSource>(); public List<int> Milliseconds = new List<int>(); }

        /// <summary>Un CUR es un ICO con el punto activo en lugar de los colores.</summary>
        static byte[] AsIcon(byte[] cur)
        {
            if (cur.Length < 22 || cur[0] != 0 || (cur[2] != 1 && cur[2] != 2)) throw new InvalidDataException("no es un cursor");
            var d = (byte[])cur.Clone();
            if (d[2] == 2) { d[2] = 1; int n = d[4] | d[5] << 8; for (int i = 0; i < n && 22 + i * 16 <= d.Length; i++) { d[10 + i * 16] = 1; d[11 + i * 16] = 0; d[12 + i * 16] = 32; d[13 + i * 16] = 0; } }
            return d;
        }

        public static Frames Read(string path, int size, int most = 200)
        {
            var info = new FileInfo(path);
            if (info.Length > 40_000_000) throw new InvalidDataException("el cursor pesa demasiado");
            var d = File.ReadAllBytes(path);
            var r = new Frames();
            if (d.Length < 12 || Encoding.ASCII.GetString(d, 0, 4) != "RIFF") { r.Pictures.Add(Ico.LoadAt(AsIcon(d), size)); r.Milliseconds.Add(0); return r; }
            if (Encoding.ASCII.GetString(d, 8, 4) != "ACON") throw new InvalidDataException("no es un cursor animado");
            var frames = new List<byte[]>();
            int[] rates = null, order = null;
            int usual = 6;
            void Walk(int at, int end)
            {
                while (at + 8 <= end)
                {
                    string id = Encoding.ASCII.GetString(d, at, 4);
                    int len = BitConverter.ToInt32(d, at + 4);
                    if (len < 0 || at + 8L + len > end) len = end - at - 8;
                    int body = at + 8;
                    if (id == "LIST" && len >= 4) Walk(body + 4, body + len);
                    else if (id == "anih" && len >= 32) usual = Math.Clamp(BitConverter.ToInt32(d, body + 28), 1, 600);
                    else if (id == "rate") rates = Enumerable.Range(0, len / 4).Select(i => BitConverter.ToInt32(d, body + i * 4)).ToArray();
                    else if (id == "seq ") order = Enumerable.Range(0, len / 4).Select(i => BitConverter.ToInt32(d, body + i * 4)).ToArray();
                    else if (id == "icon" && frames.Count < most) frames.Add(d.AsSpan(body, len).ToArray());
                    at = body + len + (len & 1);
                }
            }
            Walk(12, d.Length);
            if (frames.Count == 0) throw new InvalidDataException("el cursor está vacío");
            var drawn = frames.Select(f => Ico.LoadAt(AsIcon(f), size)).ToList();
            var steps = order == null || order.Length == 0 ? Enumerable.Range(0, drawn.Count).ToArray() : order.Where(i => i >= 0 && i < drawn.Count).Take(most).ToArray();
            for (int i = 0; i < steps.Length; i++) { r.Pictures.Add(drawn[steps[i]]); r.Milliseconds.Add((rates != null && i < rates.Length ? Math.Clamp(rates[i], 1, 600) : usual) * 1000 / 60); }
            return r;
        }
    }

    public static class CursorPacks
    {
        const string Key = @"Control Panel\Cursors", Access = @"Software\Microsoft\Accessibility";
        static string BuiltIn => Path.Combine(AppContext.BaseDirectory, "Cursores");
        public static string Mine => Path.Combine(Path.GetDirectoryName(Packs.Mine), "Mis cursores");
        static string Active => Path.Combine(Engine.Home, "Cursores");

        public static List<CursorPack> All()
        {
            var list = new List<CursorPack>();
            foreach (var (root, fixedPack) in new[] { (BuiltIn, true), (Mine, false) })
                if (Directory.Exists(root))
                    foreach (var dir in Directory.GetDirectories(root).OrderBy(d => Path.GetFileName(d) == "PinkTara 3D" ? 0 : 1).ThenBy(d => d))
                    {
                        CursorPack p = null;
                        try { string j = Path.Combine(dir, "cursores.json"); if (File.Exists(j)) p = JsonSerializer.Deserialize<CursorPack>(File.ReadAllText(j)); }
                        catch (Exception ex) when (Packs.IsFileError(ex) || ex is JsonException) { }
                        if (p == null) p = Scan(dir);
                        p.Dir = dir;
                        p.ReadOnly = fixedPack;
                        p.Files ??= new Dictionary<string, string>();
                        if (string.IsNullOrWhiteSpace(p.Name)) p.Name = Path.GetFileName(dir);
                        if (p.Files.Count > 0) list.Add(p);
                    }
            return list;
        }

        /// <summary>Saca qué es cada cursor: primero del .inf que traen casi todos los packs y, si no, por el nombre.</summary>
        static CursorPack Scan(string dir)
        {
            var p = new CursorPack { Name = Path.GetFileName(dir), Dir = dir };
            var files = Directory.GetFiles(dir).Where(IsCursor).Select(Path.GetFileName).ToList();
            foreach (var inf in Directory.GetFiles(dir, "*.inf"))
                foreach (var line in File.ReadAllLines(inf))
                {
                    var kv = line.Split(new[] { '=' }, 2);
                    if (kv.Length != 2) continue;
                    string value = Path.GetFileName(kv[1].Trim().Trim('"').Trim()), key = kv[0].Trim().ToLowerInvariant();
                    var role = CursorRole.All.FirstOrDefault(r => r.Inf == key || r.Id.Equals(key, StringComparison.OrdinalIgnoreCase) || (key == "hand" && r.Id == "Hand") || (key == "unavailable" && r.Id == "No"));
                    string real = files.FirstOrDefault(f => f.Equals(value, StringComparison.OrdinalIgnoreCase));
                    if (role != null && real != null) p.Files.TryAdd(role.Id, real);
                }
            foreach (var f in files.Where(f => !p.Files.ContainsValue(f)))
                if (CursorRole.Guess(f) is CursorRole r) p.Files.TryAdd(r.Id, f);
            return p;
        }

        static bool IsCursor(string f) => Path.GetExtension(f).ToLowerInvariant() is ".cur" or ".ani";

        public static CursorPack Create(string name)
        {
            string stem = string.Concat((name ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim('.', ' ');
            if (stem.Length == 0) stem = "Mis cursores";
            if (stem.Length > 60) stem = stem[..60];
            string dir = Path.Combine(Mine, stem);
            for (int n = 2; Directory.Exists(dir); n++) dir = Path.Combine(Mine, stem + " " + n);
            Directory.CreateDirectory(dir);
            return new CursorPack { Name = Path.GetFileName(dir), Dir = dir };
        }

        public static CursorPack Copy(CursorPack from, string name)
        {
            var p = Create(name);
            foreach (var f in Directory.GetFiles(from.Dir).Where(IsCursor)) File.Copy(f, Path.Combine(p.Dir, Path.GetFileName(f)));
            p.Files = new Dictionary<string, string>(from.Files);
            p.Save();
            return p;
        }

        /// <summary>De un ZIP, una carpeta o cursores sueltos. De dentro de un ZIP solo se coge el nombre, nunca la ruta.</summary>
        public static CursorPack Import(string[] paths)
        {
            var p = Create(Path.GetFileNameWithoutExtension(paths[0].TrimEnd('\\', '/')));
            int count = 0;
            void Put(string name, Func<Stream> open)
            {
                if (count++ > 300) return;
                name = Path.GetFileName(name);
                string to = Path.Combine(p.Dir, name);
                if (File.Exists(to)) return;
                using (var s = open())
                using (var f = File.Create(to)) { var b = new byte[81920]; int n; long t = 0; while ((n = s.Read(b, 0, b.Length)) > 0 && (t += n) < 40_000_000) f.Write(b, 0, n); }
                if (!IsCursor(to)) return;
                try { CursorFile.Read(to, 32, 1); }
                catch (Exception ex) when (Engine.IsError(ex) || ex is InvalidDataException || ex is FileFormatException || ex is OverflowException) { File.Delete(to); }
            }
            bool Wanted(string n) => IsCursor(n) || Path.GetExtension(n).ToLowerInvariant() is ".inf" || Path.GetFileName(n) == "cursores.json";
            foreach (var path in paths)
                if (Directory.Exists(path)) foreach (var f in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 }).Where(Wanted)) Put(f, () => File.OpenRead(f));
                else if (Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase)) { using var zip = ZipFile.OpenRead(path); foreach (var e in zip.Entries.Where(e => e.Name.Length > 0 && Wanted(e.Name))) Put(e.Name, e.Open); }
                else if (Wanted(path)) Put(path, () => File.OpenRead(path));
            string json = Path.Combine(p.Dir, "cursores.json");
            Dictionary<string, string> listed = null;
            if (File.Exists(json)) { try { listed = JsonSerializer.Deserialize<CursorPack>(File.ReadAllText(json))?.Files; } catch (JsonException) { } File.Delete(json); }
            p.Files = Scan(p.Dir).Files;
            foreach (var (role, file) in listed ?? new Dictionary<string, string>()) if (CursorRole.All.Any(r => r.Id == role) && file != null && File.Exists(Path.Combine(p.Dir, Path.GetFileName(file)))) p.Files[role] = Path.GetFileName(file);
            if (!Directory.GetFiles(p.Dir).Any(IsCursor)) { Directory.Delete(p.Dir, true); return null; }
            foreach (var f in Directory.GetFiles(p.Dir, "*.inf")) File.Delete(f);
            p.Save();
            return p;
        }

        public static void Export(CursorPack p, string target)
        {
            string temp = target + ".nuevo";
            using (var zip = new ZipArchive(File.Create(temp), ZipArchiveMode.Create)) AddTo(zip, p, "");
            File.Move(temp, target, true);
        }

        public static void AddTo(ZipArchive zip, CursorPack p, string folder)
        {
            foreach (var f in p.Files.Values.Distinct()) if (File.Exists(Path.Combine(p.Dir, f))) zip.CreateEntryFromFile(Path.Combine(p.Dir, f), folder + f);
            using var w = new StreamWriter(zip.CreateEntry(folder + "cursores.json").Open());
            w.Write(JsonSerializer.Serialize(p));
        }

        // ---------- Poner ----------

        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint a, IntPtr b, uint flags);

        /// <summary>Que Windows vuelva a cargar los cursores, con el tamaño dado o el que haya.</summary>
        public static void Reload(int? size)
        {
            if (size == null) { using var root = Engine.Root("HKCU"); using var k = root.OpenSubKey(Key); size = k?.GetValue("CursorBaseSize") is int i ? i : 32; }
            SystemParametersInfo(0x57, 0, IntPtr.Zero, 0);                          // volver a leer los cursores
            SystemParametersInfo(0x2029, 0, (IntPtr)Math.Clamp(size.Value, 32, 256), 0);    // el tamaño, como hace Configuración
        }

        public static int Size() { using var root = Engine.Root("HKCU"); using var k = root.OpenSubKey(Key); return k?.GetValue("CursorBaseSize") is int i ? Math.Clamp(i, 32, 256) : 32; }

        public static void SetSize(int size)
        {
            var b = Look.Load();
            Look.Set(b, Look.Cursors, Key, "CursorBaseSize", size, RegistryValueKind.DWord);
            Look.Set(b, Look.Cursors, Access, "CursorSize", (size - 32) / 16 + 1, RegistryValueKind.DWord);
            Reload(size);
        }

        static readonly Dictionary<string, string> Aero = new Dictionary<string, string>
        {
            ["Arrow"] = "aero_arrow.cur", ["Help"] = "aero_helpsel.cur", ["AppStarting"] = "aero_working.ani", ["Wait"] = "aero_busy.ani", ["NWPen"] = "aero_pen.cur", ["No"] = "aero_unavail.cur", ["SizeNS"] = "aero_ns.cur", ["SizeWE"] = "aero_ew.cur",
            ["SizeNWSE"] = "aero_nwse.cur", ["SizeNESW"] = "aero_nesw.cur", ["SizeAll"] = "aero_move.cur", ["UpArrow"] = "aero_up.cur", ["Hand"] = "aero_link.cur", ["Pin"] = "aero_pin.cur", ["Person"] = "aero_person.cur"
        };
        /// <summary>El que trae Windows para cada sitio (texto y precisión van dentro del sistema: vacío).</summary>
        static string Usual(string role) => Aero.TryGetValue(role, out var f) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors", f)) ? @"%SystemRoot%\cursors\" + f : "";

        /// <summary>Los cursores con los que viene Windows, a tamaño normal.</summary>
        public static void Factory()
        {
            var b = Look.Load();
            foreach (var r in CursorRole.All) Look.Set(b, Look.Cursors, Key, r.Id, Usual(r.Id), RegistryValueKind.ExpandString);
            Look.Set(b, Look.Cursors, Key, "", "Windows Default", RegistryValueKind.String);
            Look.Set(b, Look.Cursors, Key, "Scheme Source", 2, RegistryValueKind.DWord);
            Look.Set(b, Look.Cursors, Access, "CursorType", 0, RegistryValueKind.DWord);
            SetSize(32);
        }

        /// <summary>Se copian a los datos de la app: así siguen funcionando aunque se mueva o borre el pack.</summary>
        public static void Apply(CursorPack p, int? size = null)
        {
            string dir = Path.Combine(Active, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            var b = Look.Load();
            foreach (var r in CursorRole.All)
            {
                string from = p.PathOf(r.Id), to = Usual(r.Id);
                if (from != null) { to = Path.Combine(dir, r.Id + Path.GetExtension(from).ToLowerInvariant()); File.Copy(from, to, true); }
                Look.Set(b, Look.Cursors, Key, r.Id, to, RegistryValueKind.ExpandString);
            }
            Look.Set(b, Look.Cursors, Key, "", p.Name, RegistryValueKind.String);
            Look.Set(b, Look.Cursors, Key, "Scheme Source", 0, RegistryValueKind.DWord);
            Look.Set(b, Look.Cursors, Access, "CursorType", 0, RegistryValueKind.DWord);    // si no, Windows pinta el suyo encima
            if (size is int s) { SetSize(s); } else Reload(null);
            foreach (var d in Directory.GetDirectories(Active)) if (d != dir) try { Directory.Delete(d, true); } catch (Exception ex) when (Packs.IsFileError(ex)) { }
        }
    }
}
