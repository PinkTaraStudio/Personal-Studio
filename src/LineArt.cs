using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IconStudio
{
    /// <summary>Los dibujitos de los menús, en línea y hechos para el programa: salen igual en cualquier PC. Cuadro de 24 × 24.</summary>
    static class LineArt
    {
        public static readonly Dictionary<string, string> All = new Dictionary<string, string>
        {
            ["\uE80F"] = "M3,11.5 L12,3.5 L21,11.5 M5.5,10 V20.5 H10 V15 H14 V20.5 H18.5 V10",
            ["\uE790"] = "M12,3 A9,9 0 1 0 12,21 C14.2,21 14.2,19.2 13.5,18 C12.7,16.3 14,15 15.8,15 H18 A3,3 0 0 0 21,12 C21,7 17,3 12,3 Z M7.4,12.4 h.01 M9.2,7.8 h.01 M14.6,7.4 h.01",
            ["\uF012"] = "M4,8.5 L12,4.5 L20,8.5 V17 L12,21 L4,17 Z M4,8.5 L12,12.5 L20,8.5 M12,12.5 V21 M8,6.5 L16,10.5 V13.5",
            ["\uE8B9"] = "M3,7 A2,2 0 0 1 5,5 H9 L11.2,7.4 H19 A2,2 0 0 1 21,9.4 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 Z M12,16 C8.5,13.6 9,11 10.7,11 C11.5,11 12,11.8 12,12.2 C12,11.8 12.5,11 13.3,11 C15,11 15.5,13.6 12,16 Z",
            ["\uE8B0"] = "M5,3.5 L19.5,11 L12.8,12.9 L9.8,19.8 Z",
            ["\uE91B"] = "M5,4 H19 A2,2 0 0 1 21,6 V18 A2,2 0 0 1 19,20 H5 A2,2 0 0 1 3,18 V6 A2,2 0 0 1 5,4 Z M3.5,17 L9,11.5 L13.5,16 L16.5,13.2 L20.6,17 M15.8,8.4 A1.3,1.3 0 1 0 15.81,8.4",
            ["\uE782"] = "M12,3 A9,9 0 1 0 12.01,3 Z M8.4,8.4 H11 V11 H8.4 Z M13,8.4 H15.6 V11 H13 Z M8.4,13 H11 V15.6 H8.4 Z M13,13 H15.6 V15.6 H13 Z",
            ["\uE74C"] = "M4,4 H10.5 V10.5 H4 Z M4,13.5 H10.5 V20 H4 Z M13.5,13.5 H20 V20 H13.5 Z M16.8,3.2 L20.8,7.2 L16.8,11.2 L12.8,7.2 Z",
            ["\uE75B"] = "M4,5 H20 A1,1 0 0 1 21,6 V18 A1,1 0 0 1 20,19 H4 A1,1 0 0 1 3,18 V6 A1,1 0 0 1 4,5 Z M3,15 H21 M10,17 h.01 M14,17 h.01",
            ["\uE2B1"] = "M12,3 C12,3 5,10.6 5,15 A7,7 0 0 0 19,15 C19,10.6 12,3 12,3 Z M8.6,15.5 A3.4,3.4 0 0 0 11.4,18.6",
            ["\uE90F"] = "M4,7 H12.5 M17.5,7 H20 M15,4.5 V9.5 M4,17 H6.5 M11.5,17 H20 M9,14.5 V19.5 M4,12 H20",
            ["\uE777"] = "M4.3,12 A7.8,7.8 0 1 0 7,6.2 M4.2,4 V8.8 H9 M12,8 V12.3 L15,14",
            ["\uE713"] = "M12,9 A3,3 0 1 0 12.01,9 Z M12,5.4 A6.6,6.6 0 1 0 12.01,5.4 Z M12,2.6 V5.2 M12,18.8 V21.4 M2.6,12 H5.2 M18.8,12 H21.4 M5.35,5.35 L7.2,7.2 M16.8,16.8 L18.65,18.65 M5.35,18.65 L7.2,16.8 M16.8,7.2 L18.65,5.35",
            ["\uE771"] = "M4,4.5 H20 V15.5 H4 Z M12,15.5 V19.5 M8,19.5 H16 M8.5,12 L14.5,6.8 L16,8.3 L10,13.4 H8.5 Z",
            ["\uE7C9"] = "M4,20 L15,9 L17,11 L6,22 Z M17,3 V6 M15.5,4.5 H18.5 M20.5,8 V10.5 M19.2,9.2 H21.8 M10,3.5 V6 M8.8,4.7 H11.2",
            ["\uE962"] = "M12,3 A5.5,5.5 0 0 1 17.5,8.5 V15.5 A5.5,5.5 0 0 1 6.5,15.5 V8.5 A5.5,5.5 0 0 1 12,3 Z M12,6.5 V10",
            ["\uE72E"] = "M6,11 H18 V20.5 H6 Z M8.5,11 V7.5 A3.5,3.5 0 0 1 15.5,7.5 V11 M12,14.5 V17",
            ["\uE8D2"] = "M3.5,19 L9,5 L14.5,19 M5.5,14.5 H12.5 M20.5,12 V19 M20.5,15.5 A2.6,2.9 0 1 0 20.49,15.6",
            ["\uE7F4"] = "M3.5,4.5 H20.5 V16 H3.5 Z M12,16 V20 M8,20 H16",
            ["\uE8FC"] = "M4,4 H9.5 V9.5 H4 Z M4,14 H9.5 V19.5 H4 Z M13.5,5.5 H20 M13.5,8.3 H17.5 M13.5,15.5 H20 M13.5,18.3 H17.5",
            ["\uE767"] = "M4,9.5 V14.5 H7.5 L12.5,19 V5 L7.5,9.5 Z M15.5,9 A4.2,4.2 0 0 1 15.5,15 M18,6.5 A8,8 0 0 1 18,17.5",
            ["\uE776"] = "M12,3.6 A1.6,1.6 0 1 0 12.01,3.6 Z M4.5,8.6 L10,10 V14 L7.8,20.5 M19.5,8.6 L14,10 V14 L16.2,20.5 M10,14 H14",
            ["\uE700"] = "M4,6.5 H20 M4,12 H20 M4,17.5 H20",
            ["\uEC7A"] = "M9,4.5 A2,2 0 0 1 13,4.5 C13,5.6 12.4,5.8 12.4,7 H18 V11.6 C19.2,11.6 19.4,11 20.5,11 A2,2 0 0 1 20.5,15 C19.4,15 19.2,14.4 18,14.4 V20 H5 V7 H9.6 C9.6,5.8 9,5.6 9,4.5 Z",
        };

        // Los símbolos que van en medio de un texto. El segundo dato dice si van rellenos.
        static readonly Dictionary<string, (string d, bool full)> Signs = new Dictionary<string, (string, bool)>
        {
            ["♥"] = ("M12,20.5 C4.5,15 2.5,11.8 2.5,8.4 C2.5,5.4 4.8,3.5 7.3,3.5 C9.4,3.5 11.1,4.7 12,6.4 C12.9,4.7 14.6,3.5 16.7,3.5 C19.2,3.5 21.5,5.4 21.5,8.4 C21.5,11.8 19.5,15 12,20.5 Z", true),
            ["♡"] = ("M12,20.5 C4.5,15 2.5,11.8 2.5,8.4 C2.5,5.4 4.8,3.5 7.3,3.5 C9.4,3.5 11.1,4.7 12,6.4 C12.9,4.7 14.6,3.5 16.7,3.5 C19.2,3.5 21.5,5.4 21.5,8.4 C21.5,11.8 19.5,15 12,20.5 Z", false),
            ["💾"] = ("M4,4 H16.5 L20,7.5 V20 H4 Z M8,4 V9 H15 V4 M7.5,20 V13.5 H16.5 V20", false),
            ["↺"] = ("M5,12 A7.4,7.4 0 1 0 7.6,6.4 M4.6,4 V9 H9.6", false),
            ["⌫"] = ("M8,5 H21 V19 H8 L2.5,12 Z M11.5,9.2 L17,14.8 M17,9.2 L11.5,14.8", false),
            ["⧉"] = ("M9,9 H20 V20 H9 Z M5.5,15 H4 V4 H15 V5.5", false),
            ["✎"] = ("M4,20 L5,15.6 L16,4.6 L19.4,8 L8.4,19 Z M13.6,7 L17,10.4", false),
            ["🔒"] = ("M5.5,11 H18.5 V20.5 H5.5 Z M8.3,11 V7.6 A3.7,3.7 0 0 1 15.7,7.6 V11 M12,14.5 V17", false),
            ["🔓"] = ("M5.5,11 H18.5 V20.5 H5.5 Z M8.3,11 V7 A3.7,3.7 0 0 1 15.4,5.6 M12,14.5 V17", false),
            ["✕"] = ("M5.5,5.5 L18.5,18.5 M18.5,5.5 L5.5,18.5", false),
            ["✗"] = ("M5.5,5.5 L18.5,18.5 M18.5,5.5 L5.5,18.5", false),
            ["✓"] = ("M4,12.8 L9.5,18.3 L20,6.5", false),
            ["▢"] = ("M5,5 H19 V19 H5 Z", false),
        };

        /// <summary>Pone un texto y dibuja sus símbolos con el mismo color y tamaño que las letras. No dependen de las fuentes de cada PC.</summary>
        public static TextBlock Into(TextBlock t, string s)
        {
            s = L.T(s);
            if (string.IsNullOrEmpty(s) || !Signs.Keys.Any(s.Contains)) { t.Text = s; return t; }
            t.Inlines.Clear();
            var plain = new System.Text.StringBuilder();
            void Flush() { if (plain.Length > 0) { t.Inlines.Add(new Run(plain.ToString())); plain.Clear(); } }
            for (int i = 0; i < s.Length;)
            {
                var hit = Signs.Keys.FirstOrDefault(k => string.CompareOrdinal(s, i, k, 0, k.Length) == 0);
                if (hit == null) { plain.Append(s[i++]); continue; }
                Flush();
                var (d, full) = Signs[hit];
                var p = new Path { Data = Geometry.Parse(d), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
                p.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = t });
                if (full) p.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = t });
                var box = new Viewbox { Child = new Canvas { Width = 24, Height = 24, Children = { p } } };
                box.SetBinding(FrameworkElement.WidthProperty, new Binding("FontSize") { Source = t });
                box.SetBinding(FrameworkElement.HeightProperty, new Binding("FontSize") { Source = t });
                t.Inlines.Add(new InlineUIContainer(box) { BaselineAlignment = BaselineAlignment.Center });
                i += hit.Length;
            }
            Flush();
            return t;
        }

        /// <summary>Lo mismo para el contenido de un botón. Si no lleva símbolos, deja el texto tal cual.</summary>
        public static object Label(string s) { s = L.T(s); return s != null && Signs.Keys.Any(s.Contains) ? Into(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, s) : s; }
    }
}
