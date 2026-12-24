using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;

namespace IconStudio
{
    /// <summary>Los dibujos animados de la carpeta Decorado y los GIF de la persona.</summary>
    public static class Sprites
    {
        public sealed class Set { public IReadOnlyList<BitmapSource> Frames; public IReadOnlyList<int> Wait; }
        sealed class Card { public int Count { get; set; } public int Columns { get; set; } public int Size { get; set; } public int Milliseconds { get; set; } }
        static string Dir => Path.Combine(AppContext.BaseDirectory, "Decorado");
        static readonly Dictionary<string, Set> _have = new Dictionary<string, Set>();

        public static readonly string[] Versions = { "Automático", "Rosa", "Arcoíris", "Cyberpunk" };
        static bool Has(string f) => File.Exists(Path.Combine(Dir, f + ".png"));
        public static string[] VersionsOf(string what) => new[] { "Automático" }.Concat(new[] { ("Rosa", ""), ("Arcoíris", "2"), ("Cyberpunk", "3") }.Where(v => Has(what + v.Item2)).Select(v => v.Item1)).ToArray();

        /// <summary>Qué dibujo toca con esta colección. own = ya trae sus colores y no se tiñe.</summary>
        public static (string file, bool own) Pick(string what, string which, WidgetLook look)
        {
            string n = which switch { "Rosa" => "", "Arcoíris" => "2", "Cyberpunk" => "3", _ => look.Name == "Cyberpunk Neon" ? "3" : look.Name is "Pastel Rainbow" or "Multicolor" ? "2" : "" };
            if (!Has(what + n)) n = new[] { "", "2", "3" }.FirstOrDefault(x => Has(what + x)) ?? "";
            return (what + n, n != "");
        }

        public static Set Load(string file, int size, WidgetLook tint, bool still)
        {
            string key = file + "|" + (still ? 0 : size) + "|" + (tint == null ? "" : tint.Accent) + "|" + still;
            if (_have.TryGetValue(key, out var done)) return done;
            Set s = null;
            try
            {
                var card = JsonSerializer.Deserialize<Card>(File.ReadAllText(Path.Combine(Dir, file + ".json")));
                BitmapSource sheet;
                using (var f = File.OpenRead(Path.Combine(Dir, file + ".png"))) sheet = new FormatConvertedBitmap(BitmapDecoder.Create(f, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0], PixelFormats.Bgra32, null, 0);
                int n = still ? 1 : card.Count;
                if (still) size = 260;
                var frames = new BitmapSource[n];
                var px = new byte[card.Size * card.Size * 4];
                for (int i = 0; i < n; i++)
                {
                    var one = new CroppedBitmap(sheet, new Int32Rect(i % card.Columns * card.Size, i / card.Columns * card.Size, card.Size, card.Size));
                                        one.CopyPixels(px, card.Size * 4, 0);
                    if (tint != null) Dye(px, tint);
                    BitmapSource b = BitmapSource.Create(card.Size, card.Size, 96, 96, PixelFormats.Bgra32, null, px, card.Size * 4);
                    b = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
                    if (size < card.Size) b = new TransformedBitmap(b, new ScaleTransform((double)size / card.Size, (double)size / card.Size));
                    frames[i] = Alone(b);
                }
                Tidy();
                s = new Set { Frames = frames, Wait = Enumerable.Repeat(Math.Max(40, card.Milliseconds), n).ToArray() };
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is JsonException || ex is FileFormatException || ex is InvalidOperationException || ex is ArgumentException || ex is COMException) { }
            // Solo se guarda lo último: al cambiar de tema no se acumulan juegos de dibujos.
            if (!still) foreach (var k in _have.Keys.Where(k => k.StartsWith(file + "|") && k.EndsWith("False")).ToList()) _have.Remove(k);
            return _have[key] = s;
        }

