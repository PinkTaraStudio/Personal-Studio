using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;

namespace IconStudio
{
    /// <summary>Cómo se ve un widget. Todo se puede cambiar por separado.</summary>
    public sealed class WidgetLook
    {
        public string Name { get; set; }
        public string Fill { get; set; } = "#000000";
        public string Fill2 { get; set; } = "#000000";
        public double Solid { get; set; } = .6;         // 0 transparente, 1 opaco
        public double Blur { get; set; } = 18;          // del fondo de pantalla que queda debajo
        public string Edge { get; set; } = "#F9A8D4";
        public string Edge2 { get; set; } = "#C4B5FD";
        public double EdgeWidth { get; set; } = 1.2;
        public double Round { get; set; } = 20;
        public double Shadow { get; set; } = .5;
        public double Glow { get; set; } = .3;
        public string Accent { get; set; } = "#FDA4CF";
        public string Accent2 { get; set; } = "#C4A7FF";
        public string Ink { get; set; } = "#FFFFFF";
        public string Font { get; set; } = "Tahoma";
        public string Deco { get; set; } = "Mariposas";
        public WidgetLook Copy() => (WidgetLook)MemberwiseClone();

        static WidgetLook L(string name, string fill, string fill2, double solid, double blur, string edge, string edge2, string accent, string accent2, string deco, double glow = .3, string ink = "#FFFFFF") =>
            new WidgetLook { Name = name, Fill = fill, Fill2 = fill2, Solid = solid, Blur = blur, Edge = edge, Edge2 = edge2, Accent = accent, Accent2 = accent2, Deco = deco, Glow = glow, Ink = ink };

        static WidgetLook Neon() { var n = L("Cyberpunk Neon", "#07040F", "#0B0618", .84, 12, "#FF2BD0", "#19C8FF", "#FF5FDC", "#19C8FF", "Ninguno", 1); n.EdgeWidth = 2.2; n.Round = 18; return n; }

        /// <summary>Contorno gordito y sin cristal, como los iconos cartoon.</summary>
        static WidgetLook Toon(string name, string fill, string fill2, string ink, string accent, string accent2, string deco) =>
            new WidgetLook { Name = name, Fill = fill, Fill2 = fill2, Solid = 1, Blur = 0, Edge = ink, Edge2 = ink, EdgeWidth = 3, Round = 26, Shadow = .35, Glow = 0, Accent = accent, Accent2 = accent2, Ink = ink, Deco = deco };

