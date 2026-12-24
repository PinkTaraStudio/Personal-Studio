using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace IconStudio
{
    /// <summary>
    /// El botón de inicio de StartAllBack. Solo se cambia qué dibujo usa, y solo si se reconoce cómo lo tiene apuntado:
    /// tiene que haber ya un dibujo elegido y su archivo tiene que existir. Si no, la app no toca nada y se elige allí.
    /// </summary>
    public static class StartOrb
    {
        const string Key = @"Software\StartIsBack";
        static readonly string Mine = Path.Combine(Engine.Home, "Boton de inicio");

        static string[] Folders()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), exe = Look.StartAllBackExe();
            return new[] { exe == null ? null : Path.Combine(Path.GetDirectoryName(exe), "Orbs"), Path.Combine(local, @"StartAllBack\Orbs"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"StartAllBack\Orbs") }.Where(d => d != null && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>El valor donde está apuntado el dibujo y el archivo al que lleva. null si no se reconoce.</summary>
        static (string name, string data, string file)? Find()
        {
            using var root = Engine.Root("HKCU");
            using var k = root.OpenSubKey(Key);
            if (k == null) return null;
            foreach (var n in k.GetValueNames().Where(n => n.Contains("Orb", StringComparison.OrdinalIgnoreCase)).OrderBy(n => n.Equals("OrbBitmap", StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                if (k.GetValueKind(n) is not (RegistryValueKind.String or RegistryValueKind.ExpandString) || k.GetValue(n) is not string v || v.Length < 5) continue;
                string open = Environment.ExpandEnvironmentVariables(v.Trim('"'));
                if (Path.GetExtension(open).ToLowerInvariant() is not (".png" or ".bmp" or ".orb" or ".svg")) continue;
                if (Path.IsPathRooted(open)) { if (File.Exists(open)) return (n, v, open); continue; }
                string at = Folders().Select(d => Path.Combine(d, open)).FirstOrDefault(File.Exists);
                if (at != null) return (n, v, at);
            }
            return null;
        }

        static bool Trouble(Exception ex) => Engine.IsError(ex) || ex is ArgumentException;

        public static bool Ready() { try { return Look.HasStartAllBack && Find() != null; } catch (Exception ex) when (Trouble(ex)) { return false; } }

        /// <summary>El dibujo que usa ahora, o null.</summary>
        public static string Now() { try { return Find()?.file; } catch (Exception ex) when (Trouble(ex)) { return null; } }

        /// <summary>Lo que se ve en StartAllBack, para poder ayudar si no se reconoce. Solo los nombres y los dibujos, nada más.</summary>
        public static string Why()
        {
            try
            {
                using var root = Engine.Root("HKCU");
                using var k = root.OpenSubKey(Key);
                if (k == null) return "No encuentro los ajustes de StartAllBack.";
                var seen = k.GetValueNames().Where(n => n.Contains("Orb", StringComparison.OrdinalIgnoreCase) || (k.GetValue(n) is string v && (v.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || v.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)))).Select(n => n + " = " + k.GetValue(n)).Take(6).ToList();
                return seen.Count == 0 ? "StartAllBack no tiene apuntado ningún dibujo." : L.F("Lo que veo: {0}", string.Join(" · ", seen));
            }
            catch (Exception ex) when (Trouble(ex)) { return ex.Message; }
        }

        /// <summary>Pone el dibujo. El de antes queda apuntado en la copia. Se ve al reiniciar el Explorador.</summary>
        public static void Set(string file)
        {
            var at = Find() ?? throw new InvalidDataException("No reconozco cómo guarda StartAllBack su botón. Elígelo allí.");
            // Con un nombre nuevo cada vez: así no se queda el dibujo viejo.
            string name = Path.GetFileNameWithoutExtension(file) + ".png";
            string value;
            if (Path.IsPathRooted(Environment.ExpandEnvironmentVariables(at.data.Trim('"')))) { Directory.CreateDirectory(Mine); value = Path.Combine(Mine, name); File.Copy(file, value, true); }
            else { File.Copy(file, Path.Combine(Path.GetDirectoryName(at.file), name), true); value = name; }
            Look.SetOne(Look.Orb, Key, at.name, value, RegistryValueKind.String);
        }

        /// <summary>De un PNG normal salen los tres dibujos: normal, con el ratón encima (más claro) y pulsado (más pequeño y oscuro).</summary>
        public static byte[] Strip(BitmapSource one, int side)
        {
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var d = v.RenderOpen())
                for (int i = 0; i < 3; i++)
                {
                    double most = side * (i == 2 ? .9 : .98), k = Math.Min(most / one.PixelWidth, most / one.PixelHeight), w = one.PixelWidth * k, h = one.PixelHeight * k;
                    var r = new Rect((side - w) / 2, i * side + (side - h) / 2, w, h);
                    d.DrawImage(one, r);
                    if (i == 0) continue;
                    d.PushOpacityMask(new ImageBrush(one) { Stretch = Stretch.Fill });
                    d.DrawRectangle(new SolidColorBrush(i == 1 ? Color.FromArgb(56, 255, 255, 255) : Color.FromArgb(56, 0, 0, 0)), null, r);
                    d.Pop();
                }
            var b = new RenderTargetBitmap(side, side * 3, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using var ms = new MemoryStream();
            e.Save(ms);
            return ms.ToArray();
        }
    }
}
