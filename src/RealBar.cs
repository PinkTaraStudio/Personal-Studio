using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace IconStudio
{
    /// <summary>Una foto de la barra de tareas tal como está en pantalla. Solo se mira: no se cambia nada, y no se guarda en ningún sitio.</summary>
    static class RealBar
    {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string cls, string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint what);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, uint op);

        public sealed class Shot { public BitmapSource Picture; public double Top, Height; }

        /// <summary>null si no se ve: escondida, tapada por un juego o puesta en un lateral. Top y Height van de 0 a 1.</summary>
        public static Shot Take()
        {
            var h = FindWindowW("Shell_TrayWnd", null);
            if (h == IntPtr.Zero || !IsWindowVisible(h) || !GetWindowRect(h, out var r)) return null;
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1), top = Math.Max(0, r.T), bottom = Math.Min(sh, r.B), tall = bottom - top;
            if (sw < 1 || sh < 1 || r.L > 0 || r.R < sw || tall < 24 || tall > sh / 5) return null;
            foreach (double at in new[] { .02, .5, .98 })
                if (GetAncestor(WindowFromPoint(new POINT { X = (int)(sw * at), Y = top + tall / 2 }), 2) != h) return null;
            IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = CreateCompatibleBitmap(screen, sw, tall), old = SelectObject(dc, bmp);
            try
            {
                if (!BitBlt(dc, 0, 0, sw, tall, screen, 0, top, 0x00CC0020)) return null;
                SelectObject(dc, old);
                var p = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                // La captura trae la transparencia a cero: se quedan solo los colores.
                var raw = new byte[sw * 4 * tall];
                (p.Format.BitsPerPixel == 32 ? p : new FormatConvertedBitmap(p, System.Windows.Media.PixelFormats.Bgr32, null, 0)).CopyPixels(raw, sw * 4, 0);
                p = BitmapSource.Create(sw, tall, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, raw, sw * 4);
                p.Freeze();
                return new Shot { Picture = p, Top = (double)top / sh, Height = (double)tall / sh };
            }
            finally { DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
        }

        /// <summary>¿La barra va del color de Windows? Si no, la lleva otro programa (transparente, por ejemplo).</summary>
        public static bool Wears(Shot s, System.Windows.Media.Color c)
        {
            var one = new FormatConvertedBitmap(s.Picture, System.Windows.Media.PixelFormats.Bgr32, null, 0);
            int w = one.PixelWidth, y = one.PixelHeight / 4;
            var row = new byte[w * 4];
            one.CopyPixels(new Int32Rect(0, y, w, 1), row, w * 4, 0);
            int near = Enumerable.Range(0, w).Count(i => Math.Abs(row[i * 4] - c.B) + Math.Abs(row[i * 4 + 1] - c.G) + Math.Abs(row[i * 4 + 2] - c.R) < 110);
            return near > w / 2;
        }
    }
}
