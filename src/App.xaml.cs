using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace IconStudio
{
    public partial class App : Application
    {
        Mutex _one;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var a = e.Args;
            Settings.Load();
            L.Use(Settings.Current.Lang);
            // Segunda copia con permiso de administrador: escribe lo justo y se cierra. No abre ventana.
            if (a.Length == 2 && a[0] == "--permiso") { Shutdown(Engine.AdminJob(a[1])); return; }
            // Para usarla desde un acceso directo: --poner "Nombre del pack" o --quitar
            if (a.Length > 0 && (a[0] == "--poner" || a[0] == "--quitar")) { Shutdown(Quiet(a)); return; }

            DispatcherUnhandledException += (s, x) =>
            {
                x.Handled = true;
                MessageBox.Show(L.F("Ha pasado algo inesperado:\n\n{0}", x.Exception.Message), "Personal Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
            };
            if (a.Length == 1 && a[0] == "--widgets") { if (!WidgetHost.Start()) Shutdown(); return; }
            _one = new Mutex(true, @"Local\PinkTaraStudio.PersonalStudio", out bool first);
            if (!first) { MessageBox.Show(L.T("Personal Studio ya está abierto."), "Personal Studio"); Shutdown(); return; }
            var splash = Settings.Current.Splash ? Splash.Show(IconStudio.MainWindow.ReadResource("carga.jpg")) : null;
            if (splash == null) { MainWindow = new MainWindow(); MainWindow.Show(); return; }
            // Cada paso deja la barra donde toca de verdad.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            splash.Step(.08, "Abriendo tus iconos…");
            var main = new MainWindow();
            MainWindow = main;
            main.Warm(splash.Step);
            splash.Close(() => { ShutdownMode = ShutdownMode.OnMainWindowClose; main.Show(); main.Activate(); });
        }

        static int Quiet(string[] a)
        {
            Report r;
            try
            {
                if (a[0] == "--quitar") r = Engine.Restore();
                else
                {
                    var pack = Packs.All().FirstOrDefault(p => a.Length > 1 && string.Equals(p.Name, a[1], StringComparison.OrdinalIgnoreCase));
                    if (pack == null) return 2;
                    r = Engine.Apply(pack, Settings.Current.Off);
                }
            }
            catch (Exception ex) when (Packs.IsFileError(ex) || ex is System.Text.Json.JsonException || ex is InvalidDataException) { r = new Report(); r.Fail("Personal Studio", ex.Message); }
            try { File.WriteAllLines(Path.Combine(Engine.Home, "ultimo.txt"), r.Lines.Select(l => (l.Ok ? "bien   " : "FALLO  ") + l.Name + (string.IsNullOrEmpty(l.Text) ? "" : ": " + l.Text))); }
            catch (Exception ex) when (Packs.IsFileError(ex)) { }
            return r.Bad == 0 ? 0 : 1;
        }
    }
}
