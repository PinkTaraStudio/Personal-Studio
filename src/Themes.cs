using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IconStudio
{
    /// <summary>Una combinación completa. Lo que está vacío no se toca al ponerla.</summary>
    public sealed class Theme
    {
        public string Name { get; set; }
        public string Icons { get; set; }
        public string Cursors { get; set; }
        public int? CursorSize { get; set; }
        public string Wall { get; set; }
        public int Fit { get; set; }
        public string Orb { get; set; }
        public Look.Paint Paint { get; set; }
        public string Widgets { get; set; }         // el estilo de los widgets
        [JsonIgnore] public string File;
        [JsonIgnore] public bool ReadOnly => File == null;
        public Theme Copy() { var t = (Theme)MemberwiseClone(); t.Paint = Paint?.Copy(); return t; }
    }

    public static class Themes
    {
        public static string Mine => Path.Combine(Path.GetDirectoryName(Packs.Mine), "Mis temas");
        const string Pink = "PinkTara 3D", Relax = "PinkTara Relax/", Shapes = "PinkTara 3D/";
        static Look.Paint P(string name, string color = null) { var p = Look.Palettes.First(x => x.Name == name).Copy(); if (color != null) p.Color = color; return p; }
        static Theme T(string name, string wall, string orb, Look.Paint paint) => new Theme { Name = name, Icons = Pink, Cursors = Pink, Wall = wall, Orb = orb, Paint = paint };

        public static readonly Theme[] Official =
        {
            T("PinkTara 3D Pastel Collection", Shapes + "Lluvia de formas", "Boton Huellita", P("Kawaii Rainbow")),
            T("Zen Pastel", Relax + "Piedras zen", "Boton Flor multicolor", P("Zen Pastel")),
            T("Luna en calma", Relax + "Luna en calma", "Boton Estrella", P("Zen Pastel", "#B48BD0")),
            T("Kawaii", Shapes + "Pastel claro", "Boton Corazon", P("Rosa pastel")),
            T("Rosa 3D", Relax + "Arcos al calor", "Boton Corazon", P("Kawaii Rainbow", "#E8709F")),
            T("HiperCristal", Shapes + "HiperCristal", "Boton Estrella", P("HiperCristal")),
            T("Atardecer lento", Relax + "Atardecer lento", "Boton Flor multicolor", P("Zen Pastel", "#A07CC8")),
            T("Brisa menta", Relax + "Brisa menta", "Boton Huellita", P("HiperCristal", "#4FB79C")),
            T("Gaming Neon", Relax + "Aro de luz", "Boton Estrella", P("Gaming Neon")),
            T("Minimal Light", Relax + "Seda clara", "Boton Flor multicolor", P("Minimal Light")),
        };

        /// <summary>Una colección: todo con el mismo nombre. Se puede mezclar con piezas de otras.</summary>
        static Theme Set(string name, string wall) => new Theme { Name = name, Icons = name, Cursors = name, Wall = name + "/" + wall, Orb = "Boton " + name, Paint = P(name), Widgets = name };
        public static readonly Theme[] Collections =
        {
            new Theme { Name = "PinkTara 3D", Icons = Pink, Cursors = Pink, Wall = Shapes + "Lluvia de formas", Orb = "Boton Huellita", Paint = P("Kawaii Rainbow"), Widgets = Pink },
            Set("Black & White", "Seda blanca"),
            Set("Red Flame", "Brasas"),
            Set("Orange Sunset", "Colinas al atardecer"),
            Set("Ocean Blue", "Bajo el mar"),
            Set("Jade Green", "Valle verde"),
            Set("Galaxy Dream", "Planeta violeta"),
            Set("Rose Floral", "Flores en la sombra"),
            Set("Pastel Rainbow", "Arcos pastel"),
            Set("Cyberpunk Neon", "Ciudad neon"),
            Set("Ruby Noir", "Setas y mariquitas"),
            Set("Sapphire Noir", "Ballenas de noche"),
            Set("Emerald Noir", "Ranitas en el estanque"),
            Set("Sky Noir", "Nubes dormilonas"),
            Set("Honey Bee", "Tarro de miel"),
            Set("Pastel Pink", "Colinas rositas"),
            Set("Cherry Blossom", "Cerezo en flor"),
            Set("Butterfly Glow", "Mariposas de luz"),
            Set("Strawberry Milk", "Batido de fresa"),
            Set("Midnight Moon", "Luna de plata colgada"),
            Set("Cozy Matcha", "Gatitos y matcha"),
            Set("Crystal Luxury", "Diamantes"),
            Set("Cozy Autumn", "Tarde de hojas"),
            Set("Christmas Magic", "Arbol de Navidad"),
            Set("Halloween Night", "Calabazas y fantasmas"),
            Set("Valentine Love", "Corazones"),
            Set("Summer Vibes", "Playa de helado"),
            Set("Winter Snow", "Nieve y pinguinos"),
            new Theme { Name = "Neon Heart", Icons = "Butterfly Glow", Cursors = "Butterfly Glow", Wall = "Neon Heart/Corazon neon", Orb = "Boton Butterfly Glow", Paint = P("Butterfly Glow"), Widgets = "Butterfly Glow" },
            new Theme { Name = "Cyber Kitty", Icons = "Cyberpunk Neon", Cursors = "Cyberpunk Neon", Wall = "Cyberpunk Neon/Gatito robot", Orb = "Boton Cyberpunk Neon", Paint = P("Cyberpunk Neon"), Widgets = "Cyberpunk Neon" },
            Set("Cartoon Candy", "Nubes de fresa"),
            Set("Cartoon Sky", "Nubes azules"),
            Set("Cartoon Grape", "Nubes de uva"),
            Set("Cartoon Peach", "Nubes naranjas"),
        };

        /// <summary>Cómo se agrupan en la página.</summary>
        public static readonly (string name, string[] sets)[] Groups =
        {
            ("Negro con color", new[] { "Ruby Noir", "Sapphire Noir", "Emerald Noir", "Sky Noir", "Honey Bee" }),
            ("Kawaii", new[] { "Pastel Pink", "Cherry Blossom", "Butterfly Glow", "Neon Heart", "Strawberry Milk", "Midnight Moon", "Cozy Matcha", "Crystal Luxury", "Cyber Kitty" }),
            ("Épocas del año", new[] { "Christmas Magic", "Winter Snow", "Valentine Love", "Summer Vibes", "Cozy Autumn", "Halloween Night" }),
        };

        public static List<Theme> All()
        {
            var list = new List<Theme>();
            if (Directory.Exists(Mine))
                foreach (var f in Directory.GetFiles(Mine, "*.json").OrderByDescending(System.IO.File.GetLastWriteTimeUtc))
                    try { var t = JsonSerializer.Deserialize<Theme>(System.IO.File.ReadAllText(f)); if (t == null) continue; t.File = f; t.Name ??= Path.GetFileNameWithoutExtension(f); list.Add(t); }
                    catch (Exception ex) when (Packs.IsFileError(ex) || ex is JsonException) { }
            var walls = Walls.All().Select(w => w.Key).ToHashSet();
            list.AddRange(Collections.Concat(Official).Where(t => walls.Contains(t.Wall)));
            return list;
        }

        static string Clean(string name) { string s = string.Concat((name ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim('.', ' '); return s.Length == 0 ? "Mi tema" : s.Length > 60 ? s[..60] : s; }

        public static Theme Save(Theme t, string name)
        {
            Directory.CreateDirectory(Mine);
            var c = t.Copy();
            c.Name = name;
            string stem = Clean(name), f = Path.Combine(Mine, stem + ".json");
            for (int n = 2; System.IO.File.Exists(f); n++) f = Path.Combine(Mine, stem + " " + n + ".json");
            System.IO.File.WriteAllText(f, JsonSerializer.Serialize(c, new JsonSerializerOptions { WriteIndented = true }));
            c.File = f;
            return c;
        }

        static bool IsLight(Wall w) => w.Name.Contains("clar", StringComparison.OrdinalIgnoreCase);

        /// <summary>Una combinación al azar que pega: fondo claro con colores claros, y oscuro con oscuros.</summary>
        public static Theme Random(List<Pack> packs, List<CursorPack> cursors, List<Wall> walls, List<string> orbs, string notThis)
        {
            var r = System.Random.Shared;
            T Any<T>(List<T> l) => l.Count == 0 ? default : l[r.Next(l.Count)];
            var wall = Any(walls.Where(w => w.Key != notThis).ToList()) ?? Any(walls);
            var paint = Any(Look.Palettes.Where(p => wall == null || p.Dark != IsLight(wall) || p.Name == wall.Collection).ToList());
            return new Theme { Name = "Al azar", Icons = Any(packs.Where(p => p.Placed > 0).ToList())?.Name, Cursors = Any(cursors)?.Name, Wall = wall?.Key, Orb = Any(orbs), Paint = paint?.Copy(), Widgets = Any(WidgetLook.Styles.Select(x => x.Name).ToList()) };
        }

        // ---------- Un solo archivo para llevarlo a otro PC ----------

        public static void Export(Theme t, List<Pack> packs, List<CursorPack> cursors, List<Wall> walls, string orbDir, string target)
        {
            string temp = target + ".nuevo", inner = null;
            try
            {
                using (var zip = new ZipArchive(System.IO.File.Create(temp), ZipArchiveMode.Create))
                {
                    using (var w = new StreamWriter(zip.CreateEntry("tema.json").Open())) w.Write(JsonSerializer.Serialize(t));
                    if (packs.FirstOrDefault(p => p.Name == t.Icons) is Pack pack)
                    {
                        inner = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
                        pack.ExportZip(inner);
                        zip.CreateEntryFromFile(inner, "iconos.zip", CompressionLevel.NoCompression);
                    }
                    if (cursors.FirstOrDefault(c => c.Name == t.Cursors) is CursorPack cur) CursorPacks.AddTo(zip, cur, "Cursores/");
                    if (walls.FirstOrDefault(w => w.Key == t.Wall) is Wall wall) foreach (var f in wall.Files) zip.CreateEntryFromFile(f.file, "Fondos/" + (wall.Files.Count == 1 ? "" : f.w + "x" + f.h + "/") + Path.GetFileName(f.file), CompressionLevel.NoCompression);
                    if (t.Orb != null) foreach (var f in new[] { t.Orb + ".png", t.Orb + " grande.png" }) if (System.IO.File.Exists(Path.Combine(orbDir, f))) zip.CreateEntryFromFile(Path.Combine(orbDir, f), "Botones/" + f);
                }
                System.IO.File.Move(temp, target, true);
            }
            finally { if (inner != null && System.IO.File.Exists(inner)) System.IO.File.Delete(inner); }
        }

        /// <summary>Solo se cogen los archivos conocidos, por su nombre: nada de dentro decide dónde se guarda.</summary>
        public static Theme Import(string file, string orbDir)
        {
            string temp = Path.Combine(Path.GetTempPath(), "PersonalStudio-" + Path.GetRandomFileName());
            Directory.CreateDirectory(temp);
            try
            {
                using var zip = ZipFile.OpenRead(file);
                var card = zip.GetEntry("tema.json") ?? throw new InvalidDataException("Ese ZIP no es un tema de Personal Studio. Si es de iconos o cursores, impórtalo en su sección.");
                if (card.Length > 200_000) throw new InvalidDataException("El tema está estropeado.");
                Theme t;
                using (var r = new StreamReader(card.Open())) t = JsonSerializer.Deserialize<Theme>(r.ReadToEnd());
                if (t == null) throw new InvalidDataException("El tema está estropeado.");
                string Out(ZipArchiveEntry e, string dir)
                {
                    if (e.Length > 400_000_000) throw new InvalidDataException("Hay un archivo demasiado grande dentro.");
                    Directory.CreateDirectory(dir);
                    string to = Path.Combine(dir, Path.GetFileName(e.Name));
                    e.ExtractToFile(to, true);
                    return to;
                }
                List<ZipArchiveEntry> In(string folder) => zip.Entries.Where(e => e.Name.Length > 0 && e.FullName.StartsWith(folder)).Take(400).ToList();

                if (zip.GetEntry("iconos.zip") is ZipArchiveEntry icons && !Packs.All().Any(p => p.Name == t.Icons)) t.Icons = Packs.Import(new[] { Out(icons, temp) }, null).Pack?.Name;
                var cur = In("Cursores/");
                if (cur.Count > 0 && !CursorPacks.All().Any(p => p.Name == t.Cursors))
                {
                    string dir = Path.Combine(temp, Clean(t.Cursors));
                    foreach (var e in cur) Out(e, dir);
                    t.Cursors = CursorPacks.Import(new[] { dir })?.Name;
                }
                var walls = In("Fondos/");
                if (walls.Count > 0 && !Walls.All().Any(w => w.Key == t.Wall))
                {
                    string set = Clean(t.Name), name = null;
                    foreach (var e in walls.Where(e => Walls.Types.Contains(Path.GetExtension(e.Name).ToLowerInvariant())))
                    {
                        var size = e.FullName.Split('/')[1].Split('x');
                        bool sized = size.Length == 2 && int.TryParse(size[0], out _) && int.TryParse(size[1], out _);
                        string to = Out(e, sized ? Path.Combine(Walls.Mine, set, int.Parse(size[0]) + "x" + int.Parse(size[1])) : Walls.Mine);
                        try { Walls.Picture(to, 64); } catch (Exception ex) when (Packs.IsFileError(ex) || ex is FileFormatException || ex is InvalidOperationException) { System.IO.File.Delete(to); continue; }
                        name = (sized ? set : "Mis fondos") + "/" + Path.GetFileNameWithoutExtension(to);
                    }
                    t.Wall = name;
                }
                foreach (var e in In("Botones/").Where(e => e.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))) if (!System.IO.File.Exists(Path.Combine(orbDir, Path.GetFileName(e.Name)))) Out(e, orbDir);
                if (t.Paint?.Color == null || !System.Text.RegularExpressions.Regex.IsMatch(t.Paint.Color, "^#[0-9A-Fa-f]{6}$")) t.Paint = null;
                return Save(t, string.IsNullOrWhiteSpace(t.Name) ? "Mi tema" : t.Name);
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception ex) when (Packs.IsFileError(ex)) { } }
        }
    }
}
