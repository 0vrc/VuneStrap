using System.Drawing;
using System.Windows.Forms;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.DirectComposition;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

#pragma warning disable CA1416 // ShaderOverlay.IsSupported covers the version of Windows

namespace Bloxstrap.Integrations.Shaders
{
    /// <summary>
    /// Shows Roblox with the effects, in a window of its own on top of the game that every click goes through. Nothing in Roblox is changed.
    /// It works while the game is the active window. F8 switches the effects off and on.
    /// </summary>
    internal sealed unsafe class ShaderOverlay : NativeWindow
    {
        private const string LOG_IDENT = "ShaderOverlay";

        private const int WM_HOTKEY = 0x0312, WM_PICTURE = 0x8000;

        private static readonly TimeSpan ShortestDelay = TimeSpan.FromSeconds(1);

        private readonly Func<IntPtr> _findGame;

        private Action? _onFailure;

        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };

        private Settings _settings = App.Settings.Prop;

        private DateTime _settingsChanged;

        private bool _hasHotkey, _isPaused;

        /// <summary>After a problem, for example a new graphics driver, the overlay tries again. Each time it waits twice as long.</summary>
        private TimeSpan _delay = ShortestDelay;

        private DateTime _nextTry;

        private ShaderRenderer? _renderer;

        private IDXGISwapChain1? _pictures;

        private ID3D11RenderTargetView? _target;

        /// <summary>Connects the pictures with the window for as long as it exists.</summary>
        private object[] _composition = Array.Empty<object>();

        /// <summary>The size of the output, and of the last picture of the whole window</summary>
        private Size _size, _windowSize;

        private WindowCapture? _capture;

        private HWND _game;

        /// <summary>Where the overlay is on the screen, or empty while it's hidden</summary>
        private Rectangle _place;

        /// <summary>Capturing one window needs Windows 10 version 1903.</summary>
        public static bool IsSupported => Environment.OSVersion.Version.Build >= 18362;

        /// <summary>Runs until VuneStrap closes. While there's nothing to show, it only looks ten times a second whether that has changed.</summary>
        /// <param name="findGame">Returns the window of the game while it's the active window, and otherwise zero</param>
        /// <param name="onFailure">Called when the effects can't be shown, once</param>
        public static void Start(Func<IntPtr> findGame, Action onFailure)
        {
            // with a thread of its own, nothing else in VuneStrap can hold up the pictures
            new Thread(() =>
            {
                // the real pixels, also on a second screen with another scale
                PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

                _ = new ShaderOverlay(findGame, onFailure);
                Application.Run();
            }) { IsBackground = true, Name = LOG_IDENT }.Start();
        }