        /// <summary>Una copia suelta, que no arrastra la tira entera de la que salió.</summary>
        static BitmapSource Alone(BitmapSource b)
        {
            int w = b.PixelWidth, h = b.PixelHeight;
            var px = System.Buffers.ArrayPool<byte>.Shared.Rent(w * h * 4);
            try { b.CopyPixels(px, w * 4, 0); var c = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); c.Freeze(); return c; }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(px); }
        }

        static System.Windows.Threading.DispatcherTimer _tidy;
        /// <summary>Leer los dibujos deja mucha memoria suelta: se devuelve una vez, cuando ya están todos.</summary>
        public static void Tidy()
        {
            if (_tidy == null)
            {
                _tidy = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(3) };
                _tidy.Tick += (s, e) => { _tidy.Stop(); System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); };
            }
            _tidy.Stop(); _tidy.Start();
        }

        static (double h, double s, double v) Hsv(double r, double g, double b)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min, h = 0;
            if (d > 0) h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return ((h * 60 + 360) % 360, max == 0 ? 0 : d / max, max);
        }

        /// <summary>Gira los rosas al color del tema y deja los blancos y los brillos.</summary>
        static void Dye(byte[] px, WidgetLook look)
        {
            Color C(string c) => (Color)ColorConverter.ConvertFromString(c);
            var a = C(look.Accent);
            var (h, s, _) = Hsv(a.R / 255d, a.G / 255d, a.B / 255d);
            if (Math.Abs((h - 330 + 540) % 360 - 180) < 14 && s > .3) return;      // ya es rosa
            double turn = h - 330, soft = Math.Clamp(s * 1.5, 0, 1);
            // Rotación de matiz con pesos de luminosidad, igual para todos los puntos: una matriz por color.
            double co = Math.Cos(turn * Math.PI / 180), si = Math.Sin(turn * Math.PI / 180);
            double[] m =
            {
                .299 + .701 * co + .168 * si, .587 - .587 * co + .330 * si, .114 - .114 * co - .497 * si,
                .299 - .299 * co - .328 * si, .587 + .413 * co + .035 * si, .114 - .114 * co + .292 * si,
                .299 - .300 * co + 1.25 * si, .587 - .588 * co - 1.05 * si, .114 + .886 * co - .203 * si
            };
            for (int i = 0; i < px.Length; i += 4)
            {
                if (px[i + 3] == 0) continue;
                double b = px[i], g = px[i + 1], r = px[i + 2], y = .299 * r + .587 * g + .114 * b;
                double R = m[0] * r + m[1] * g + m[2] * b, G = m[3] * r + m[4] * g + m[5] * b, B = m[6] * r + m[7] * g + m[8] * b;
                px[i + 2] = (byte)Math.Clamp(y + (R - y) * soft, 0, 255); px[i + 1] = (byte)Math.Clamp(y + (G - y) * soft, 0, 255); px[i] = (byte)Math.Clamp(y + (B - y) * soft, 0, 255);
            }
        }

        /// <summary>Un GIF guarda solo lo que cambia en cada paso: aquí se juntan los pasos en dibujos enteros.</summary>
        public static (List<BitmapSource>, List<int>) ReadGif(string path, int size)
        {
            BitmapDecoder d;
            using (var f = File.OpenRead(path)) d = BitmapDecoder.Create(f, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            int Q(BitmapMetadata m, string q, int usual) { try { return m?.GetQuery(q) is object o ? Convert.ToInt32(o) : usual; } catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is COMException || ex is ArgumentException || ex is IOException) { return usual; } }
            var all = d.Metadata as BitmapMetadata;
            int w = Math.Max(1, Q(all, "/logscrdesc/Width", d.Frames.Max(x => x.PixelWidth))), h = Math.Max(1, Q(all, "/logscrdesc/Height", d.Frames.Max(x => x.PixelHeight)));
            if (w > 4000 || h > 4000) throw new InvalidOperationException();
            double k = Math.Min(1, (double)size / Math.Max(w, h));
            // Tope de memoria: unos 90 MB. Los GIF muy largos se cortan.
            int max = (int)Math.Clamp(90e6 / Math.Max(1, w * k * h * k * 4), 1, 600);
            var canvas = new byte[w * h * 4]; byte[] before = null;
            var frames = new List<BitmapSource>(); var wait = new List<int>();
            foreach (var f in d.Frames.Take(max))
            {
                var m = f.Metadata as BitmapMetadata;
                int L = Q(m, "/imgdesc/Left", 0), T = Q(m, "/imgdesc/Top", 0), then = Q(m, "/grctlext/Disposal", 0), ms = Q(m, "/grctlext/Delay", 10) * 10;
                int fw = f.PixelWidth, fh = f.PixelHeight;
                var px = new byte[fw * fh * 4];
                new FormatConvertedBitmap(f, PixelFormats.Bgra32, null, 0).CopyPixels(px, fw * 4, 0);
                if (then == 3) before = (byte[])canvas.Clone();
                for (int y = 0; y < fh; y++) for (int x = 0; x < fw; x++) { int s = (y * fw + x) * 4, X = L + x, Y = T + y; if (px[s + 3] < 128 || X >= w || Y >= h) continue; Buffer.BlockCopy(px, s, canvas, (Y * w + X) * 4, 4); }
                BitmapSource b = new FormatConvertedBitmap(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, canvas, w * 4), PixelFormats.Pbgra32, null, 0);
                if (k < 1) b = new TransformedBitmap(b, new ScaleTransform(k, k));
                frames.Add(Alone(b)); wait.Add(ms < 20 ? 100 : Math.Max(33, ms));
                if (then == 2) for (int y = Math.Max(0, T); y < Math.Min(h, T + fh); y++) Array.Clear(canvas, (y * w + L) * 4, Math.Max(0, Math.Min(fw, w - L)) * 4);
                else if (then == 3) canvas = before;
            }
            Tidy();
            return (frames, wait);
        }
    }

    /// <summary>La batería que cuentan los aparatos Bluetooth y los mandos de Xbox.</summary>
    static class Gadgets
    {
        [StructLayout(LayoutKind.Sequential)] struct Info { public int Size; public Guid Class; public uint Id; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Set; public uint Id; public Key(string g, uint i) { Set = new Guid(g); Id = i; } }
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(IntPtr cls, string enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref Info info);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref Info info, ref Key key, out uint type, byte[] data, int size, out int need, uint flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint user, byte kind, out ushort battery);

        public static List<(string, int, bool)> Batteries()
        {
            var list = new List<(string, int, bool)>();
            var level = new Key("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
            var name = new Key("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
            var plain = new Key("B725F130-47EF-101A-A5F1-02608C9EEBAC", 10);
            foreach (var bus in new[] { "BTHLE", "BTHENUM", "BTHLEDEVICE" })
            {
                IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, bus, IntPtr.Zero, 0x2 | 0x4);
                if (set == IntPtr.Zero || set == new IntPtr(-1)) continue;
                try
                {
                    var info = new Info { Size = Marshal.SizeOf<Info>() };
                    var one = new byte[1]; var text = new byte[512];
                    for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
                    {
                        if (!SetupDiGetDevicePropertyW(set, ref info, ref level, out _, one, 1, out _, 0) || one[0] > 100) continue;
                        string n = SetupDiGetDevicePropertyW(set, ref info, ref name, out _, text, text.Length, out int need, 0) || SetupDiGetDevicePropertyW(set, ref info, ref plain, out _, text, text.Length, out need, 0) ? Encoding.Unicode.GetString(text, 0, Math.Max(0, need - 2)).TrimEnd('\0') : "Bluetooth";
                        n = n.Replace(" Hands-Free AG", "").Replace(" Hands-Free", "");
                        if (!list.Any(x => x.Item1 == n)) list.Add((n, one[0], false));
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
            }
            for (uint u = 0; u < 4; u++)
                if (XInputGetBatteryInformation(u, 0, out ushort b) == 0 && (b & 255) is 2 or 3) list.Add((L.F("Mando {0}", u + 1), (b >> 8) switch { 0 => 5, 1 => 30, 2 => 65, _ => 100 }, false));
            return list;
        }
    }
}
