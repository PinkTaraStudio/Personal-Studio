using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IconStudio
{
    /// <summary>Lo que se le pide directamente a Windows.</summary>
    static class Native
    {
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")] static extern void SHChangeNotifyPath(int what, uint flags, string a, IntPtr b);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryString(int flags, int what, string assoc, string extra, StringBuilder text, ref int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, IntPtr overlapped);

        public static string KnownFolder(Guid id)
        {
            if (SHGetKnownFolderPath(ref id, 0x4000, IntPtr.Zero, out IntPtr p) != 0) return null;    // sin comprobar si existe
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        /// <summary>Avisa a todos los programas de que los iconos han cambiado.</summary>
        public static void IconsChanged() => SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);
        public static void FolderChanged(string path) => SHChangeNotifyPath(0x00001000, 0x0005, path, IntPtr.Zero);
        public static void FileChanged(string path) => SHChangeNotifyPath(0x00002000, 0x0005, path, IntPtr.Zero);

        /// <summary>Con qué tipo de documento está unida una extensión ahora mismo.</summary>
        public static string ProgId(string ext)
        {
            int size = 0;
            const int progId = 20;
            AssocQueryString(0, progId, ext, null, null, ref size);
            if (size <= 1 || size > 2000) return null;
            var text = new StringBuilder(size);
            return AssocQueryString(0, progId, ext, null, text, ref size) == 0 ? text.ToString() : null;
        }

        static byte[] Query(string letter, int property)
        {
            using var h = CreateFile(@"\\.\" + letter + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid) return null;
            var ask = new byte[12];
            ask[0] = (byte)property;
            var answer = new byte[1024];
            return DeviceIoControl(h, 0x2D1400, ask, ask.Length, answer, answer.Length, out int n, IntPtr.Zero) && n > 8 ? answer : null;
        }

        public static bool IsUsb(string letter) { var d = Query(letter, 0); return d != null && BitConverter.ToInt32(d, 28) == 7; }
        /// <summary>true = SSD, false = disco duro, null = no lo dice.</summary>
        public static bool? IsSsd(string letter) { var d = Query(letter, 7); return d == null ? null : d[8] == 0; }

        // ---------- Accesos directos ----------

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        public static (string target, string icon) ReadLink(string path)
        {
            var link = new ShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 0);
                var a = new StringBuilder(1024);
                var b = new StringBuilder(1024);
                ((IShellLinkW)link).GetPath(a, a.Capacity, IntPtr.Zero, 4);     // la ruta tal cual, sin buscar nada
                ((IShellLinkW)link).GetIconLocation(b, b.Capacity, out _);
                return (a.ToString(), b.ToString());
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static void MakeLink(string path, string target, string args, string dir, string ico)
        {
            var link = new ShellLink();
            try
            {
                var l = (IShellLinkW)link;
                l.SetPath(target);
                if (!string.IsNullOrEmpty(args)) l.SetArguments(args);
                if (!string.IsNullOrEmpty(dir)) l.SetWorkingDirectory(dir);
                l.SetIconLocation(ico, 0);
                ((IPersistFile)link).Save(path, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static void SetLinkIcon(string path, string ico)
        {
            var link = new ShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 2);
                ((IShellLinkW)link).SetIconLocation(ico, 0);
                ((IPersistFile)link).Save(path, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }
    }
}
