using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace IconStudio
{
    public partial class MainWindow
    {
        string _wLook, _wGroup = "Todos";

        void WidgetChange(Action<WidgetFile> edit) => Try(() => { WidgetStore.Change(edit); WidgetStore.Sync(); ShowPage("Widgets"); });

        /// <summary>Tu Spotify Widget, si está donde lo dejamos.</summary>
        static string MelodyIsland()
        {
            var root = Directory.GetParent(AppContext.BaseDirectory.TrimEnd('\\', '/'))?.Parent;
            string dir = root == null ? null : Path.Combine(root.FullName, "Melody Island", "Programa");
            return dir != null && Directory.Exists(dir) ? Directory.GetFiles(dir, "*.exe").FirstOrDefault() : null;
        }

        /// <summary>El primer hueco libre del escritorio, sin pisar otros widgets ni la barra.</summary>
        static void PlaceFree(WidgetItem w, List<WidgetItem> others)
        {
            var a = WidgetLayout.Inside(SystemParameters.WorkArea);
            w.X = a.Left + 176; w.Y = a.Top;        // deja sitio a los iconos del escritorio
            WidgetLayout.Fix(w, others, a);
        }

        UIElement WidgetsPage()
        {
            var f = WidgetStore.Load();
            _wLook ??= f.Look.Name;
            var look = f.Look.Name == _wLook ? f.Look : WidgetLook.Of(_wLook);
            var page = With(new StackPanel(), Head("Widgets"), Gap(Muted("Van en el escritorio, detrás de tus ventanas. No tocan tu barra de tareas.", 14), 0, 4, 0, 14));
            var master = With(new StackPanel(), SwitchRow("Widgets encendidos", f.On ? "Al apagarlos se cierran del todo y no gastan nada" : f.Items.Count > 0 ? L.F("Apagados: tienes {0} preparados. Enciéndelos aquí para verlos", f.Items.Count) : "Apagados. Al añadir uno se encienden solos", f.On, on => WidgetChange(x => { x.On = on; if (!on) { x.Editing = false; WidgetStore.SetAtStart(false); } })));
            if (f.On)
            {
                master.Children.Add(SwitchRow("Modo edición", "Para moverlos, cambiarles el tamaño y personalizarlos", f.Editing, on => WidgetChange(x => x.Editing = on)));
                master.Children.Add(SwitchRow("Ajustar a cuadrícula", "Se alinean solos al moverlos", f.Grid, on => WidgetChange(x => x.Grid = on)));
                master.Children.Add(SwitchRow("Modo libre", "Se quedan donde los sueltes, aunque se pisen", f.Free, on => WidgetChange(x => x.Free = on)));
                master.Children.Add(SwitchRow("Animaciones", "La mariposa, el gatito, la lámpara y los GIF", f.Moving, on => WidgetChange(x => x.Moving = on)));
                if (f.Moving) master.Children.Add(SwitchRow("Bajo consumo", "La mitad de dibujos por segundo, a la misma velocidad", f.Saver, on => WidgetChange(x => x.Saver = on)));
                if (f.Moving) master.Children.Add(SwitchRow("Quietas mientras juegas", "Con un juego o un vídeo a pantalla completa. Tapadas, bloqueado o con la pantalla apagada paran siempre", f.Calm, on => WidgetChange(x => x.Calm = on)));
                master.Children.Add(SwitchRow("Abrirlos con Windows", null, WidgetStore.AtStart(), on => Try(() => { WidgetStore.SetAtStart(on); ShowPage("Widgets"); })));
            }
            var box = Card(master);
            box.MaxWidth = 760; box.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(Gap(box, 0, 0, 0, 18));

            page.Children.Add(Section("widgets:Estilo", "Estilo", () =>
            {
                void Wear(string name) { _wLook = name; WidgetChange(x => { string font = x.Look.Font; x.Look = WidgetLook.Of(name); x.Look.Font = font; foreach (var i in x.Items) i.Look = null; }); }
                var rich = new WrapPanel(); var styles = new WrapPanel();
                foreach (var s in WidgetLook.Styles)
                {
                    if (!s.Rich) { styles.Children.Add(Chip(s.Name, s.Name == look.Name, () => Wear(s.Name))); continue; }
                    // Los de lujo se enseñan con su dibujo, que con el nombre solo no se sabe cómo son.
                    var tile = new Border { Width = 172, Padding = new Thickness(6, 6, 6, 8), Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(14), Cursor = System.Windows.Input.Cursors.Hand, Background = new SolidColorBrush(Color.FromRgb(28, 28, 30)), BorderThickness = new Thickness(2), BorderBrush = s.Name == look.Name ? Rainbow() : Brushes.Transparent };
                    var name = Text(s.Name, 12.5, null, true); name.HorizontalAlignment = HorizontalAlignment.Center; name.Margin = new Thickness(0, 5, 0, 0);
                    var mini = new WidgetItem { Kind = "reloj", W = 260, H = 136 };
                    tile.Child = With(new StackPanel(), new Viewbox { Height = 82, Stretch = Stretch.Uniform, Child = new WidgetFace(mini, s, null) { IsHitTestVisible = false } }, name);
                    tile.MouseLeftButtonUp += (o, e) => Wear(s.Name);
                    rich.Children.Add(tile);
                }
                return With(new StackPanel(), Gap(Text("De lujo: con textura y joyas", 15, null, true), 0, 0, 0, 8), rich, Gap(Text("Sencillos", 15, null, true), 0, 4, 0, 8), styles, Gap(Muted("Es para todos. Con el lápiz del modo edición cada uno puede llevar el suyo."), 0, 2, 0, 12));
            }, 0, L.F("· {0}", look.Name)));

            page.Children.Add(Gap(Text("Elige los tuyos", 18, null, true), 0, 0, 0, 10));
            var groups = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var g in WidgetKind.Groups) groups.Children.Add(Chip(g, g == _wGroup, () => { _wGroup = g; ShowPage("Widgets"); }));
            page.Children.Add(groups);
            var tiles = new WrapPanel();
            var wall = AllWalls.FirstOrDefault(w => w.Key == My.NowWall) ?? AllWalls.FirstOrDefault(w => w.Name == "Luna en calma") ?? AllWalls.FirstOrDefault();
            foreach (var k in WidgetKind.All.Where(k => _wGroup == "Todos" || k.Group == _wGroup))
            {
                int have = f.Items.Count(i => i.Kind == k.Id);
                var face = new WidgetFace(k.New(), look, null) { IsHitTestVisible = false };
                var stage = Rounded(wall == null ? null : Thumb(wall), 262, 186, 12);
                stage.Child = new Viewbox { Child = face, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(8) };
                var add = Btn(have == 0 ? "Añadir" : "Otro", () => WidgetChange(x => { var w = k.New(); if (k.Id == "spotify" && MelodyIsland() is string exe) w.Set["ruta"] = exe; PlaceFree(w, x.Items); x.Items.Add(w); x.On = true; }), have == 0);
                add.Margin = new Thickness(0);
                var row = new Grid { Margin = new Thickness(0, 10, 0, 0) };
                row.Children.Add(With(new StackPanel { VerticalAlignment = VerticalAlignment.Center }, Text(k.Name, 14, null, true), Muted(have > 0 ? L.F("Tienes {0}", have) : k.Note, 11.5)));
                add.HorizontalAlignment = HorizontalAlignment.Right;
                var both = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                if (have > 0)
                {
                    // Se quita el último que se añadió.
                    void Less() => WidgetChange(x => { int i = x.Items.FindLastIndex(o => o.Kind == k.Id); if (i >= 0) x.Items.RemoveAt(i); });
                    var last = f.Items.Last(i => i.Kind == k.Id);
                    bool written = last.Kind is "notas" or "tareas" or "avisos" or "agenda" or "habitos" or "animo" && (last.Lines.Count > 0 || last.Kind == "notas");
                    var less = Btn("Quitar", () => { if (written) Ask(L.F("¿Quitar {0}?", k.Name), "Se pierde lo que tiene escrito.", "Quitar", Less); else Less(); }, false, "Quita el último que añadiste");
                    less.Margin = new Thickness(0, 0, 6, 0);
                    both.Children.Add(less);
                }
                both.Children.Add(add);
                row.Children.Add(both);
                var c = Card(With(new StackPanel(), stage, row), 12);
                c.Margin = new Thickness(0, 0, 14, 14);
                if (have > 0) c.BorderBrush = Rainbow();
                tiles.Children.Add(c);
            }
            page.Children.Add(tiles);

            page.Children.Add(Gap(Text("Tus configuraciones", 18, null, true), 0, 6, 0, 10));
            var saved = new WrapPanel();
            saved.Children.Add(Btn("Guardar la de ahora…", () => AskName("¿Cómo se llama esta configuración?", "Mi escritorio", n => WidgetChange(x => x.Saved[n] = new WidgetSetup { Look = x.Look.Copy(), Items = Clone(x.Items) })), false));
            if (f.Items.Count > 1) saved.Children.Add(Btn("Ordenar los widgets", () => WidgetChange(x => WidgetLayout.Tidy(x.Items, WidgetLayout.Inside(SystemParameters.WorkArea))), false, "En columnas, sin pisarse"));
            foreach (var n in f.Saved.Keys)
            {
                saved.Children.Add(Btn(n, () => Ask(L.F("Poner «{0}»", n), "Cambia los widgets que tienes ahora por los de esta configuración.", "Poner", () => WidgetChange(x => { x.Look = x.Saved[n].Look; x.Items = Clone(x.Saved[n].Items); }))));
                saved.Children.Add(Btn("✕", () => Ask(L.F("¿Borrar «{0}»?", n), "Los widgets que tienes puestos se quedan.", "Borrar", () => WidgetChange(x => x.Saved.Remove(n))), false, L.F("Borrar {0}", n)));
            }
            if (f.Items.Count > 0) saved.Children.Add(Btn("Quitar todos los widgets", () => Ask("¿Quitar todos?", "Se pierden las notas y tareas que tengan. Las configuraciones guardadas se quedan.", "Quitar todos", () => WidgetChange(x => x.Items.Clear()))));
            page.Children.Add(saved);
            return Scroll(page);
        }

        static List<WidgetItem> Clone(List<WidgetItem> l)
        {
            var c = System.Text.Json.JsonSerializer.Deserialize<List<WidgetItem>>(System.Text.Json.JsonSerializer.Serialize(l));
            foreach (var i in c) i.Id = Guid.NewGuid().ToString("N");
            return c;
        }
    }
}