        private ShaderOverlay(Func<IntPtr> findGame, Action onFailure)
        {
            _findGame = findGame;
            _onFailure = onFailure;

            CreateHandle(new()
            {
                Style = unchecked((int)WINDOW_STYLE.WS_POPUP),
                ExStyle = (int)(WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW
                    // clicks go through a layered window that is also transparent
                    | WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT
                    // everything that can be seen comes from Direct3D
                    | WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP)
            });

            _timer.Tick += (_, _) => Try(Update);
            _timer.Start();
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == WM_PICTURE)
                Try(Draw);
            else if (m.Msg == WM_HOTKEY)
                Try(() => { _isPaused = !_isPaused; Update(); });
            else
                base.WndProc(ref m);
        }

        /// <summary>A problem with the graphics card may only end the effects, and never the rest of the watcher.</summary>
        private void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"The effects stopped. Trying again in {_delay.TotalSeconds} seconds.");
                App.Logger.WriteException(LOG_IDENT, ex);

                Hide();
                ReleaseOutput();

                _onFailure?.Invoke();
                _onFailure = null;

                _nextTry = DateTime.UtcNow + _delay;
                _delay *= 2;
            }
        }

        private void Update()
        {
            ReadSettings();

            var game = _settings.UseShaders ? (HWND)_findGame() : default;

            // F8 belongs to the other programs again as soon as the game isn't in front
            if (_hasHotkey != !game.IsNull)
            {
                _hasHotkey = !game.IsNull;

                if (!_hasHotkey)
                    PInvoke.UnregisterHotKey((HWND)Handle, 0);
                else if (!PInvoke.RegisterHotKey((HWND)Handle, 0, HOT_KEY_MODIFIERS.MOD_NOREPEAT, (uint)Keys.F8))
                    App.Logger.WriteLine(LOG_IDENT, "Another program already uses F8");
            }

            if (game.IsNull || _isPaused || game != _game)
                Hide();

            if (game.IsNull || _isPaused || DateTime.UtcNow < _nextTry)
                return;

            if (_capture is null)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Showing the effects over window {(IntPtr)game}");

                var handle = (HWND)Handle;
                _renderer ??= new(needsGraphicsCard: true);
                _capture = new(_renderer.Device, game, () => PInvoke.PostMessage(handle, WM_PICTURE, 0, 0));
                _game = game;
            }
            else if (!_place.IsEmpty)
            {
                // the game can be moved without drawing anything new
                Show(FindPicture(out _));
            }
        }

        /// <summary>The settings can be changed while the game runs.</summary>
        private void ReadSettings()
        {
            var changed = File.GetLastWriteTimeUtc(App.Settings.FileLocation);

            if (changed == _settingsChanged)
                return;

            try
            {
                _settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(App.Settings.FileLocation)) ?? _settings;
                _settingsChanged = changed;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // it's just being saved, so the next look gets it
            }
        }

        private void Draw()
        {
            // the person may have left the game since the last look
            if (_capture is null || (HWND)_findGame() != _game)
            {
                Hide();
                return;
            }

            _capture.Read((picture, size) =>
            {
                _windowSize = size;
                var place = FindPicture(out var start);

                if (place.IsEmpty)
                    return;

                if (_size != place.Size)
                    SetSize(place.Size);

                _renderer!.Draw(picture, start.X, start.Y, _target!, place.Width, place.Height, _settings.Shaders ?? ShaderEffects.Presets[ShaderPreset.Vivid]); // null only in a file that someone edited by hand
                _pictures!.Present(0, 0).ThrowOnFailure();

                Show(place);
                _delay = ShortestDelay;
            });
        }

        /// <summary>Finds the place on the screen where the game draws, without its title bar.</summary>
        /// <param name="start">Where the game starts inside a picture of the whole window</param>
        private Rectangle FindPicture(out Point start)
        {
            RECT window;
            var corner = new Point();
            start = corner;

            if (!PInvoke.GetClientRect(_game, out var client) || !PInvoke.ClientToScreen(_game, ref corner)
                || PInvoke.DwmGetWindowAttribute(_game, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &window, (uint)sizeof(RECT)).Failed)
                return default;

            start = new(Math.Max(0, corner.X - window.left), Math.Max(0, corner.Y - window.top));
            int width = Math.Min(client.right, _windowSize.Width - start.X);
            int height = Math.Min(client.bottom, _windowSize.Height - start.Y);

            return width > 0 && height > 0 ? new(corner.X, corner.Y, width, height) : default;
        }

        private void SetSize(Size size)
        {
            ShaderRenderer.Release(_target);
            _target = null;

            if (_pictures is null)
                CreateOutput(size);
            else
                _pictures.ResizeBuffers(0, (uint)size.Width, (uint)size.Height, DXGI_FORMAT.DXGI_FORMAT_UNKNOWN, 0);

            var id = typeof(ID3D11Texture2D).GUID;
            _pictures!.GetBuffer(0, &id, out object texture);
            _target = _renderer!.CreateTarget((ID3D11Texture2D)texture);
            ShaderRenderer.Release(texture);

            _size = size;
        }

        private void CreateOutput(Size size)
        {
            var device = (IDXGIDevice1)_renderer!.Device;
            var id = typeof(IDXGIFactory2).GUID;
            device.GetAdapter(out var adapter);
            adapter.GetParent(&id, out object factory);

            var description = new DXGI_SWAP_CHAIN_DESC1
            {
                Width = (uint)size.Width,
                Height = (uint)size.Height,
                Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                SampleDesc = new() { Count = 1 },
                BufferUsage = DXGI_USAGE.DXGI_USAGE_RENDER_TARGET_OUTPUT,
                BufferCount = 2,
                SwapEffect = DXGI_SWAP_EFFECT.DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
                // Windows stops drawing a game that is behind something solid
                AlphaMode = DXGI_ALPHA_MODE.DXGI_ALPHA_MODE_PREMULTIPLIED
            };
            ((IDXGIFactory2)factory).CreateSwapChainForComposition(device, &description, null!, out _pictures);

            PInvoke.DCompositionCreateDevice(device, typeof(IDCompositionDevice).GUID, out object item).ThrowOnFailure();
            var composition = (IDCompositionDevice)item;
            composition.CreateTargetForHwnd((HWND)Handle, true, out var target);
            composition.CreateVisual(out var visual);
            visual.SetContent(_pictures);
            target.SetRoot(visual);
            composition.Commit();

            _composition = new object[] { visual, target, composition };
        }

        private void Show(Rectangle place)
        {
            if (place == _place || place.IsEmpty)
                return;

            var flags = SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW;

            // other windows that are always on top stay above it when it only moves
            if (!_place.IsEmpty)
                flags |= SET_WINDOW_POS_FLAGS.SWP_NOZORDER;

            PInvoke.SetWindowPos((HWND)Handle, HWND.HWND_TOPMOST, place.X, place.Y, place.Width, place.Height, flags);
            _place = place;
        }

        private void Hide()
        {
            if (_capture is null)
                return;

            PInvoke.ShowWindow((HWND)Handle, SHOW_WINDOW_CMD.SW_HIDE);
            _capture.Dispose();
            (_capture, _game, _place) = (null, default, default);
        }

        private void ReleaseOutput()
        {
            ShaderRenderer.Release(_composition);
            ShaderRenderer.Release(_target, _pictures);
            _renderer?.Dispose();

            _composition = Array.Empty<object>();
            (_target, _pictures, _renderer, _size) = (null, null, null, default);
        }
    }
}
