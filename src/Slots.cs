using System;
using System.Collections.Generic;
using System.Linq;

namespace IconStudio
{
    public enum Way { Shell, Clsid, Known, Drive, Files, Link, App }

    /// <summary>Un sitio de Windows donde se puede poner un icono.</summary>
    public sealed class Slot
    {
        public string Id, Name, Group, Note;
        public Way Way;
        public int[] ShellIds = Array.Empty<int>();    // Shell Icons (necesita permiso de administrador)
        public string Clsid;                           // identificador del elemento en el Explorador
        public string Value;                           // valor dentro de DefaultIcon ("" = el normal)
        public Guid Folder;                            // carpeta personal
        public string[] Ext = Array.Empty<string>();
        public string[] Words = Array.Empty<string>(); // palabras para reconocer el archivo al importar
        public bool Unsure;                            // Windows puede no hacer caso
        public bool NeedsAdmin => ShellIds.Length > 0;
    }

    public static class Slots
    {
        public const string Folders = "Carpetas", Pc = "Este equipo", Disks = "Discos", Bin = "Papelera",
            Links = "Accesos directos", Types = "Tipos de archivo", Apps = "Aplicaciones";
        public static readonly string[] Groups = { Folders, Pc, Disks, Bin, Links, Types, Apps };

        static Slot Shell(string id, string name, string group, string note, string words, params int[] ids) =>
            new Slot { Id = id, Name = name, Group = group, Note = note, Way = Way.Shell, ShellIds = ids, Words = words.Split(' ') };

        static Slot Item(string id, string name, string group, string clsid, string words, bool unsure = false, string value = "") =>
            new Slot { Id = id, Name = name, Group = group, Way = Way.Clsid, Clsid = clsid, Value = value, Unsure = unsure, Words = words.Split(' '),
                       Note = unsure ? "En algunas versiones de Windows 11 este no cambia." : "" };

        static Slot Known(string id, string name, string folder, string clsid, string words) =>
            new Slot { Id = id, Name = name, Group = Folders, Way = Way.Known, Folder = new Guid(folder), Clsid = clsid, Words = words.Split(' '),
                       Note = "Cambia tu carpeta de verdad y la del panel izquierdo del Explorador." };

        static Slot Drive(string id, string name, string note, string words, params int[] ids) =>
            new Slot { Id = id, Name = name, Group = Disks, Way = Way.Drive, Note = note, ShellIds = ids, Words = words.Split(' ') };

        static Slot File(string id, string name, string ext, string words) =>
            new Slot { Id = id, Name = name, Group = Types, Way = Way.Files, Ext = ext.Split(' '), Words = words.Split(' '),
                       Note = "Para: {0}. Si el programa que los abre pone su propio dibujo, puede ganar el suyo." };

