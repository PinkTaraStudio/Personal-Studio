using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace IconStudio
{
    /// <summary>
    /// El tamaño de los iconos del escritorio. Windows solo lo guarda cuando el Explorador se cierra bien:
    /// al reiniciarlo para que se vean los iconos nuevos lo olvidaba y volvía al de antes.
    /// </summary>
    static class DesktopSize
    {
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            int get_Count(); [return: MarshalAs(UnmanagedType.IDispatch)] object Item(object i); [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum();
            void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
            [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object loc, [In] ref object root, int cls, out int hwnd, int opt);
        }
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServices { [PreserveSig] int QueryService(ref Guid sid, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IBrowser
        {
            void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12();
            [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object v);
        }
        [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView2
        {
            void b1(); void b2(); void b3(); void b4(); void b5(); void b6(); void b7(); void b8(); void b9(); void b10(); void b11(); void b12(); void b13(); void b14();
            void c1(); void c2(); void c3(); void c4(); void c5(); void c6(); void c7(); void c8(); void c9(); void c10(); void c11(); void c12(); void c13(); void c14(); void c15(); void c16(); void c17(); void c18();
            [PreserveSig] int SetViewModeAndIconSize(int mode, int size);
            [PreserveSig] int GetViewModeAndIconSize(out int mode, out int size);
        }

        static IFolderView2 View()
        {
            var w = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
            object loc = 0, root = null;
            object d = w.FindWindowSW(ref loc, ref root, 8, out _, 1) ?? throw new COMException("sin escritorio");
            Guid s = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), i = typeof(IBrowser).GUID;
            Marshal.ThrowExceptionForHR(((IServices)d).QueryService(ref s, ref i, out object o));
            Marshal.ThrowExceptionForHR(((IBrowser)o).QueryActiveShellView(out object v));
            return (IFolderView2)v;
        }

        /// <summary>En un hilo propio y con tiempo límite: si el Explorador no contesta, el programa no se queda esperando.</summary>
        static T Ask<T>(Func<T> f, T other, int ms)
        {
            T r = other;
            var t = new Thread(() => { try { r = f(); } catch (Exception) { r = other; } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); t.Start();
            return t.Join(ms) ? r : other;
        }

        /// <summary>(modo, tamaño) de ahora, o (0, 0) si no se puede saber.</summary>
        public static (int mode, int size) Read() => Ask(() => { Marshal.ThrowExceptionForHR(View().GetViewModeAndIconSize(out int m, out int s)); return s >= 16 && s <= 256 ? (m, s) : (0, 0); }, (0, 0), 3000);

        /// <summary>Lo deja apuntado antes de cerrar el Explorador, para que ya se abra así.</summary>
        public static void Note((int mode, int size) k)
        {
            if (k.size == 0) return;
            try { using var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\Shell\Bags\1\Desktop", true); if (r?.GetValue("IconSize") is int) r.SetValue("IconSize", k.size, Microsoft.Win32.RegistryValueKind.DWord); }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.IO.IOException || ex is System.Security.SecurityException) { }
        }

        /// <summary>Con el Explorador ya abierto: espera a que haya escritorio y, si ha cambiado, lo vuelve a poner.</summary>
        public static bool Restore((int mode, int size) k, int seconds = 15)
        {
            if (k.size == 0) return false;
            var end = DateTime.UtcNow.AddSeconds(seconds); int good = 0;
            while (DateTime.UtcNow < end)
            {
                var now = Read();
                if (now.size == k.size) { if (++good >= 3) return true; }       // tres veces seguidas: al arrancar puede cambiar otra vez
                else { good = 0; if (now.size != 0) Ask(() => View().SetViewModeAndIconSize(k.mode, k.size), -1, 3000); }
                Thread.Sleep(500);
            }
            return false;
        }
    }
}