        public static readonly WidgetLook[] Styles =
        {
            L("Glass", "#1A1024", "#120C1C", .42, 26, "#66FFFFFF", "#22FFFFFF", "#FDA4CF", "#C4A7FF", "Ninguno", 0),
            L("Aurora Glass", "#FFFFFF", "#C4A7FF", .13, 34, "#CCFFFFFF", "#55FFFFFF", "#FFC2DD", "#BFE4FF", "Estrellas", .15),
            L("Negro puro", "#000000", "#000000", 1, 0, "#3A3A3A", "#2A2A2A", "#FDA4CF", "#C4A7FF", "Ninguno", 0),
            L("Pastel", "#FFE9F4", "#E9E2FF", .92, 0, "#FFFFFF", "#FFD3E8", "#E0679F", "#8F78D8", "Flores", 0, "#4A3350"),
            L("Multicolor", "#0A0810", "#0A0810", .82, 12, "#FDA4CF", "#8FD3FF", "#FDA4CF", "#8FD3FF", "Corazones", .35),
            L("PinkTara 3D", "#2A0A20", "#12061A", .62, 20, "#FF7AB8", "#C4A7FF", "#FF8CC6", "#C4A7FF", "Mariposas", .5),
            L("Black & White", "#000000", "#141416", .86, 8, "#DDDDE2", "#55555C", "#FFFFFF", "#9A9AA4", "Ninguno", 0),
            L("Red Flame", "#1C0305", "#0A0102", .74, 14, "#FF4A3D", "#8F0C14", "#FF5A4A", "#FFB02E", "Ninguno", .45),
            L("Orange Sunset", "#2E0F05", "#2A0820", .62, 20, "#FFA14A", "#E0457B", "#FFB36B", "#FF8A8A", "Ninguno", .35),
            L("Ocean Blue", "#03112B", "#04203F", .62, 22, "#45B4F5", "#2FD0E6", "#7CC8FA", "#7FF0E6", "Ninguno", .3),
            L("Jade Green", "#04200F", "#06281C", .62, 20, "#55CF92", "#A6DD5C", "#8AE3B4", "#F2D36B", "Flores", .25),
            L("Galaxy Dream", "#0F0430", "#1A0A45", .62, 20, "#A884FF", "#5FA8FF", "#C9B0FF", "#FFD86B", "Lunas", .4),
            L("Rose Floral", "#28060F", "#1A0509", .64, 18, "#E0869C", "#E9B872", "#F0A8B8", "#E9B872", "Flores", .2),
            L("Pastel Rainbow", "#17121F", "#1B1530", .68, 18, "#FFC2DD", "#A4F0C8", "#FFB3D6", "#A4F0C8", "Estrellas", .3),
            Neon(),
            L("Ruby Noir", "#0D0B0F", "#380A11", .66, 20, "#FF5A66", "#FFC2BE", "#FF5A66", "#FFC2BE", "Ninguno", .3),
            L("Sapphire Noir", "#060A14", "#081636", .66, 20, "#6FACFF", "#CFE4FF", "#6FACFF", "#CFE4FF", "Estrellas", .3),
            L("Emerald Noir", "#06100A", "#082716", .66, 20, "#6FE09A", "#D2F7B8", "#6FE09A", "#D2F7B8", "Ninguno", .3),
            L("Sky Noir", "#070D12", "#103449", .66, 20, "#8FDCFF", "#FFE9A0", "#8FDCFF", "#FFE9A0", "Estrellas", .3),
            L("Honey Bee", "#120C04", "#4E2D05", .66, 20, "#FFC13A", "#FFE59A", "#FFC13A", "#FFE59A", "Flores", .3),
            L("Pastel Pink", "#FFF3F8", "#FFDCEA", .8, 16, "#FFFFFF", "#FFC4DC", "#D9649A", "#B98AE0", "Corazones", 0, "#5A2A45"),
            L("Cherry Blossom", "#3A1626", "#662641", .66, 20, "#FF9FC2", "#FFD9E6", "#FF9FC2", "#FFD9E6", "Flores", .3),
            L("Butterfly Glow", "#0D0720", "#1F0E4A", .66, 20, "#FF8FE0", "#8FB8FF", "#FF8FE0", "#8FB8FF", "Mariposas", .3),
            L("Strawberry Milk", "#3A0F18", "#661525", .66, 20, "#FF8FA2", "#FFE3D2", "#FF8FA2", "#FFE3D2", "Corazones", .3),
            L("Midnight Moon", "#060608", "#0B0C10", .66, 20, "#E2E5F2", "#A9AFC8", "#E2E5F2", "#A9AFC8", "Lunas", .3),
            L("Cozy Matcha", "#1C2A12", "#2B421B", .66, 20, "#BFE08A", "#F6E3B0", "#BFE08A", "#F6E3B0", "Flores", .3),
            L("Crystal Luxury", "#12101F", "#2E2751", .66, 20, "#D9C8FF", "#B8F0FF", "#D9C8FF", "#B8F0FF", "Estrellas", .3),
            L("Cozy Autumn", "#2A1208", "#4A1C0B", .66, 20, "#FFAA5A", "#FFDF9A", "#FFAA5A", "#FFDF9A", "Ninguno", .3),
            L("Christmas Magic", "#14100E", "#3C0F12", .66, 20, "#FF7A7F", "#8FE0AC", "#FF7A7F", "#8FE0AC", "Estrellas", .3),
            L("Halloween Night", "#120A1C", "#1D0E34", .66, 20, "#FFA23F", "#C79AFF", "#FFA23F", "#C79AFF", "Lunas", .3),
            L("Valentine Love", "#300816", "#540A22", .66, 20, "#FF7FA2", "#FFC9D6", "#FF7FA2", "#FFC9D6", "Corazones", .3),
            L("Summer Vibes", "#123A4A", "#5E3C52", .66, 20, "#FFD25A", "#5FE0F0", "#FFD25A", "#5FE0F0", "Flores", .3),
            L("Winter Snow", "#0A1828", "#122E4D", .66, 20, "#A8DCFF", "#FFFFFF", "#A8DCFF", "#FFFFFF", "Estrellas", .3),
            Toon("Cartoon Candy", "#FFF3F8", "#FFD3E6", "#3A1836", "#E2437F", "#9B5DE0", "Corazones"),
            Toon("Cartoon Sky", "#F4FBFF", "#C9EAFF", "#1B2450", "#2B74D9", "#D9568F", "Estrellas"),
            Toon("Cartoon Grape", "#FAF5FF", "#DCC9FF", "#2A1650", "#6A3FC4", "#C8468C", "Corazones"),
            Toon("Cartoon Peach", "#FFF7EF", "#FFD9BF", "#4A1D1A", "#D9552C", "#D0468A", "Flores"),
        };
        public static WidgetLook Of(string name) => (Styles.FirstOrDefault(s => s.Name == name) ?? Styles[0]).Copy();
        public static readonly string[] Decos = { "Ninguno", "Mariposas", "Corazones", "Estrellas", "Flores", "Lunas" };
        public static readonly string[] Fonts = { "Tahoma", "Segoe UI", "Bahnschrift", "Century Gothic", "Segoe Print", "Segoe Script", "Comic Sans MS", "Georgia", "Gabriola", "Consolas" };
    }