        public static readonly Slot[] All =
        {
            Shell("carpeta", "Carpeta normal", Folders, "Todas las carpetas de Windows que no tengan un icono propio.", "carpeta folder directory normal closed", 3),
            Shell("carpeta_abierta", "Carpeta abierta", Folders, "La que sale en el árbol del Explorador al desplegarla.", "carpeta_abierta folder_open open_folder abierta opened", 4),
            Known("documentos", "Documentos", "FDD39AD0-238F-46AF-ADB4-6C85480369C7", "{d3162b92-9365-467a-956b-92703aca08af}", "documentos documents mis_documentos"),
            Known("descargas", "Descargas", "374DE290-123F-4565-9164-39C4925E467B", "{088e3905-0323-4b02-9826-5d99428e115f}", "descargas downloads download"),
            Known("imagenes", "Imágenes", "33E28130-4E1E-4676-835A-98395C3BC3BB", "{24ad3ad4-a569-4530-98e1-ab02f9417aa8}", "imagenes pictures fotos photos"),
            Known("musica", "Música", "4BD8D571-6D19-48D3-BE97-422220080E43", "{3dfdf296-dbec-4fb4-81d1-6a3438bcf4de}", "musica music canciones"),
            Known("videos", "Vídeos", "18989B1D-99B5-455B-841C-AB7C74E4DDFC", "{f86fa3ab-70d2-4fc7-9c99-fcbf05467f3a}", "videos movies peliculas"),
            Known("escritorio", "Escritorio", "B4BFCC3A-DB2C-424C-B029-7FE99A87C641", "{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}", "escritorio desktop"),

            Item("equipo", "Este equipo", Pc, "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "este_equipo equipo this_pc thispc computer my_computer pc ordenador"),
            Item("usuario", "Tu usuario", Pc, "{59031a47-3f72-44a7-89c5-5595fe6b30ee}", "usuario user user_folder profile"),
            Item("red", "Red", Pc, "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", "red network"),
            Item("panel", "Panel de control", Pc, "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}", "panel_de_control control_panel controlpanel panel"),
            Item("inicio", "Inicio del Explorador", Pc, "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "inicio home quick_access acceso_rapido", true),
            Item("galeria", "Galería del Explorador", Pc, "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "galeria gallery", true),

            Drive("disco_windows", "Disco de Windows", "El disco donde está Windows, normalmente C:.", "disco_windows system_drive drive_c windows_drive disco_c local_disk_c"),
            Drive("ssd", "SSD", "Tus discos SSD. La app los distingue sola.", "ssd solid_state nvme"),
            Drive("hdd", "Disco duro", "Tus discos duros normales. También vale de reserva para los discos nuevos.", "hdd hard_drive disco_duro harddrive disk drive disco local_disk", 8),
            Drive("usb", "USB", "Pendrives y discos por USB, también los que conectes más adelante.", "usb pendrive removable flash_drive unidad_usb", 7),
            Drive("dvd", "CD y DVD", "Lector de discos.", "dvd cd cdrom optical bluray", 11),
            Drive("disco_red", "Disco de red", "Unidades compartidas de otro equipo.", "disco_red network_drive unidad_de_red", 9),

            Item("papelera", "Papelera vacía", Bin, "{645FF040-5081-101B-9F08-00AA002F954E}", "papelera_vacia papelera recycle_bin_empty recycle_bin trash_empty bin_empty recyclebin trash empty", false, "empty"),
            Item("papelera_llena", "Papelera llena", Bin, "{645FF040-5081-101B-9F08-00AA002F954E}", "papelera_llena recycle_bin_full trash_full bin_full full recyclebin_full", false, "full"),

            new Slot { Id = "flecha", Name = "Flecha de acceso directo", Group = Links, Way = Way.Link, ShellIds = new[] { 29 },
                       Words = "flecha shortcut acceso_directo arrow overlay shortcut_arrow link".Split(' '),
                       Note = "El dibujito que Windows pone en la esquina de cada acceso directo. Los programas concretos están en «Tus programas»." },

            Shell("archivo", "Archivo sin programa", Types, "Los archivos que Windows no sabe con qué abrir.", "archivo file unknown desconocido default_file generic", 0),
            File("texto", "Texto", ".txt .md .log .ini .cfg", "texto text txt notepad"),
            File("word", "Word", ".doc .docx .rtf .odt", "word docx doc writer"),
            File("excel", "Excel", ".xls .xlsx .csv .ods", "excel xlsx xls hoja spreadsheet calc"),
            File("powerpoint", "PowerPoint", ".ppt .pptx .odp", "powerpoint pptx ppt presentacion presentation"),
            File("pdf", "PDF", ".pdf", "pdf acrobat"),
            File("imagen", "Imagen", ".jpg .jpeg .png .gif .bmp .webp .tif .tiff .heic", "imagen image jpg png photo_file picture_file"),
            File("audio", "Audio", ".mp3 .wav .flac .m4a .ogg .aac .wma", "audio mp3 sound sonido music_file"),
            File("video", "Vídeo", ".mp4 .mkv .avi .mov .wmv .webm .m4v", "video mp4 movie_file video_file"),
            File("comprimido", "Comprimido", ".zip .rar .7z .tar .gz", "comprimido zip rar 7z archive compressed"),
            File("web", "Página web", ".html .htm .url", "web html htm internet url browser"),
            File("codigo", "Código", ".js .ts .py .cs .json .xml .css .cpp .ps1 .bat .cmd", "codigo code script json xml js py"),
            File("iso", "Imagen de disco", ".iso .img", "iso img disc_image disk_image"),
        };

        public static Slot Find(string id) => All.FirstOrDefault(s => s.Id == id);

        /// <summary>Sin tildes, en minúsculas y con guiones bajos en vez de espacios.</summary>
        public static string Plain(string text)
        {
            var letters = (text ?? "").Normalize(System.Text.NormalizationForm.FormD)
                .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                .Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
            string s = new string(letters.ToArray());
            while (s.Contains("__")) s = s.Replace("__", "_");
            return s.Trim('_');
        }

        // Palabras que casi no dicen nada: solo cuentan si no hay otra mejor ("USB drive" es un USB).
        static readonly HashSet<string> Vague = new HashSet<string> { "folder", "file", "drive", "disk", "disco", "directory", "carpeta", "archivo", "normal", "closed", "link", "empty", "full", "internet", "sound", "code" };

        /// <summary>Adivina para qué es un icono por el nombre del archivo. null = no se sabe.</summary>
        public static Slot Guess(string fileName)
        {
            string name = Plain(fileName);
            var exact = All.FirstOrDefault(s => s.Id == name || s.Words.Contains(name));
            if (exact != null) return exact;
            string padded = "_" + name + "_";
            return All.SelectMany(s => s.Words.Append(s.Id).Where(w => w.Length > 1 && padded.Contains("_" + w + "_")).Select(w => (s, w)))
                .OrderByDescending(p => Vague.Contains(p.w) ? 1 : p.w.Length).Select(p => p.s).FirstOrDefault();
        }

        /// <summary>Lo que Windows no deja cambiar por las buenas.</summary>
        public static readonly (string name, string why)[] Impossible =
        {
            ("Configuración, Tienda y las apps de la Tienda", "Su icono va dentro de la propia app, protegida por Windows."),
            ("Botón de Inicio, buscador e iconos junto al reloj", "Los dibuja Windows o StartAllBack. Si usas StartAllBack, el botón de Inicio se cambia en sus propios ajustes."),
            ("Dibujitos de los menús y botones del Explorador", "Están dentro de archivos de sistema. Habría que modificarlos, y eso no se toca."),
            ("El icono que un programa lleva dentro (.exe)", "Se cambia el de su acceso directo, no el del archivo."),
            ("Fotos y vídeos en vista grande", "Windows enseña la miniatura de la foto. El icono se ve en Lista y en Detalles."),
        };
    }
}
