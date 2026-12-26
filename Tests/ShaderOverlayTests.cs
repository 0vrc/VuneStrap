using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

using Bloxstrap;
using Bloxstrap.Integrations.Shaders;
using Bloxstrap.Models;
using Bloxstrap.Models.Persistable;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>Shows the effects over a small window of its own, never over Roblox.</summary>
    public class ShaderOverlayTests : IDisposable
    {
        private const int WS_EX_TRANSPARENT = 0x20, WS_EX_NOREDIRECTIONBITMAP = 0x200000, WM_HOTKEY = 0x0312;

        private static readonly IntPtr RealPixels = new(-4);

        /// <summary>What the overlay takes for the active window of the game</summary>
        private IntPtr _active;

        private int _reports;

        public ShaderOverlayTests() => Ui.Run(() => { }); // points the app at the temp folder

        public void Dispose()
        {
            _active = IntPtr.Zero;
            File.Delete(App.Settings.FileLocation);
        }

        private static void Save(ShaderEffects? effects) =>
            File.WriteAllText(App.Settings.FileLocation, JsonSerializer.Serialize(new Settings { UseShaders = effects is not null, Shaders = effects ?? new() }));

        private void Start() => ShaderOverlay.Start(() => _active, () => Interlocked.Increment(ref _reports));

        [Fact]
        public void A_problem_is_reported_once_and_goes_no_further()
        {
            Save(new() { Contrast = 100 });
            _active = (IntPtr)1; // not a window
            Start();

            Assert.True(SpinWait.SpinUntil(() => _reports > 0, 5000));
            Thread.Sleep(1500); // it has tried again
            Assert.Equal(1, _reports);
        }

        [ScreenFact(needsGraphicsCard: true)]
        public void The_effects_follow_the_game_and_clicks_go_through()
        {
            using var game = new Game();
            Save(new() { Contrast = 100 });

            _active = (IntPtr)1;
            Start();
            Assert.True(SpinWait.SpinUntil(() => _reports > 0, 5000));
            Assert.Equal(Color.FromArgb(60, 60, 60), game.Colour());

            // after a problem it comes back on its own
            _active = game.Handle;
            game.WaitFor(x => x.R is > 30 and < 50);

            var overlay = FindOverlay();
            Assert.Equal(game.Client, Place(overlay));
            Assert.Equal(game.Handle, GetAncestor(WindowFromPoint(game.Middle), 2));
            Assert.NotEqual(overlay, GetForegroundWindow());

            game.Do(x => x.Location -= new Size(60, 40));
            Thread.Sleep(300);
            Assert.Equal(game.Client, Place(overlay));

            game.Do(x => x.ClientSize = new(260, 150));
            Thread.Sleep(300);
            Assert.Equal(game.Client, Place(overlay));
            Assert.InRange(game.Colour().R, 30, 50);

            // the settings were saved in the meantime
            Save(new() { Warmth = 100 });
            game.WaitFor(x => x.R > 62 && x.B < 55);

            // F8, without pressing it on this PC
            PostMessage(overlay, WM_HOTKEY, IntPtr.Zero, IntPtr.Zero);
            game.WaitFor(x => x.R == 60 && x.B == 60);
            PostMessage(overlay, WM_HOTKEY, IntPtr.Zero, IntPtr.Zero);
            game.WaitFor(x => x.B < 55);

            // another window is active
            _active = IntPtr.Zero;
            game.WaitFor(x => x.B == 60);
            Assert.False(IsWindowVisible(overlay));

            _active = game.Handle;
            game.WaitFor(x => x.B < 55);
            Save(null);
            game.WaitFor(x => x.B == 60);
            Assert.Equal(1, _reports);
        }

        private static IntPtr FindOverlay()
        {
            var found = IntPtr.Zero;

            EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out int process);
                int style = GetWindowLong(window, -20);

                if (process == Environment.ProcessId && IsWindowVisible(window) && (style & WS_EX_TRANSPARENT) != 0 && (style & WS_EX_NOREDIRECTIONBITMAP) != 0)
                    found = window;

                return true;
            }, IntPtr.Zero);

            Assert.NotEqual(IntPtr.Zero, found);
            return found;
        }

        private static Rectangle Place(IntPtr window)
        {
            var old = SetThreadDpiAwarenessContext(RealPixels);
            GetWindowRect(window, out var x);
            SetThreadDpiAwarenessContext(old);
            return Rectangle.FromLTRB(x.Left, x.Top, x.Right, x.Bottom);
        }

        /// <summary>A small grey window in the corner that never becomes the active one, on its own thread.</summary>
        private sealed class Game : IDisposable
        {
            private readonly Form _form;

            private readonly Thread _thread;

            public IntPtr Handle { get; }

            public Game()
            {
                var ready = new TaskCompletionSource<(Form, IntPtr)>();

                _thread = new Thread(() =>
                {
                    SetThreadDpiAwarenessContext(RealPixels);
                    var area = Screen.PrimaryScreen!.WorkingArea;
                    var form = new QuietForm { Text = "VuneStrap test", BackColor = Color.FromArgb(60, 60, 60), ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.Manual, ClientSize = new(320, 180) };
                    form.Location = new(area.Right - form.Width - 20, area.Bottom - form.Height - 20);

                    // a game draws all the time
                    var spot = new Panel { Size = new(8, 8), BackColor = Color.Teal };
                    form.Controls.Add(spot);
                    var timer = new System.Windows.Forms.Timer { Interval = 15 };
                    timer.Tick += (_, _) => spot.Left = (spot.Left + 3) % 100;
                    timer.Start();

                    form.Shown += (_, _) => ready.SetResult((form, form.Handle));
                    Application.Run(form);
                });
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();

                (_form, Handle) = ready.Task.Result;
                WaitFor(x => x.R == 60);
            }

            public void Do(Action<Form> action) => _form.Invoke(() => action(_form));

            public Rectangle Client => (Rectangle)_form.Invoke(() => _form.RectangleToScreen(_form.ClientRectangle))!;

            public Point Middle => new(Client.X + Client.Width / 2, Client.Y + Client.Height / 2);

            /// <summary>What the person sees in the middle of the window</summary>
            public Color Colour()
            {
                var old = SetThreadDpiAwarenessContext(RealPixels);
                using var pixel = new Bitmap(1, 1);
                using (var graphics = Graphics.FromImage(pixel))
                    graphics.CopyFromScreen(Middle, default, pixel.Size);

                SetThreadDpiAwarenessContext(old);
                return pixel.GetPixel(0, 0);
            }

            public void WaitFor(Func<Color, bool> colour)
            {
                if (!SpinWait.SpinUntil(() => colour(Colour()), 5000))
                    Assert.Fail($"The window still looks like {Colour()}");
            }

            public void Dispose()
            {
                Do(x => x.Close());
                _thread.Join();
            }

            private sealed class QuietForm : Form
            {
                protected override bool ShowWithoutActivation => true;
            }
        }

        private struct Sides
        {
            public int Left, Top, Right, Bottom;
        }

        private delegate bool EachWindow(IntPtr window, IntPtr data);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EachWindow action, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Sides place);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr a, IntPtr b);
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    }
}