    public sealed class WidgetLine
    {
        public string Text { get; set; }
        public bool Done { get; set; }
        public DateTime? When { get; set; }
        public bool Told { get; set; }                                      // ya ha avisado
        public HashSet<string> Days { get; set; } = new HashSet<string>();  // hábitos: días hechos
    }

    public sealed class WidgetItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public bool Locked { get; set; }
        public WidgetLook Look { get; set; }                                // null = el de todos
        public Dictionary<string, string> Set { get; set; } = new Dictionary<string, string>();
        public List<WidgetLine> Lines { get; set; } = new List<WidgetLine>();
        public string Get(string k, string usual = "") => Set.TryGetValue(k, out var v) && !string.IsNullOrEmpty(v) ? v : usual;
    }

    public sealed class WidgetSetup { public WidgetLook Look { get; set; } public List<WidgetItem> Items { get; set; } = new List<WidgetItem>(); }

    public sealed class WidgetFile
    {
        public bool On { get; set; }                // apagados hasta que la persona los encienda
        public bool Editing { get; set; }
        public bool Grid { get; set; } = true;      // a pasos fijos, para que queden alineados
        public bool Free { get; set; }              // modo libre: donde se suelten, aunque se pisen
        public bool Moving { get; set; } = true;    // las animaciones
        public bool Saver { get; set; }             // bajo consumo: la mitad de dibujos por segundo
        public bool Calm { get; set; } = true;      // quietas mientras hay un juego o vídeo a pantalla completa
        public WidgetLook Look { get; set; } = WidgetLook.Of("PinkTara 3D");
        public List<WidgetItem> Items { get; set; } = new List<WidgetItem>();
        public Dictionary<string, WidgetSetup> Saved { get; set; } = new Dictionary<string, WidgetSetup>();
    }

    public sealed class WidgetKind
    {
        public string Id, Name, Note, Group;
        public static readonly string[] Groups = { "Todos", "Hora", "Organizar", "PC", "Accesos", "Decorado" };
        public double W, H;
        public Action<WidgetItem> Start;
        static readonly string Day = DateTime.Today.ToString("yyyy-MM-dd");

        public static readonly WidgetKind[] All =
        {
            new WidgetKind { Id = "reloj", Group = "Hora", Name = "Reloj", Note = "Hora grande y fecha", W = 330, H = 150 },
            new WidgetKind { Id = "agujas", Group = "Hora", Name = "Reloj de agujas", Note = "Redondo", W = 180, H = 180 },
            new WidgetKind { Id = "calendario", Group = "Hora", Name = "Calendario", Note = "El mes, con flechas", W = 280, H = 260 },
            new WidgetKind { Id = "tiempo", Group = "Hora", Name = "El tiempo", Note = "Escribe tu ciudad", W = 280, H = 150 },
            new WidgetKind { Id = "notas", Group = "Organizar", Name = "Notas", Note = "Escribe encima", W = 260, H = 210, Start = w => w.Set["texto"] = "Escribe aquí tus notas…" },
            new WidgetKind { Id = "tareas", Group = "Organizar", Name = "Tareas", Note = "Para ir tachando", W = 270, H = 250, Start = w => { foreach (var t in new[] { "Regar las plantas", "Contestar correos", "Ordenar el escritorio" }) w.Lines.Add(new WidgetLine { Text = t }); } },
            new WidgetKind { Id = "avisos", Group = "Organizar", Name = "Recordatorios", Note = "Con hora y sonido", W = 290, H = 190 },
            new WidgetKind { Id = "fotos", Group = "Decorado", Name = "Fotos", Note = "Una o una carpeta, con su nombre", W = 240, H = 240 },
            new WidgetKind { Id = "frase", Group = "Decorado", Name = "Frase", Note = "La tuya", W = 320, H = 120, Start = w => w.Set["texto"] = "Hoy va a ser un día bonito" },
            new WidgetKind { Id = "cuenta", Group = "Hora", Name = "Cuenta atrás", Note = "Días que faltan", W = 270, H = 130, Start = w => { w.Set["texto"] = "Año nuevo"; w.Set["dia"] = new DateTime(DateTime.Today.Year + 1, 1, 1).ToString("yyyy-MM-dd"); } },
            new WidgetKind { Id = "habitos", Group = "Organizar", Name = "Hábitos", Note = "Un punto por cada día de la semana", W = 330, H = 220, Start = w => { foreach (var t in new[] { "Beber agua", "Leer un rato", "Estirar", "Tiempo para mí" }) w.Lines.Add(new WidgetLine { Text = t }); } },
            new WidgetKind { Id = "pc", Group = "PC", Name = "Tu PC", Note = "Procesador, memoria y discos", W = 280, H = 210 },
            new WidgetKind { Id = "accesos", Group = "Accesos", Name = "Accesos", Note = "Tus programas a un clic", W = 330, H = 110 },
            new WidgetKind { Id = "spotify", Group = "Accesos", Name = "Mi música", Note = "Solo un botón que lo abre", W = 210, H = 70 },
            new WidgetKind { Id = "pomodoro", Group = "Organizar", Name = "Pomodoro", Note = "Concentración y descansos", W = 240, H = 240 },
            new WidgetKind { Id = "crono", Group = "Hora", Name = "Cronómetro", Note = "Y temporizador con alarma", W = 290, H = 170 },
            new WidgetKind { Id = "agenda", Group = "Organizar", Name = "Agenda", Note = "Tus citas de hoy y mañana", W = 300, H = 250 },
            new WidgetKind { Id = "agua", Group = "Organizar", Name = "Agua", Note = "Un vasito por pulsación", W = 310, H = 130 },
            new WidgetKind { Id = "animo", Group = "Organizar", Name = "Estado de ánimo", Note = "Una carita cada día", W = 310, H = 200 },
            new WidgetKind { Id = "luna", Group = "Hora", Name = "Luna", Note = "La de hoy y las próximas", W = 290, H = 220 },
            new WidgetKind { Id = "sol", Group = "Hora", Name = "Amanecer y atardecer", Note = "Escribe tu ciudad", W = 290, H = 190 },
            new WidgetKind { Id = "mundo", Group = "Hora", Name = "Reloj mundial", Note = "Las ciudades que quieras", W = 270, H = 230, Start = w => { foreach (var t in new[] { "Nueva York", "Tokio", "Ciudad de México" }) w.Lines.Add(new WidgetLine { Text = t }); } },
            new WidgetKind { Id = "bateria", Group = "PC", Name = "Batería", Note = "Portátil, Bluetooth y mandos", W = 300, H = 150 },
            new WidgetKind { Id = "discos", Group = "PC", Name = "Discos", Note = "Una barra por cada uno", W = 300, H = 210 },
            new WidgetKind { Id = "internet", Group = "PC", Name = "Internet", Note = "Bajada y subida al momento", W = 290, H = 160 },
            new WidgetKind { Id = "calculadora", Group = "PC", Name = "Calculadora", Note = "Con ratón o teclado", W = 250, H = 330 },
            new WidgetKind { Id = "webs", Group = "Accesos", Name = "Webs favoritas", Note = "A un clic", W = 320, H = 140 },
            new WidgetKind { Id = "carpetas", Group = "Accesos", Name = "Carpetas", Note = "Las que más abres", W = 320, H = 140, Start = w => { foreach (var f in new[] { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }) if (Directory.Exists(f)) w.Lines.Add(new WidgetLine { Text = f }); } },
            new WidgetKind { Id = "paleta", Group = "PC", Name = "Paleta de colores", Note = "Pulsa y copia el código", W = 310, H = 150 },
            new WidgetKind { Id = "d_mariposa", Group = "Decorado", Name = "Mariposa", Note = "Aletea", W = 220, H = 220 },
            new WidgetKind { Id = "d_gato", Group = "Decorado", Name = "Gatito dormilón", Note = "Respira y se mece", W = 240, H = 240 },
            new WidgetKind { Id = "d_luna", Group = "Decorado", Name = "Luna y estrellas", Note = "Brilla y se balancea", W = 240, H = 240 },
            new WidgetKind { Id = "d_lava", Group = "Decorado", Name = "Lámpara de lava", Note = "Las burbujas suben y bajan", W = 260, H = 260 },
            new WidgetKind { Id = "d_corazon", Group = "Decorado", Name = "Corazón", Note = "Late", W = 220, H = 220 },
            new WidgetKind { Id = "d_flor", Group = "Decorado", Name = "Flor", Note = "Da vueltas", W = 210, H = 210 },
            new WidgetKind { Id = "gif", Group = "Decorado", Name = "Mi GIF", Note = "El que tú elijas", W = 240, H = 240 },
        };
        public static WidgetKind Of(string id) => All.FirstOrDefault(k => k.Id == id);
        public WidgetItem New() { var w = new WidgetItem { Kind = Id, W = W, H = H }; Start?.Invoke(w); foreach (var k in w.Set.Keys.ToList()) if (k is "texto") w.Set[k] = L.T(w.Set[k]); if (Id != "mundo") foreach (var l in w.Lines) l.Text = L.T(l.Text); return w; }
    }

    /// <summary>Que no se pisen ni se peguen a los bordes.</summary>
    public static class WidgetLayout
    {
        const double Edge = 24, Gap = 4;    // cada widget ya lleva 8 de aire por dentro
        static Rect Of(WidgetItem w) => new Rect(w.X, w.Y, w.W, w.H);
        static bool Hits(Rect r, IEnumerable<WidgetItem> others) { var g = new Rect(r.X - Gap, r.Y - Gap, r.Width + Gap * 2, r.Height + Gap * 2); return others.Any(o => { var x = Rect.Intersect(g, Of(o)); return !x.IsEmpty && x.Width > .5 && x.Height > .5; }); }

        /// <summary>La zona buena de una pantalla: sin la barra y con margen.</summary>
        public static Rect Inside(Rect screen) { var r = screen; if (r.Width > Edge * 4 && r.Height > Edge * 4) r.Inflate(-Edge, -Edge); return r; }

        /// <summary>Lo deja donde está si cabe; si no, en el hueco libre más cercano.</summary>
        public static void Fix(WidgetItem w, IEnumerable<WidgetItem> all, Rect area)
        {
            var others = all.Where(o => o.Id != w.Id).ToList();
            double right = Math.Max(area.Left, area.Right - w.W), bottom = Math.Max(area.Top, area.Bottom - w.H);
            w.X = Math.Clamp(w.X, area.Left, right);
            w.Y = Math.Clamp(w.Y, area.Top, bottom);
            if (!Hits(Of(w), others)) return;
            double best = double.MaxValue, bx = w.X, by = w.Y;
            // Basta con probar junto a los bordes de los demás y de la pantalla.
            var xs = others.SelectMany(o => new[] { o.X + o.W + Gap, o.X - w.W - Gap, o.X }).Concat(new[] { w.X, area.Left, right }).Where(x => x >= area.Left && x <= right).Distinct().ToList();
            var ys = others.SelectMany(o => new[] { o.Y + o.H + Gap, o.Y - w.H - Gap, o.Y }).Concat(new[] { w.Y, area.Top, bottom }).Where(y => y >= area.Top && y <= bottom).Distinct().ToList();
            foreach (var x in xs) foreach (var y in ys)
            {
                double d = (x - w.X) * (x - w.X) + (y - w.Y) * (y - w.Y);
                if (d < best && !Hits(new Rect(x, y, w.W, w.H), others)) { best = d; bx = x; by = y; }
            }
            w.X = bx; w.Y = by;     // si no cabe en ningún sitio, se queda donde lo dejó la persona
        }

        /// <summary>Todos en columnas, de izquierda a derecha, y el conjunto centrado. Los bloqueados no se mueven.</summary>
        public static void Tidy(List<WidgetItem> all, Rect area)
        {
            var free = all.Where(w => !w.Locked).OrderByDescending(w => w.W).ThenByDescending(w => w.H).ToList();
            var fixedOnes = all.Where(w => w.Locked).ToList();
            var columns = new List<List<WidgetItem>>();
            foreach (var w in free)
            {
                var c = columns.FirstOrDefault(k => k.Sum(o => o.H + Gap) + w.H <= area.Height && k[0].W - w.W <= 80);
                if (c == null) columns.Add(c = new List<WidgetItem>());
                c.Add(w);
            }
            double total = columns.Sum(c => c.Max(w => w.W)) + Gap * Math.Max(0, columns.Count - 1), spare = Math.Max(0, area.Width - total);
            double step = columns.Count > 1 ? Math.Min(40, spare / (columns.Count + 1)) : 0;
            double x = area.Left + Math.Max(0, (spare - step * (columns.Count - 1)) / 2);
            var done = new List<WidgetItem>(fixedOnes);
            foreach (var c in columns)
            {
                double wide = c.Max(w => w.W), air = Math.Min(24, (area.Height - c.Sum(w => w.H + Gap)) / Math.Max(1, c.Count)), y = area.Top + (area.Height - c.Sum(w => w.H + Gap + air) + air) / 2;
                foreach (var w in c) { w.X = x + (wide - w.W) / 2; w.Y = y; y += w.H + Gap + air; if (Hits(Of(w), done)) Fix(w, done, area); done.Add(w); }
                x += wide + Gap + step;
            }
        }
    }

    /// <summary>El archivo de los widgets. Lo comparten la app y el proceso de los widgets, por eso se cambia siempre con turno.</summary>
    public static class WidgetStore
    {
        static string FilePath => Path.Combine(Engine.Home, "widgets.json");
        const string Turn = @"Local\PinkTaraStudio.Widgets.Turno", Bell = @"Local\PinkTaraStudio.Widgets.Aviso", Alive = @"Local\PinkTaraStudio.Widgets";

        static WidgetFile Read()
        {
            if (!File.Exists(FilePath)) return new WidgetFile();
            try
            {
                var f = JsonSerializer.Deserialize<WidgetFile>(File.ReadAllText(FilePath)) ?? new WidgetFile();
                f.Look ??= WidgetLook.Of("PinkTara 3D");
                f.Items = (f.Items ?? new List<WidgetItem>()).Where(i => WidgetKind.Of(i.Kind) != null).ToList();
                f.Saved ??= new Dictionary<string, WidgetSetup>();
                foreach (var i in f.Items) { i.Set ??= new Dictionary<string, string>(); i.Lines ??= new List<WidgetLine>(); foreach (var l in i.Lines) l.Days ??= new HashSet<string>(); }
                return f;
            }
            catch (JsonException)
            {
                // Estropeado: se aparta, no se pisa, porque lleva notas de la persona.
                File.Move(FilePath, FilePath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".estropeado", true);
                return new WidgetFile();
            }
        }

        static T Take<T>(Func<T> job)
        {
            using var m = new Mutex(false, Turn);
            bool mine;
            try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) throw new IOException("Los widgets están ocupados. Prueba otra vez.");
            try { return job(); } finally { m.ReleaseMutex(); }
        }

        public static WidgetFile Load() => Take(Read);

        public static WidgetFile Change(Action<WidgetFile> edit) => Take(() =>
        {
            var f = Read();
            edit(f);
            Directory.CreateDirectory(Engine.Home);
            string temp = FilePath + ".nuevo";
            File.WriteAllText(temp, JsonSerializer.Serialize(f, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, FilePath, true);
            return f;
        });

        public static EventWaitHandle OpenBell() => new EventWaitHandle(false, EventResetMode.AutoReset, Bell);
        public static void Ring() { using var b = OpenBell(); b.Set(); }
        public static Mutex Claim(out bool first) => new Mutex(true, Alive, out first);
        public static bool Running() { if (!Mutex.TryOpenExisting(Alive, out var m)) return false; m.Dispose(); return true; }

        /// <summary>Enciende el proceso si hace falta y le avisa de que hay cambios. Con On = false se cierra solo.</summary>
        public static void Sync()
        {
            if (Running()) { Ring(); return; }
            if (!Load().On) return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath, "--widgets") { UseShellExecute = false })?.Dispose();
        }

        // ---------- Abrir con Windows: solo si la persona lo pide ----------

        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Personal Studio Widgets";
        public static bool AtStart() { using var r = Engine.Root("HKCU"); using var k = r.OpenSubKey(Run); return k?.GetValue(RunName) != null; }
        public static void SetAtStart(bool on)
        {
            using var r = Engine.Root("HKCU");
            using var k = r.CreateSubKey(Run);
            if (on) k.SetValue(RunName, "\"" + Environment.ProcessPath + "\" --widgets"); else k.DeleteValue(RunName, false);
        }
    }
}
