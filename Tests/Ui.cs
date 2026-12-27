using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;

using Bloxstrap;
using Bloxstrap.AppData;
using Bloxstrap.Extensions;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)] // App keeps its settings in statics

namespace VuneStrap.Tests
{
    /// <summary>
    /// Hosts the real app resources on one STA thread, pointed at an empty temp folder.
    /// Nothing here changes the registry, an installed copy or Roblox's files, or reaches the network.
    /// </summary>
    internal static class Ui
    {
        public static readonly string Folder = Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName());

        /// <summary>Set VUNE_SHOTS to a folder to keep a PNG of everything the tests render.</summary>
        private static readonly string? _shots = Environment.GetEnvironmentVariable("VUNE_SHOTS");

        /// <summary>The addresses the app asked for during the current test.</summary>
        public static readonly ConcurrentQueue<string> Requests = new();

        /// <summary>Lets one test answer an address itself. Null leaves it to <see cref="Offline"/>.</summary>
        public static Func<string, HttpResponseMessage?> Server = _ => null;

        private static readonly List<string> _bindingErrors = new();

        private static Exception? _unhandled;

        // lazy, because the UI thread uses this class and would wait for its own static initialiser
        private static readonly Lazy<Dispatcher> _dispatcher = new(Start);

        [DllImport("user32")]
        private static extern bool DestroyWindow(IntPtr window);

        public static void Run(Action test) => _dispatcher.Value.Invoke(() =>
        {
            Requests.Clear();
            Server = _ => null;
            Bloxstrap.UI.ViewModels.Settings.ImportViewModel.FindSources = () => new(); // not this PC's real installs
            Bloxstrap.Integrations.Fleasion.InstalledPaths = () => Array.Empty<string>(); // the same
            Updater.IsBlocked = () => false;

            // with another test's unsaved changes, closing the settings window asks a question and waits for a click
            App.PendingSettingTasks.Clear();
            App.FastFlags.OriginalProp = new(App.FastFlags.Prop);

            try
            {
                test();
                Settle(50);
                Xunit.Assert.Equal("", string.Join("\n", _bindingErrors.Distinct()));
            }
            finally
            {
                // WPF searches everything that it has styled and is still in memory with every theme change, so a window that stays makes each later test slower.
                // Close() could ask a question first, and the settings window would shut the shared App down.
                var shuttingDown = typeof(Application).GetProperty("IsShuttingDown", BindingFlags.NonPublic | BindingFlags.Static)!;
                shuttingDown.SetValue(null, true);

                foreach (Window window in Application.Current.Windows)
                    DestroyWindow(new WindowInteropHelper(window).Handle);

                shuttingDown.SetValue(null, false);
                typeof(Wpf.Ui.Appearance.Theme).GetField("Changed", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null); // title bars never stop listening

                _bindingErrors.Clear();
                _unhandled = null;
            }
        });

