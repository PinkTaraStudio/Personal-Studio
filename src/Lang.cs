using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace IconStudio
{
    /// <summary>
    /// Los idiomas. El español va dentro del programa y es la clave; cada otro idioma es un archivo suelto en la carpeta «Idiomas».
    /// Languages. Spanish is built in and works as the key; every other language is a loose JSON file in the "Idiomas" folder.
    /// Lo que falte en un idioma sale en inglés, y si tampoco está, en español.
    /// </summary>
    public static class L
    {
        public sealed class Item { public string Code, Name; }

        static readonly Dictionary<string, string> None = new Dictionary<string, string>();
        static Dictionary<string, string> _main = None, _spare = None;
        static string Dir => Path.Combine(AppContext.BaseDirectory, "Idiomas");

        // Para quien traduzca: con PS_SIN_TRADUCIR=archivo.txt se apuntan ahí los textos que faltan. / For translators: logs missing strings.
        static readonly string Notes = Environment.GetEnvironmentVariable("PS_SIN_TRADUCIR");
        static readonly HashSet<string> _seen = new HashSet<string>();

        public static string Code { get; private set; } = "es";
        public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("es-ES");
        public static bool Rtl => Culture.TextInfo.IsRightToLeft;
        public static FlowDirection Flow => Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        public static List<Item> All()
        {
            var l = new List<Item> { new Item { Code = "es", Name = "Español" } };
            try
            {
                if (Directory.Exists(Dir))
                    foreach (var f in Directory.GetFiles(Dir, "*.json"))
                    {
                        string code = Path.GetFileNameWithoutExtension(f);
                        if (code != "es" && Read(code).TryGetValue("@nombre", out var name)) l.Add(new Item { Code = code, Name = name });
                    }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            return l.Take(1).Concat(l.Skip(1).OrderBy(i => i.Code == "en" ? 0 : 1).ThenBy(i => i.Name, StringComparer.InvariantCulture)).ToList();
        }

        /// <summary>Sin nada elegido, el idioma de Windows; si no lo tenemos, inglés.</summary>
        public static string Usual()
        {
            var c = CultureInfo.InstalledUICulture;
            foreach (var code in new[] { c.Name, c.TwoLetterISOLanguageName }) if (code == "es" || File.Exists(Path.Combine(Dir, code + ".json"))) return code;
            return File.Exists(Path.Combine(Dir, "en.json")) ? "en" : "es";
        }

        public static void Use(string code)
        {
            code = string.IsNullOrEmpty(code) || code.Any(x => !char.IsLetterOrDigit(x) && x != '-') ? Usual() : code;
            _main = Read(code);     // en español solo hay unas tildes: los archivos de los fondos no las llevan
            if (code != "es" && _main.Count == 0) code = "es";
            _spare = code is "es" or "en" ? None : Read("en");
            Code = code;
            try { Culture = CultureInfo.GetCultureInfo(code == "es" ? "es-ES" : _main.TryGetValue("@cultura", out var c) ? c : code); }
            catch (CultureNotFoundException) { Culture = CultureInfo.InvariantCulture; }
        }

        static Dictionary<string, string> Read(string code)
        {
            try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Dir, code + ".json"))) ?? None; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) { return None; }
        }

        /// <summary>Traduce un texto entero. Si no lo conoce (un nombre tuyo, una ruta…), lo deja igual.</summary>
        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (_main.TryGetValue(s, out var a) && !string.IsNullOrEmpty(a)) return a;
            if (_spare.TryGetValue(s, out var b) && !string.IsNullOrEmpty(b)) return b;
            if (Code != "es" && !string.IsNullOrEmpty(Notes) && _seen.Add(s)) try { File.AppendAllText(Notes, s.Replace("\n", "\\n") + "\n"); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { }
            return s;
        }

        /// <summary>Traduce una frase con huecos. Los trozos que van dentro también se traducen.</summary>
        public static string F(string s, params object[] parts)
        {
            string t = T(s);
            for (int i = 0; i < 2; i++, t = s)
                try { return string.Format(Culture, t, parts.Select(p => p is string x ? T(x) : p).ToArray()); }
                catch (FormatException) { }     // una traducción con los huecos mal puestos no puede tirar la app
            return s;
        }

        /// <summary>En minúsculas para ir en mitad de una frase, menos en alemán, que escribe los nombres con mayúscula.</summary>
        public static string Low(string s) => Culture.TwoLetterISOLanguageName == "de" ? T(s) : T(s).ToLower(Culture);

        /// <summary>Las iniciales de los días, empezando por el lunes.</summary>
        public static string[] Week() => Code == "es" ? new[] { "L", "M", "X", "J", "V", "S", "D" }
            : Enumerable.Range(1, 7).Select(i => Culture.DateTimeFormat.ShortestDayNames[i % 7]).ToArray();

        // ---------- Los textos fijos de la ventana ----------

        static readonly Dictionary<DependencyObject, (string text, string tip)> Fixed = new Dictionary<DependencyObject, (string, string)>();

        /// <summary>Pasa por la ventana y traduce lo escrito en el XAML. Recuerda el original para poder cambiar otra vez.</summary>
        public static void Dress(DependencyObject root)
        {
            if (Fixed.Count == 0) Learn(root);
            foreach (var (o, (text, tip)) in Fixed)
            {
                if (!string.IsNullOrEmpty(text)) { if (o is TextBlock t) t.Text = T(text); else if (o is ContentControl c) c.Content = T(text); }
                if (tip != null) ((FrameworkElement)o).ToolTip = T(tip);
            }
        }

        static void Learn(DependencyObject root)
        {
            {
                string text = root is TextBlock t && t.Inlines.Count <= 1 ? t.Text : root is ContentControl c && c.Content is string x ? x : null;
                string tip = (root as FrameworkElement)?.ToolTip as string;
                if (!string.IsNullOrEmpty(text) || tip != null) Fixed[root] = (text, tip);
            }
            foreach (var k in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().ToList()) Learn(k);
        }
    }
}
