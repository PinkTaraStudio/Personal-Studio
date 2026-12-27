using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;

namespace IconStudio
{
    public partial class MainWindow
    {
        /// <summary>Los botones de WinRAR, uno por cada pack. En WinRAR se elige una sola vez el tema «Personal Studio».</summary>
        UIElement WinRarPage()
        {
            var page = With(new StackPanel(), Head("WinRAR"), Gap(Muted("Los botones de WinRAR a juego con tu tema.", 14), 0, 4, 0, 16));
            string exe = Engine.WinRarExe();
            if (exe == null) { page.Children.Add(Muted("No encuentro WinRAR en este PC.", 14)); return Scroll(page); }
            bool ready = false;
            try { ready = Engine.RarChosen() == true; } catch (Exception ex) when (Expected(ex)) { }
            page.Children.Add(Gap(Card(With(new StackPanel(),
                Text(ready ? "WinRAR ya usa el tema «Personal Studio»" : "Esto se hace solo una vez", 17, null, true),
                Gap(Muted(ready ? "Pon el que quieras aquí abajo. Se ve al cerrar WinRAR y abrirlo otra vez." : "1. Pon uno de los temas de aquí abajo.\n2. Abre WinRAR y entra en Opciones → Temas.\n3. Elige «Personal Studio».\n\nDesde ese momento cambiará él solo.", 14), 0, 6, 0, 12),
                With(new WrapPanel(), Btn("Abrir WinRAR", () => { try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) when (Expected(ex)) { Tell("No se ha podido abrir", ex.Message); } })),
                SwitchRow("Que cambie solo con el tema", "Al poner un tema o un pack, WinRAR cambia también.", My.WinRar, on => { My.WinRar = on; Settings.Save(); }))), 0, 0, 0, 18));
            var cards = new WrapPanel();
            foreach (var p in _packs.Where(Engine.HasRar)) cards.Children.Add(RarCard(p));
            if (cards.Children.Count == 0) cards.Children.Add(Muted("No hay ninguno en la carpeta todavía."));
            page.Children.Add(cards);
            return Scroll(page);
        }

        UIElement RarCard(Pack p)
        {
            bool on = My.NowWinRar == p.Name;
            var faces = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Height = 124 };
            foreach (var n in new[] { "Add", "ExtractTo", "Test", "View", "Delete", "Find", "Wizard", "Info", "VirusScan", "Repair" })
                try { faces.Children.Add(Picture(Ico.Load(File.ReadAllBytes(Path.Combine(Engine.RarFolder(p), "Toolbar", n + ".png"))), 52)); }
                catch (Exception ex) when (Expected(ex)) { }
            var go = Btn(on ? "✓ Puesto" : "Poner", () =>
            {
                if (_busy) return;
                try { Engine.PutWinRar(p); Settings.Save(); ShowPage(_page); }
                catch (Exception ex) when (Expected(ex)) { Tell("No se ha podido", Engine.Explain(ex)); }
            }, !on);
            go.MinWidth = 108;
            go.HorizontalAlignment = HorizontalAlignment.Left;
            var card = Card(With(new StackPanel(), faces, Gap(Text(p.Name, 18, null, true), 0, 12, 0, 12), go), 18);
            card.Width = 372;
            card.Margin = new Thickness(0, 0, 16, 16);
            if (on) card.BorderBrush = Rainbow();
            return card;
        }
    }
}
