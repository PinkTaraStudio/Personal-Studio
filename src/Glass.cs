using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace IconStudio
{
    /// <summary>El marco de la ventana: esquinas, borde y cristal.</summary>
    static class Glass
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        /// <summary>Quita los botones que Windows dibuja por detrás de los nuestros y se transparentan con el cristal.</summary>
        public static void HideWindowsButtons(Window w)
        {
            const int style = -16;
            // También la barra de título entera: con el cristal asomaba como una franja de otro color.
            const long unwanted = 0x80000 | 0xC00000;
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            long now = GetWindowLongPtr(hwnd, style).ToInt64();
            if ((now & unwanted) == 0) return;
            SetWindowLongPtr(hwnd, style, new IntPtr(now & ~unwanted));
            // Sin mover, sin cambiar tamaño ni orden: solo que Windows vuelva a calcular el marco.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x10 | 0x20);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Area { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int StructSize; public Area Whole, Work; public int Flags; }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        /// <summary>Sin barra de título, Windows taparía la barra de tareas al maximizar. Se le dice que la respete.</summary>
        public static bool FitToWorkArea(IntPtr hwnd, IntPtr minMax)
        {
            var info = new MonitorInfo { StructSize = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref info)) return false;
            // MINMAXINFO: reservado, tamaño máximo, posición máxima... todo parejas de enteros.
            Marshal.WriteInt32(minMax, 8, info.Work.Right - info.Work.Left);
            Marshal.WriteInt32(minMax, 12, info.Work.Bottom - info.Work.Top);
            Marshal.WriteInt32(minMax, 16, info.Work.Left - info.Whole.Left);
            Marshal.WriteInt32(minMax, 20, info.Work.Top - info.Whole.Top);
            return false;   // que WPF añada después el tamaño mínimo
        }

        /// <summary>El borde que Windows pinta con su color (azul). null = sin borde.</summary>
        public static void SetBorder(Window w, Color? color)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int value = color.HasValue
                ? color.Value.R | color.Value.G << 8 | color.Value.B << 16
                : unchecked((int)0xFFFFFFFE);
            DwmSetWindowAttribute(hwnd, 34, ref value, sizeof(int));
        }

        /// <summary>El color de la franja de título que Windows pinta por debajo del cristal (azul, el de tu Windows).</summary>
        static void HideCaption(IntPtr hwnd)
        {
            int dark = 0x0B | 0x0B << 8 | 0x10 << 16;
            DwmSetWindowAttribute(hwnd, 35, ref dark, sizeof(int));
        }

        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy { public int State, Flags, Color, Animation; }

        [StructLayout(LayoutKind.Sequential)]
        struct CompositionData { public int Attribute; public IntPtr Data; public int Size; }

        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref CompositionData data);

        /// <summary>Modo oscuro y esquinas redondas.</summary>
        public static void Apply(Window w)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            HideCaption(hwnd);
            int dark = 1, round = 2, none = 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            DwmSetWindowAttribute(hwnd, 38, ref none, sizeof(int));
        }

        static bool _live;

        /// <summary>El otro cristal de Windows: no usa la barra de título, así que no deja franja, y no se va al pinchar fuera.</summary>
        /// <returns>true si está puesto.</returns>
        public static bool Live(Window w, bool on)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return false;
            if (on == _live) return _live;
            var chrome = (System.Windows.Shell.WindowChrome)System.Windows.Shell.WindowChrome.GetWindowChrome(w).Clone();
            chrome.GlassFrameThickness = new Thickness(on ? 0 : -1);
            System.Windows.Shell.WindowChrome.SetWindowChrome(w, chrome);

            const int blur = 4, accentPolicy = 19;
            var policy = new AccentPolicy { State = on ? blur : 0, Flags = 2, Color = 0x01100C18 };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf<AccentPolicy>());
            try
            {
                Marshal.StructureToPtr(policy, memory, false);
                var data = new CompositionData { Attribute = accentPolicy, Data = memory, Size = Marshal.SizeOf<AccentPolicy>() };
                bool ok = SetWindowCompositionAttribute(hwnd, ref data) != 0;
                var src = HwndSource.FromHwnd(hwnd);
                if (src?.CompositionTarget != null) src.CompositionTarget.BackgroundColor = on && ok ? Colors.Transparent : Colors.Black;
                _live = on && ok;
            }
            finally { Marshal.FreeHGlobal(memory); }
            return _live;
        }
    }
}