        private static Dispatcher Start()
        {
            var ready = new TaskCompletionSource<Dispatcher>();

            var thread = new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    Environment.SetEnvironmentVariable("TMP", Folder); // the app downloads its updates to the temp folder
                    Paths.Initialize(Folder);

                    // pack:// URIs resolve against the entry assembly, which is the test host here, and WPF has no public way to change that
                    typeof(Application).GetField("_resourceAssembly", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, typeof(App).Assembly);
                    typeof(BaseUriHelper).GetProperty("ResourceAssembly", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, typeof(App).Assembly);

                    typeof(App).GetProperty(nameof(App.LaunchSettings))!.SetValue(null, new LaunchSettings(Array.Empty<string>()));

                    // constructing an Application also queues its OnStartup, which looks for an installed copy and opens the installer
                    var queued = new List<DispatcherOperation>();
                    DispatcherHookEventHandler collect = (_, e) => queued.Add(e.Operation);
                    Dispatcher.CurrentDispatcher.Hooks.OperationPosted += collect;
                    var app = new App();
                    Dispatcher.CurrentDispatcher.Hooks.OperationPosted -= collect;
                    queued.ForEach(x => x.Abort());

                    // what the app prepares there for its windows
                    Locale.Initialize();
                    Locale.Set(Environment.GetEnvironmentVariable("VUNE_LOCALE") ?? "nil"); // to look at another language
                    ApplicationConfiguration.Initialize();

                    typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(App.HttpClient, new Offline());
                    App.HttpClient.Timeout = TimeSpan.FromSeconds(3); // nothing here takes longer, except a download that is stuck on purpose

                    App.RemoteData.LoadedState = Bloxstrap.Enums.GenericTriState.Failed; // or every settings window would wait for it, and stay in memory

                    app.InitializeComponent();

                    // the app's own handler opens a dialog and waits for a click
                    app.DispatcherUnhandledException -= (DispatcherUnhandledExceptionEventHandler)Delegate.CreateDelegate(typeof(DispatcherUnhandledExceptionEventHandler), app, "GlobalExceptionHandler");
                    app.DispatcherUnhandledException += (_, e) => { e.Handled = true; _unhandled ??= e.Exception; };

                    // saving writes to Roblox's own files, so give it an empty folder instead of this PC's
                    string roblox = Directory.CreateDirectory(Path.Combine(Folder, "Roblox")).FullName;
                    var field = typeof(CommonAppData).GetField("<AppDataDirectory>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!;
                    field.SetValue(App.Distribution.RobloxPlayerData, roblox);
                    field.SetValue(App.Distribution.RobloxStudioData, roblox);
                    App.GlobalSettings.Load(); // makes a file from the built-in template
                    Xunit.Assert.True(App.GlobalSettings.Loaded && App.GlobalSettings.FileLocation.StartsWith(roblox));

                    PresentationTraceSources.Refresh();
                    PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
                    PresentationTraceSources.DataBindingSource.Listeners.Add(new BindingListener());

                    ready.SetResult(Dispatcher.CurrentDispatcher);
                }
                catch (Exception ex)
                {
                    ready.SetException(ex);
                    return;
                }

                Dispatcher.Run();
            }) { IsBackground = true };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            return ready.Task.GetAwaiter().GetResult();
        }

        /// <summary>Lets bindings, layout and animations run for a moment.</summary>
        public static void Settle(int milliseconds = 350)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);

            if (_unhandled is Exception exception)
            {
                _unhandled = null;
                throw new Exception("Unhandled exception in the app", exception);
            }
        }

        /// <summary>Shows a window where nobody sees it.</summary>
        public static void Show(Window window, int milliseconds = 350)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Left = -20000;
            window.Top = 0;
            window.Show();
            Settle(milliseconds);
        }

        public static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);

                if (child is T match)
                    yield return match;

                foreach (T nested in Descendants<T>(child))
                    yield return nested;
            }
        }

        /// <summary>Renders a window's content. Returns the binding errors since the last capture and the controls that a screen reader can't name.</summary>
        public static List<string> Capture(Window window, string name)
        {
            Settle();
            Save((FrameworkElement)window.Content, name);

            var errors = _bindingErrors.Distinct().Concat(Unnamed(window)).ToList();
            _bindingErrors.Clear();
            return errors;
        }

        private static IEnumerable<string> Unnamed(Window window) =>
            from control in Descendants<Control>(window)
            where control.IsVisible && control.Focusable && control.IsTabStop && control.TemplatedParent is null && control is ButtonBase or TextBoxBase or Selector or RangeBase or ListBoxItem
            let spoken = UIElementAutomationPeer.CreatePeerForElement(control)?.GetName()
            where spoken == "" || spoken?.StartsWith(nameof(Bloxstrap)) == true // a class name
            select $"{control.GetType().Name} '{control.Name}' has no name for screen readers, it says '{spoken}'";

        /// <summary>Renders what a popup would show without opening it, because Windows moves real popups onto the screen.</summary>
        public static void SavePopup(Popup popup, string name)
        {
            var content = (FrameworkElement)popup.Child;
            popup.Child = null;

            var host = new Window { Content = content, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, DataContext = popup.DataContext };
            Show(host);
            Save(content, name);

            host.Content = null;
            host.Close();
            popup.Child = content;
        }

        public static void Save(FrameworkElement element, string name)
        {
            var size = new Size(element.ActualWidth, element.ActualHeight);
            Xunit.Assert.True(size.Width > 0 && size.Height > 0, $"{name} has no size");

            // stands in for the Mica backdrop, which Windows draws and a render target can't see
            bool dark = App.Settings.Prop.Theme.GetFinal() == Bloxstrap.Enums.Theme.Dark;
            var backdrop = new SolidColorBrush(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3));

            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(backdrop, null, new Rect(size));
                context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size) }, null, new Rect(size));
            }

            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);

            if (_shots is null)
                return;

            Directory.CreateDirectory(_shots);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(_shots, name + ".png"));
            encoder.Save(stream);
        }

        /// <summary>Answers instead of the network, with just enough for the Deployment page to show a made-up version and no update.</summary>
        private class Offline : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string url = request.RequestUri!.ToString();
                Requests.Enqueue(url);

                if (Server(url) is HttpResponseMessage response)
                    return Task.FromResult(response);

                string answer = url.EndsWith("/versionStudio") ? "version-012732894899482c"
                    : url.EndsWith("/releases/latest") ? "{ \"tag_name\": \"v0.0.1\" }"
                    : url.Contains("/client-version/") ? "{ \"version\": \"0.700.0.7000000\", \"clientVersionUpload\": \"version-0123456789abcdef\" }"
                    : "{}";

                var content = new StringContent(answer);
                content.Headers.LastModified = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
                return Task.FromResult(new HttpResponseMessage { Content = content });
            }
        }

        private class BindingListener : TraceListener
        {
            public override void Write(string? message) { }

            public override void WriteLine(string? message) => _bindingErrors.Add(message ?? "");
        }
    }
}
