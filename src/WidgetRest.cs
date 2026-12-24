using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace IconStudio
{
    /// <summary>Cuándo deben quedarse quietas las animaciones: con un juego o vídeo a pantalla completa, con la sesión bloqueada o si la persona las para.</summary>
    public static class WidgetRest
    {
        public static bool On { get; private set; }
        /// <summary>Lo mínimo entre un dibujo y el siguiente: 15 por segundo, o 7 en bajo consumo. La velocidad no cambia, solo se salta pasos.</summary>
        public static int Least { get; private set; } = 66;
        public static event Action Changed;
        /// <summary>Cada dos segundos, para que cada dibujo mire si lo han tapado.</summary>
        public static event Action Beat;
        static DispatcherTimer _watch;
        static bool _still, _calm = true, _dark, _locked;
        static System.Windows.Interop.HwndSource _ear;

        [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, Right, B; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public R All, Work; public uint Flags; }
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint how);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int max);

        /// <summary>1 sesión bloqueada, 2 pantalla completa, 3 juego en Direct3D, 4 presentación.</summary>
        static bool Busy()
        {
            if (SHQueryUserNotificationState(out int s) == 0 && s is >= 1 and <= 4) return true;
            // Los juegos «en ventana sin bordes» no siempre avisan: se mira si lo de delante tapa la pantalla entera.
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassName(h, name, 64);
            if (name.ToString() is "" or "#32769" or "Progman" or "WorkerW" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow") return false;
            var i = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(MonitorFromWindow(h, 2), ref i) && r.L <= i.All.L && r.T <= i.All.T && r.Right >= i.All.Right && r.B >= i.All.B;
        }

        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint what);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int what);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int value, int size);

        /// <summary>Si alguna ventana de encima la tapa entera. Las transparentes no cuentan, porque puede verse detrás.</summary>
        public static bool Covered(IntPtr h)
        {
            if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
            int left = 400;     // por si la lista cambia mientras se recorre
            for (var w = GetWindow(h, 3); w != IntPtr.Zero && left-- > 0; w = GetWindow(w, 3))
            {
                if (!IsWindowVisible(w) || IsIconic(w) || (GetWindowLong(w, -20) & 0x080A0020) != 0) continue;     // sin activar, por capas o que deja pasar el ratón
                if (!GetWindowRect(w, out var o) || o.L > r.L || o.T > r.T || o.Right < r.Right || o.B < r.B) continue;
                GetWindowThreadProcessId(w, out int pid);
                if (pid == Environment.ProcessId) continue;
                if (DwmGetWindowAttribute(w, 14, out int cloaked, 4) == 0 && cloaked != 0) continue;                // de otro escritorio virtual
                return true;
            }
            return false;
        }

        static void Set(bool on) { if (on == On) return; On = on; Changed?.Invoke(); }

        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr who, ref Guid what, int flags);

        /// <summary>Windows avisa cuando se apaga o se enciende la pantalla y al bloquear la sesión. No hay que preguntar.</summary>
        static void Listen()
        {
            if (_ear != null) return;
            _ear = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Personal Studio · pantalla") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0, WindowStyle = 0 });
            _ear.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) =>
            {
                // WM_POWERBROADCAST con PBT_POWERSETTINGCHANGE: tras el identificador (16) y el tamaño (4) va el estado: 0 apagada, 1 encendida, 2 atenuada.
                if (msg == 0x218 && w == (IntPtr)0x8013 && l != IntPtr.Zero) { _dark = Marshal.ReadInt32(l, 20) == 0; Look(); }
                return IntPtr.Zero;
            });
            try { var id = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47"); RegisterPowerSettingNotification(_ear.Handle, ref id, 0); } catch (EntryPointNotFoundException) { }
            Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) => _ear.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect) _locked = true;
                if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionUnlock or Microsoft.Win32.SessionSwitchReason.ConsoleConnect) _locked = false;
                Look();
            }));
        }

        public static void Start(bool moving, bool calm, bool saver)
        {
            Least = saver ? 140 : 66;
            Listen();
            _still = !moving; _calm = calm;
            if (_watch == null) { _watch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; _watch.Tick += (s, e) => { Look(); if (!On) Beat?.Invoke(); }; }
            if (_still) _watch.Stop(); else _watch.Start();
            Look();
        }
        static void Look() => Set(_still || _dark || _locked || (_calm && Busy()));
    }
}
