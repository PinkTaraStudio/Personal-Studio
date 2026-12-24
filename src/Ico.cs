using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IconStudio
{
    /// <summary>Leer imágenes y crear .ico con todos los tamaños que usa Windows.</summary>
    public static class Ico
    {
        public static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

        /// <summary>El dibujo más grande que haya dentro.</summary>
        public static BitmapSource Load(byte[] data)
        {
            using var ms = new MemoryStream(data);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(f => (long)f.PixelWidth * f.PixelHeight).ThenByDescending(f => f.Format.BitsPerPixel).First();
            if (frame.PixelWidth > 8192 || frame.PixelHeight > 8192) throw new InvalidDataException("La imagen es demasiado grande.");
            frame.Freeze();
            return frame;
        }

        /// <summary>El dibujo de un .ico más parecido a ese tamaño, para la vista previa.</summary>
        public static BitmapSource LoadAt(byte[] data, int size)
        {
            using var ms = new MemoryStream(data);
            // Solo se descomprime el tamaño que hace falta, y se copia suelto: si no, cada icono arrastra sus diez tamaños en memoria.
            var frames = BitmapDecoder.Create(ms, BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames;
            var best = frames.Where(f => f.PixelWidth >= size).OrderBy(f => f.PixelWidth).FirstOrDefault() ?? frames.OrderByDescending(f => f.PixelWidth).First();
            return Alone(best);
        }

        /// <summary>Una copia suelta, sin nada detrás: ni el archivo ni los demás tamaños.</summary>
        public static BitmapSource Alone(BitmapSource b)
        {
            if (b.Format != PixelFormats.Pbgra32) b = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
            int w = b.PixelWidth, h = b.PixelHeight;
            var px = System.Buffers.ArrayPool<byte>.Shared.Rent(w * h * 4);
            try { b.CopyPixels(px, w * 4, 0); var c = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); c.Freeze(); return c; }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(px); }
        }

        public static bool IsIco(byte[] d) => d.Length > 22 && d[0] == 0 && d[1] == 0 && d[2] == 1 && d[3] == 0 && d[4] + d[5] * 256 is > 0 and < 200;

        /// <summary>Los tamaños cuadrados que trae un .ico, tal cual están guardados (el de más colores si hay varios).</summary>
        static Dictionary<int, byte[]> Entries(byte[] d)
        {
            var found = new Dictionary<int, (int bits, byte[] data)>();
            int n = d[4] + d[5] * 256;
            for (int i = 0; i < n && 6 + 16 * i + 16 <= d.Length; i++)
            {
                int e = 6 + 16 * i, w = d[e] == 0 ? 256 : d[e], h = d[e + 1] == 0 ? 256 : d[e + 1], bits = BitConverter.ToUInt16(d, e + 6);
                long size = BitConverter.ToUInt32(d, e + 8), at = BitConverter.ToUInt32(d, e + 12);
                if (w != h || size == 0 || at + size > d.Length) continue;
                if (!found.TryGetValue(w, out var old) || bits > old.bits) found[w] = (bits, d.AsSpan((int)at, (int)size).ToArray());
            }
            return found.ToDictionary(f => f.Key, f => f.Value.data);
        }
        public static int[] SizesOf(byte[] ico) => IsIco(ico) ? Entries(ico).Keys.OrderBy(k => k).ToArray() : Array.Empty<int>();

        /// <summary>Cualquier PNG o ICO → un .ico de 16 a 256. A un .ico se le añaden los tamaños que le falten; los suyos no se tocan.</summary>
        public static byte[] Normalize(byte[] data, bool trim = true)
        {
            if (IsIco(data))
            {
                var image = Load(data);     // si está estropeado, que falle aquí y no en Windows
                var has = Entries(data);
                if (Sizes.All(has.ContainsKey)) return data;
                var full = Entries(Build(image, false));
                foreach (var h in has) full[h.Key] = h.Value;
                return Join(full.OrderBy(f => f.Key).Select(f => (f.Key, f.Value)).ToList());
            }
            return Build(Load(data), trim);
        }

        /// <summary>Píxeles con el color ya multiplicado por la transparencia: así no salen bordes negros al reducir.</summary>
        static byte[] Pixels(BitmapSource image, out int w, out int h)
        {
            var c = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            w = c.PixelWidth; h = c.PixelHeight;
            var p = new byte[w * h * 4];
            c.CopyPixels(p, w * 4, 0);
            return p;
        }

        public static byte[] Build(BitmapSource image, bool trim)
        {
            var src = Pixels(image, out int w, out int h);
            int x0 = 0, y0 = 0, x1 = w, y1 = h;
            if (trim)
            {
                int l = w, t = h, r = 0, b = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (src[(y * w + x) * 4 + 3] > 8) { if (x < l) l = x; if (x + 1 > r) r = x + 1; if (y < t) t = y; if (y + 1 > b) b = y + 1; }
                if (r > l && b > t) { x0 = l; y0 = t; x1 = r; y1 = b; }
            }
            int cw = x1 - x0, ch = y1 - y0, side = Math.Max(cw, ch);
            if (trim) side = (int)Math.Ceiling(side * 1.03);
            // Cuadrado, centrado y con transparencia alrededor.
            var square = new byte[side * side * 4];
            int ox = (side - cw) / 2, oy = (side - ch) / 2;
            for (int y = 0; y < ch; y++) Buffer.BlockCopy(src, ((y0 + y) * w + x0) * 4, square, ((oy + y) * side + ox) * 4, cw * 4);
            return Write(Sizes.Select(s => (s, Resize(square, side, s))).ToList());
        }

        /// <summary>Al reducir, media exacta de los píxeles que tapa cada uno. Al ampliar, suave.</summary>
        static byte[] Resize(byte[] src, int from, int to)
        {
            var dst = new byte[to * to * 4];
            if (from == to) { Buffer.BlockCopy(src, 0, dst, 0, dst.Length); return dst; }
            var weights = new (int start, float[] w)[to];
            double scale = (double)from / to, half = Math.Max(1, scale) / 2;
            for (int i = 0; i < to; i++)
            {
                double center = (i + 0.5) * scale;
                int a = Math.Max(0, (int)Math.Floor(center - half - (scale < 1 ? 0.5 : 0))), b = Math.Min(from, (int)Math.Ceiling(center + half + (scale < 1 ? 0.5 : 0)));
                var k = new float[b - a];
                double sum = 0;
                for (int j = a; j < b; j++)
                {
                    double v = scale >= 1 ? Math.Min(j + 1, center + half) - Math.Max(j, center - half) : Math.Max(0, 1 - Math.Abs(j + 0.5 - center));
                    if (v < 0) v = 0;
                    k[j - a] = (float)v; sum += v;
                }
                for (int j = 0; j < k.Length; j++) k[j] = (float)(k[j] / sum);
                weights[i] = (a, k);
            }
            var mid = new float[to * from * 4];
            for (int y = 0; y < from; y++)
                for (int x = 0; x < to; x++)
                {
                    var (s, k) = weights[x];
                    for (int c = 0; c < 4; c++)
                    {
                        float v = 0;
                        for (int j = 0; j < k.Length; j++) v += src[(y * from + s + j) * 4 + c] * k[j];
                        mid[(y * to + x) * 4 + c] = v;
                    }
                }
            for (int y = 0; y < to; y++)
            {
                var (s, k) = weights[y];
                for (int x = 0; x < to * 4; x++)
                {
                    float v = 0;
                    for (int j = 0; j < k.Length; j++) v += mid[(s + j) * to * 4 + x] * k[j];
                    dst[y * to * 4 + x] = (byte)Math.Clamp((int)Math.Round(v), 0, 255);
                }
            }
            return dst;
        }

        static byte[] Straight(byte[] p)
        {
            var o = new byte[p.Length];
            for (int i = 0; i < p.Length; i += 4)
            {
                int a = p[i + 3];
                if (a == 0) continue;
                for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Min(255, (p[i + c] * 255 + a / 2) / a);
                o[i + 3] = (byte)a;
            }
            return o;
        }

        static byte[] Write(List<(int size, byte[] px)> images) => Join(images.Select(i => (i.size, i.size >= 96 ? Png(i.size, i.px) : Bmp(i.size, i.px))).ToList());

        static byte[] Join(List<(int size, byte[] data)> images)
        {
            var parts = images.Select(i => i.data).ToList();
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((short)0); w.Write((short)1); w.Write((short)parts.Count);
            int at = 6 + 16 * parts.Count;
            for (int i = 0; i < parts.Count; i++)
            {
                byte s = (byte)(images[i].size & 255);
                w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(parts[i].Length); w.Write(at);
                at += parts[i].Length;
            }
            foreach (var p in parts) w.Write(p);
            return ms.ToArray();
        }

        static byte[] Png(int s, byte[] px)
        {
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(s, s, 96, 96, PixelFormats.Bgra32, null, Straight(px), s * 4)));
            using var ms = new MemoryStream();
            e.Save(ms);
            return ms.ToArray();
        }

        static byte[] Bmp(int s, byte[] px)
        {
            var c = Straight(px);
            int row = (s + 31) / 32 * 4;
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = s - 1; y >= 0; y--) w.Write(c, y * s * 4, s * 4);
            for (int y = s - 1; y >= 0; y--)
            {
                var mask = new byte[row];
                for (int x = 0; x < s; x++) if (c[(y * s + x) * 4 + 3] == 0) mask[x / 8] |= (byte)(128 >> (x % 8));
                w.Write(mask);
            }
            return ms.ToArray();
        }
    }
}
