using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace IconStudio
{
    /// <summary>La pantalla de carga. Va en su propio hilo para que la barra se mueva mientras la app lee sus carpetas.</summary>
    public sealed class Splash
    {
        const double Wide = 836, High = 470;
        Window _w;
        Border _bar;
        TextBlock _say;
        double _track;
        readonly System.Diagnostics.Stopwatch _since = System.Diagnostics.Stopwatch.StartNew();

        public static Splash Show(byte[] picture)
        {
            var s = new Splash();
            using var ready = new ManualResetEventSlim();
            var t = new Thread(() => { try { s.Build(picture); s._w.Show(); } catch (Exception) { s._w = null; } finally { ready.Set(); } if (s._w != null) Dispatcher.Run(); }) { IsBackground = true, Name = "Carga" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            ready.Wait(4000);
            return s;
        }

        void Build(byte[] picture)
        {
            var pic = new BitmapImage();
            pic.BeginInit(); pic.StreamSource = new System.IO.MemoryStream(picture); pic.CacheOption = BitmapCacheOption.OnLoad; pic.EndInit(); pic.Freeze();
            var shine = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            foreach (var (c, o) in new[] { ("#FDA4CF", 0d), ("#C4A7FF", .28), ("#8FD3FF", .52), ("#98F0C4", .76), ("#FFE08A", 1d) }) shine.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c), o));
            shine.Freeze();
            _track = Wide * .27;
            _bar = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = shine, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2) };
            var track = new Border { Width = _track, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)), Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), Child = _bar, HorizontalAlignment = HorizontalAlignment.Center };
            _say = new TextBlock { Text = L.T("Cargando…"), Foreground = Brushes.White, FontFamily = new FontFamily("Tahoma"), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 0) };
            var low = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, High * .833, 0, 0) };
            low.Children.Add(track); low.Children.Add(_say);
            var g = new Grid();
            g.Children.Add(low);
            _w = new Window
            {
                Title = "Personal Studio", Width = Wide, Height = High, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Opacity = 0,
                Content = new Border { CornerRadius = new CornerRadius(22), Background = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Child = g }
            };
            RenderOptions.SetBitmapScalingMode(_w, BitmapScalingMode.HighQuality);
            _w.Loaded += (s, e) => _w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        /// <summary>Hasta dónde ha llegado, de 0 a 1, y qué está haciendo.</summary>
        public void Step(double part, string what)
        {
            _w?.Dispatcher.BeginInvoke(new Action(() =>
            {
                _say.Text = L.T(what);
                _bar.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(Math.Max(12, (_track - 6) * Math.Clamp(part, 0, 1)), TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase() });
            }));
        }

        /// <summary>Se va con un fundido. Si todo ha cargado enseguida, espera lo justo para que no parezca un parpadeo.</summary>
        public void Close(Action shown)
        {
            if (_w == null) { shown(); return; }
            var main = Dispatcher.CurrentDispatcher;
            var wait = TimeSpan.FromMilliseconds(Math.Max(260, 1100 - _since.ElapsedMilliseconds));
            var t = new DispatcherTimer { Interval = wait };
            t.Tick += (s, e) =>
            {
                t.Stop();
                shown();
                _w.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(240));
                    a.Completed += (o, x) => { _w.Close(); Dispatcher.CurrentDispatcher.InvokeShutdown(); };
                    _w.BeginAnimation(UIElement.OpacityProperty, a);
                }));
            };
            t.Start();
        }
    }
}
