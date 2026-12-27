using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace IconStudio
{
    /// <summary>Ajustes junto al programa; si Windows no deja, en los datos del usuario.</summary>
    public sealed class Settings
    {
        public string Theme { get; set; } = "Negro puro";
        public string Lang { get; set; }                // el idioma; sin elegir, el de Windows
        public HashSet<string> Off { get; set; } = new HashSet<string>();   // iconos que no se tocan
        public double Width { get; set; }
        public double Height { get; set; }
        public double? Left { get; set; }
        public double? Top { get; set; }
        public HashSet<string> Shut { get; set; } = new HashSet<string>();      // secciones cerradas
        public bool? Folded { get; set; }               // el menú de la izquierda; sin elegir, se pliega solo si falta sitio
        public string LastPack { get; set; }
        public HashSet<string> Likes { get; set; } = new HashSet<string>();     // fondos y temas favoritos
        public int WallFit { get; set; }
        public HashSet<string> Parts { get; set; } = new HashSet<string> { "Fondo", "Cursores", "Colores" };     // qué cambia un tema; iconos y widgets, cuando la persona quiera
        public bool LeaveBar { get; set; } = true;      // con StartAllBack: no tocar nada de la barra
        public bool WinRar { get; set; } = true;        // que WinRAR cambie con el tema
        public string NowWinRar { get; set; }
        public bool Splash { get; set; } = true;        // la pantalla de carga
        public HashSet<string> Dressed { get; set; } = new HashSet<string>();   // accesos de la app a los que ya se les puso el icono del pack
        public DateTime? IconsChanged { get; set; }     // para avisar de que falta reiniciar el Explorador
        // Lo que se ha puesto con la app, para enseñarlo y poder guardarlo como tema.
        public string NowTheme { get; set; }
        public string NowCursors { get; set; }
        public string NowWall { get; set; }
        public string NowOrb { get; set; }

        public static Settings Current { get; private set; } = new Settings();
        static string Main => Path.Combine(AppContext.BaseDirectory, "ajustes.json");
        static string Spare => Path.Combine(Engine.Home, "ajustes.json");

        public static void Load()
        {
            foreach (var p in new[] { Main, Spare })
                try
                {
                    if (!File.Exists(p)) continue;
                    Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(p)) ?? new Settings();
                    Current.Off ??= new HashSet<string>();
                    Current.Dressed ??= new HashSet<string>();
                    Current.Shut ??= new HashSet<string>();
                    Current.Likes ??= new HashSet<string>();
                    Current.Parts ??= new HashSet<string> { "Fondo", "Cursores", "Colores" };
                    return;
                }
                catch (Exception ex) when (Packs.IsFileError(ex) || ex is JsonException) { }
        }

        public static void Save()
        {
            string json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            foreach (var p in new[] { Main, Spare })
                try { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, json); return; }
                catch (Exception ex) when (Packs.IsFileError(ex)) { }
        }
    }
}
