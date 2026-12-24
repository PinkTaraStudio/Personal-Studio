using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IconStudio
{
    public sealed class PackIcon
    {
        public string Slot { get; set; }        // id del sitio, "app:..." para un programa, o null si está sin colocar
        public string File { get; set; }
        public string Png { get; set; }         // el PNG original, en la carpeta PNG del pack
        public string Name { get; set; }        // programa o nombre original
        public string[] Words { get; set; }     // solo programas: cómo reconocer sus accesos directos
    }

    public sealed class Pack
    {
        public string Name { get; set; }
        public string Author { get; set; }
        public List<PackIcon> Icons { get; set; } = new List<PackIcon>();
        [JsonIgnore] public string Dir { get; set; }
        [JsonIgnore] public bool ReadOnly { get; set; }

        public PackIcon Get(string slot) => Icons.FirstOrDefault(i => i.Slot == slot);
        public string PathOf(PackIcon icon) => Path.Combine(Dir, Path.GetFileName(icon.File));
        public string PngOf(PackIcon icon) => string.IsNullOrEmpty(icon.Png) ? null : Path.Combine(Dir, "PNG", Path.GetFileName(icon.Png));
        public byte[] Read(PackIcon icon) => File.ReadAllBytes(PathOf(icon));
        [JsonIgnore] public int Placed => Icons.Count(i => i.Slot != null);

        static readonly JsonSerializerOptions Format = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public void Save()
        {
            string path = Path.Combine(Dir, "pack.json"), temp = path + ".nuevo";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Format));
            File.Move(temp, path, true);
        }

        /// <summary>Guarda un icono en su sitio. slot = null lo deja sin colocar.</summary>
        public PackIcon Put(string slot, string name, byte[] ico, string[] words = null, byte[] png = null)
        {
            var old = slot == null ? null : Get(slot);
            string stem = Slots.Plain(slot ?? name);
            if (stem.Length == 0) stem = "icono";
            if (stem.Length > 60) stem = stem[..60];
            string file = stem + ".ico";
            // Nombre nuevo si ya existe: así no se pisa otro icono.
            for (int n = 2; File.Exists(Path.Combine(Dir, file)); n++) file = stem + "_" + n + ".ico";
            File.WriteAllBytes(Path.Combine(Dir, file), ico);
            var icon = new PackIcon { Slot = slot, File = file, Name = name, Words = words ?? old?.Words };
            if (png != null)
            {
                Directory.CreateDirectory(Path.Combine(Dir, "PNG"));
                icon.Png = Path.ChangeExtension(file, ".png");
                File.WriteAllBytes(PngOf(icon), png);
            }
            if (old != null) { icon.Name = old.Name; Remove(old); }
            Icons.Add(icon);
            return icon;
        }

        public void Remove(PackIcon icon)
        {
            Icons.Remove(icon);
            if (Icons.Any(i => i.File == icon.File)) return;
            try { File.Delete(PathOf(icon)); if (PngOf(icon) != null) File.Delete(PngOf(icon)); } catch (Exception ex) when (Packs.IsFileError(ex)) { }
        }

        public void ExportZip(string target)
        {
            string temp = target + ".nuevo";
            using (var zip = new ZipArchive(File.Create(temp), ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(Path.Combine(Dir, "pack.json"), "pack.json");
                foreach (var i in Icons.GroupBy(i => i.File).Select(g => g.First())) {
                    zip.CreateEntryFromFile(PathOf(i), Path.GetFileName(i.File));
                    if (PngOf(i) != null && File.Exists(PngOf(i))) zip.CreateEntryFromFile(PngOf(i), "PNG/" + Path.GetFileName(i.Png));
                }
            }
            File.Move(temp, target, true);
        }

        public static Pack Load(string dir)
        {
            try
            {
                string path = Path.Combine(dir, "pack.json");
                if (!File.Exists(path)) return null;
                var p = JsonSerializer.Deserialize<Pack>(File.ReadAllText(path));
                p.Dir = dir;
                p.Icons ??= new List<PackIcon>();
                p.Icons.RemoveAll(i => string.IsNullOrEmpty(i.File) || !File.Exists(p.PathOf(i)));
                if (string.IsNullOrWhiteSpace(p.Name)) p.Name = Path.GetFileName(dir);
                return p;
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is JsonException) { return null; }
        }
    }

    public sealed class ImportResult
    {
        public Pack Pack;
        public int Placed, Loose;
        public List<string> Failed = new List<string>();
    }

    /// <summary>Los packs guardados: el que viene con la app y los tuyos.</summary>
    public static class Packs
    {
        public static bool IsFileError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException;

        public static string BuiltIn => Path.Combine(AppContext.BaseDirectory, "Packs");
        static string _mine;

        /// <summary>Junto al programa (portable). Si Windows no deja escribir ahí, en los datos del usuario.</summary>
        public static string Mine
        {
            get
            {
                if (_mine != null) return _mine;
                foreach (var dir in new[] { Path.Combine(AppContext.BaseDirectory, "Mis packs"), Path.Combine(Engine.Home, "Mis packs") })
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        string probe = Path.Combine(dir, ".prueba");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        return _mine = dir;
                    }
                    catch (Exception ex) when (IsFileError(ex)) { }
                }
                return _mine = Path.Combine(Engine.Home, "Mis packs");
            }
        }

        public static List<Pack> All()
        {
            var list = new List<Pack>();
            foreach (var (root, fixedPack) in new[] { (BuiltIn, true), (Mine, false), (Path.Combine(Engine.Home, "Mis packs"), false) })
            {
                if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.GetDirectories(root).OrderBy(d => Path.GetFileName(d) == "PinkTara 3D" ? 0 : 1).ThenBy(d => d))
                {
                    if (list.Any(p => string.Equals(p.Dir, dir, StringComparison.OrdinalIgnoreCase))) continue;
                    var pack = Pack.Load(dir);
                    if (pack != null) { pack.ReadOnly = fixedPack; list.Add(pack); }
                }
            }
            return list;
        }

        public static Pack Create(string name)
        {
            string stem = string.Concat((name ?? "").Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim('.', ' ');
            if (stem.Length == 0) stem = "Mi pack";
            if (stem.Length > 60) stem = stem[..60];
            string dir = Path.Combine(Mine, stem);
            for (int n = 2; Directory.Exists(dir); n++) dir = Path.Combine(Mine, stem + " " + n);
            Directory.CreateDirectory(dir);
            var p = new Pack { Name = Path.GetFileName(dir), Dir = dir };
            p.Save();
            return p;
        }

        public static Pack Copy(Pack from, string name)
        {
            var p = Create(name);
            p.Author = from.Author;
            foreach (var i in from.Icons)
            {
                File.Copy(from.PathOf(i), Path.Combine(p.Dir, Path.GetFileName(i.File)), true);
                var copy = new PackIcon { Slot = i.Slot, File = i.File, Png = i.Png, Name = i.Name, Words = i.Words };
                if (from.PngOf(i) != null && File.Exists(from.PngOf(i)))
                {
                    Directory.CreateDirectory(Path.Combine(p.Dir, "PNG"));
                    File.Copy(from.PngOf(i), p.PngOf(copy), true);
                }
                else copy.Png = null;
                p.Icons.Add(copy);
            }
            p.Save();
            return p;
        }

        public static void Delete(Pack p)
        {
            if (p.ReadOnly) return;
            Directory.Delete(p.Dir, true);
        }

        // ---------- Importar ----------

        const int MaxFiles = 4000;
        const long MaxFile = 25L * 1024 * 1024, MaxAll = 400L * 1024 * 1024;
        static bool IsImage(string name) => Path.GetExtension(name).ToLowerInvariant() is ".png" or ".ico";

        /// <summary>Junta imágenes de archivos, carpetas y ZIP. De un ZIP solo se usa el nombre, nunca su ruta.</summary>
        static IEnumerable<(string name, byte[] data)> Gather(IEnumerable<string> paths, List<string> failed)
        {
            int count = 0;
            long total = 0;
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    var files = Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 8 }).Where(IsImage).Take(MaxFiles).ToList();
                    foreach (var item in Gather(files, failed)) yield return item;
                }
                else if (IsImage(path))
                {
                    byte[] data = null;
                    try
                    {
                        if (new FileInfo(path).Length <= MaxFile) data = File.ReadAllBytes(path);
                        else failed.Add(L.F("{0}: pesa demasiado", Path.GetFileName(path)));
                    }
                    catch (Exception ex) when (IsFileError(ex)) { failed.Add(L.F("{0}: {1}", Path.GetFileName(path), ex.Message)); }
                    if (data != null) yield return (Path.GetFileNameWithoutExtension(path), data);
                }
                else if (string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    ZipArchive zip = null;
                    try { zip = ZipFile.OpenRead(path); }
                    catch (Exception ex) when (IsFileError(ex) || ex is InvalidDataException) { failed.Add(L.F("{0}: el ZIP no se puede leer", Path.GetFileName(path))); }
                    if (zip == null) continue;
                    using (zip)
                        foreach (var entry in zip.Entries)
                        {
                            if (entry.Name.Length == 0 || !IsImage(entry.Name) || entry.FullName.StartsWith("__MACOSX")) continue;
                            if (++count > MaxFiles || total > MaxAll) { failed.Add("El ZIP trae demasiadas imágenes: he cogido las primeras"); yield break; }
                            byte[] data = null;
                            try { data = ReadLimited(entry); }
                            catch (Exception ex) when (IsFileError(ex) || ex is InvalidDataException) { }
                            if (data == null) { failed.Add(L.F("{0}: no se puede leer", entry.Name)); continue; }
                            total += data.Length;
                            yield return (Path.GetFileNameWithoutExtension(entry.Name), data);
                        }
                }
                else failed.Add(L.F("{0}: solo ICO, PNG o ZIP", Path.GetFileName(path)));
            }
        }

        static byte[] ReadLimited(ZipArchiveEntry entry)
        {
            if (entry.Length > MaxFile) return null;
            using var s = entry.Open();
            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int n;
            while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
            {
                ms.Write(buffer, 0, n);
                if (ms.Length > MaxFile) return null;    // miente sobre su tamaño
            }
            return ms.ToArray();
        }

        /// <summary>Un pack exportado con esta app lleva dentro la lista de qué es cada icono.</summary>
        static Pack Manifest(string[] paths)
        {
            if (paths.Length != 1) return null;
            try
            {
                string text = null;
                if (Directory.Exists(paths[0])) { string f = Path.Combine(paths[0], "pack.json"); if (File.Exists(f)) text = File.ReadAllText(f); }
                else if (paths[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using var zip = ZipFile.OpenRead(paths[0]);
                    var e = zip.GetEntry("pack.json");
                    if (e != null && e.Length < 4_000_000) { var b = ReadLimited(e); if (b != null) text = new StreamReader(new MemoryStream(b)).ReadToEnd(); }
                }
                return text == null ? null : JsonSerializer.Deserialize<Pack>(text);
            }
            catch (Exception ex) when (IsFileError(ex) || ex is JsonException || ex is InvalidDataException) { return null; }
        }

        /// <summary>Mete imágenes en un pack: convierte, adivina para qué es cada una y deja aparte las que no conoce.</summary>
        public static ImportResult Import(string[] paths, Pack into, Action<string> tell = null)
        {
            var result = new ImportResult();
            var known = Manifest(paths);
            bool created = into == null;
            result.Pack = into ?? Create(known?.Name ?? (paths.Length == 1 ? Path.GetFileNameWithoutExtension(paths[0].TrimEnd('\\', '/')) : "Mi pack"));
            var taken = new HashSet<string>();
            // El mismo nombre en PNG y en ICO es un solo icono: se usa el ICO y se guarda el PNG al lado.
            var all = new List<(string name, byte[] ico, byte[] png)>();
            foreach (var (name, data) in Gather(paths, result.Failed))
            {
                bool isIco = Ico.IsIco(data);
                int same = all.FindIndex(a => string.Equals(a.name, name, StringComparison.OrdinalIgnoreCase) && (isIco ? a.ico : a.png) == null);
                if (same >= 0) all[same] = isIco ? (name, data, all[same].png) : (name, all[same].ico, data);
                else all.Add(isIco ? (name, data, null) : (name, null, data));
            }
            foreach (var (name, icoData, png) in all)
            {
                tell?.Invoke(name);
                try
                {
                    byte[] ico = Ico.Normalize(icoData ?? png);
                    var listed = known?.Icons?.FirstOrDefault(i => string.Equals(Path.GetFileNameWithoutExtension(i.File ?? ""), name, StringComparison.OrdinalIgnoreCase));
                    string slot = listed != null ? listed.Slot : Slots.Guess(name)?.Id;
                    if (slot != null && !slot.StartsWith("app:") && Slots.Find(slot) == null) slot = null;
                    if (slot != null && !taken.Add(slot)) slot = null;       // repetido: el segundo queda sin colocar
                    result.Pack.Put(slot, listed?.Name ?? name, ico, listed?.Words, png);
                    if (slot == null) result.Loose++; else result.Placed++;
                }
                catch (Exception ex) when (IsFileError(ex) || ex is FileFormatException || ex is InvalidDataException || ex is ArgumentException || ex is OverflowException || ex is System.Runtime.InteropServices.COMException)
                { result.Failed.Add(L.F("{0}: la imagen está estropeada", name)); }
            }
            if (created && result.Pack.Icons.Count == 0) { Directory.Delete(result.Pack.Dir, true); result.Pack = null; }
            else result.Pack.Save();
            return result;
        }
    }
}
