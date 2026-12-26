using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

using Bloxstrap;
using Bloxstrap.Enums;
using Xunit;

using Point = System.Windows.Point;
using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>For tests that need the real screen. They run on GitHub, unless they need a graphics card too, and here when VUNE_SCREEN is set.</summary>
    internal class ScreenFact : FactAttribute
    {
        public ScreenFact(bool needsGraphicsCard = false)
        {
            if ((needsGraphicsCard || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") is null) && Environment.GetEnvironmentVariable("VUNE_SCREEN") is null)
                Skip = "Uses the real screen for a few seconds. Set VUNE_SCREEN=1 to run it.";
        }
    }

    /// <summary>Uses the title bar like a person would, with the real mouse.</summary>
    public class WindowControlTests
    {

        private const uint LeftDown = 0x02, LeftUp = 0x04;

        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(System.Drawing.Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);

        private static SettingsWindow _window = null!;

        /// <summary>Set once Windows moves or resizes the window with the mouse.</summary>
        private static readonly ManualResetEventSlim _held = new();

        /// <summary>Clicks and drags from another thread, because the window has to keep handling messages.</summary>
        private static void Mouse(Point from, Vector move = default, int clicks = 1)
        {
            var scale = PresentationSource.FromVisual(_window)!.CompositionTarget.TransformToDevice;
            var start = _window.PointToScreen(from);
            var delta = scale.Transform(move);

            // never click on anything that isn't ours
            var target = GetAncestor(WindowFromPoint(new((int)start.X, (int)start.Y)), 2);
            Assert.Equal(new WindowInteropHelper(_window).Handle, target);

            var input = Task.Run(() =>
            {
                SetCursorPos((int)start.X, (int)start.Y);
                Thread.Sleep(100);

                for (int i = 0; i < clicks; i++)
                {
                    _held.Reset();
                    mouse_event(LeftDown, 0, 0, 0, UIntPtr.Zero);

                    for (int step = 1; step <= 10 && move != default; step++)
                    {
                        Thread.Sleep(20);
                        double way = step * step / 100.0; // starts slowly, like a hand: the window doesn't follow the very first movement
                        SetCursorPos((int)(start.X + delta.X * way), (int)(start.Y + delta.Y * way));

                        if (step == 2)
                            _held.Wait(10000); // a slow window would only take hold once the mouse has let go
                    }

                    Thread.Sleep(30);
                    mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(30);
                }
            });

            while (!input.IsCompleted)
                Ui.Settle(50);

            input.GetAwaiter().GetResult();
            Ui.Settle(600);
        }

        /// <summary>A real screenshot, which includes what Windows draws: backdrop, corners and shadow.</summary>
        private static void Screenshot(string name)
        {
            if (Environment.GetEnvironmentVariable("VUNE_SHOTS") is not string folder)
                return;

            var corner = _window.PointToScreen(new Point());
            var size = PresentationSource.FromVisual(_window)!.CompositionTarget.TransformToDevice.Transform((Point)_window.RenderSize);

            using var bitmap = new Bitmap((int)size.X + 40, (int)size.Y + 40);
            using (var graphics = Graphics.FromImage(bitmap))
                graphics.CopyFromScreen((int)corner.X - 20, (int)corner.Y - 20, 0, 0, bitmap.Size);

            Directory.CreateDirectory(folder);
            bitmap.Save(Path.Combine(folder, $"Screen-{name}.png"));
        }

        [ScreenFact]
        public void Title_bar_moves_resizes_maximizes_restores_minimizes_and_closes() => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = Theme.Dark;
            App.State.Prop.SettingsWindow = new() { Left = 10, Top = 60, Width = 900, Height = 560 }; // has to fit on GitHub's 1024 x 768 screen

            _window = new SettingsWindow(false) { Topmost = true };
            _window.Show();
            HwndSource.FromHwnd(new WindowInteropHelper(_window).Handle)!.AddHook((IntPtr _, int message, IntPtr _, IntPtr _, ref bool _) =>
            {
                if (message == 0x0231) // WM_ENTERSIZEMOVE
                    _held.Set();

                return IntPtr.Zero;
            });
            Ui.Settle(1500);
            Screenshot("Normal");

            var title = new Point(350, 12); // the search box starts at about 500
            Point Button(int fromRight) => new(_window.ActualWidth - 46 * fromRight + 23, 16);

            Mouse(title, new Vector(60, 50));
            Assert.InRange(_window.Left, 65, 75);
            Assert.InRange(_window.Top, 105, 115);

            Mouse(new Point(_window.ActualWidth - 2, 300), new Vector(40, 0));
            Assert.InRange(_window.ActualWidth, 935, 945);

            Mouse(title, clicks: 2);
            Assert.Equal(WindowState.Maximized, _window.WindowState);
            Assert.Equal(ResizeMode.CanResize, _window.ResizeMode); // otherwise the taskbar button can't minimize it
            Screenshot("Maximized");

            Mouse(title, clicks: 2);
            Assert.Equal(WindowState.Normal, _window.WindowState);

            Mouse(Button(2));
            Assert.Equal(WindowState.Maximized, _window.WindowState);

            // dragging a maximized window restores it under the mouse
            Mouse(title, new Vector(0, 120));
            Assert.Equal(WindowState.Normal, _window.WindowState);

            Mouse(Button(3));
            Assert.Equal(WindowState.Minimized, _window.WindowState);
            _window.WindowState = WindowState.Normal;
            Ui.Settle(500);

            bool closing = false;
            _window.Closing += (_, e) => closing = e.Cancel = true; // really closing would shut the shared App down
            Mouse(Button(1));
            Assert.True(closing);

            _window.Hide();
        });
    }
}
