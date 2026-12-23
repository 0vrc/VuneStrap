using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Extensions;
using Bloxstrap.Integrations;
using Bloxstrap.Models.APIs.Roblox;
using Bloxstrap.Models.Entities;
using Bloxstrap.UI;
using Bloxstrap.UI.Elements.Bootstrapper;
using Bloxstrap.UI.Elements.ContextMenu;
using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.Elements.Editor;
using Bloxstrap.UI.ViewModels.Installer;
using Xunit;

using AboutWindow = Bloxstrap.UI.Elements.About.MainWindow;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using InstallerWindow = Bloxstrap.UI.Elements.Installer.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>
    /// Every window outside settings. Windows are shown off screen and only hidden, never closed:
    /// closing can shut the shared App down or open a modal "are you sure" box.
    /// </summary>
    public class WindowTests
    {
        private const string ThemeName = "Made up";

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Dialogs_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            void Shot(Window window, string name) => Snap(errors, window, $"{name}-{theme}");
            void Once(Window window, string name) => SnapOnce(errors, window, $"{name}-{theme}");

            string studio = App.RobloxState.Prop.Studio.VersionGuid;
            App.RobloxState.Prop.Studio.VersionGuid = "version-made-up"; // shows the Studio button too
            try { Once(new LaunchMenuDialog(), "LaunchMenuDialog"); }
            finally { App.RobloxState.Prop.Studio.VersionGuid = studio; }

            Once(new UninstallerDialog(), "UninstallerDialog");

            var nested = new InvalidOperationException(
                "Something went wrong while doing a made up thing with a rather long description that has to wrap over several lines of the dialog.",
                new IOException("The file C:\\Made\\Up\\Folder\\With\\A\\Very\\Long\\Name\\package.zip could not be read.",
                    new UnauthorizedAccessException("Access to the path is denied.")));

            Once(new ExceptionDialog(new Exception("Made up failure.")), "ExceptionDialog-short");
            Once(new ExceptionDialog(nested), "ExceptionDialog-long");
            Once(new ConnectivityDialog("Unable to connect to example.invalid", "A made up description. [A link](https://example.invalid)", MessageBoxImage.Warning, nested), "ConnectivityDialog");

            Once(new LanguageSelectorDialog(), "LanguageSelectorDialog");
            Once(new BloxshadeDialog(), "BloxshadeDialog");

            Directory.CreateDirectory(Paths.CustomThemes);
            Tabbed(new AddCustomThemeDialog(), "AddCustomThemeDialog", "new", "import");
            Tabbed(new AddFastFlagDialog(), "AddFastFlagDialog", "single", "json");

            void Tabbed(Window window, string name, string first, string second)
            {
                Shot(window, $"{name}-{first}");
                ((TabControl)window.FindName("Tabs")).SelectedIndex = 1;
                Shot(window, $"{name}-{second}");
                window.Hide();
            }
        });

        /// <summary>On its own, because every message box plays a Windows sound.</summary>
        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Message_boxes_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            string longText = string.Join(" ", Enumerable.Repeat("This is a long made up message that has to wrap.", 8));

            foreach (var icon in new[] { MessageBoxImage.None, MessageBoxImage.Error, MessageBoxImage.Question, MessageBoxImage.Warning, MessageBoxImage.Information })
            {
                // Error and Information share values with Hand and Asterisk, so ToString is ambiguous
                string iconName = icon switch { MessageBoxImage.None => "none", MessageBoxImage.Error => "error", MessageBoxImage.Question => "question", MessageBoxImage.Warning => "warning", _ => "info" };

                foreach (var buttons in new[] { MessageBoxButton.OK, MessageBoxButton.YesNoCancel })
                {
                    SnapOnce(errors, new FluentMessageBox("Short message.", icon, buttons), $"FluentMessageBox-{iconName}-{buttons}-short-{theme}");
                    SnapOnce(errors, new FluentMessageBox(longText, icon, buttons), $"FluentMessageBox-{iconName}-{buttons}-long-{theme}");
                }
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void About_pages_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            var window = new AboutWindow();

            foreach (string page in new[] { "AboutPage", "TranslatorsPage", "LicensesPage" })
            {
                if (window.IsVisible)
                    window.Navigate(typeof(AboutWindow).Assembly.GetType($"Bloxstrap.UI.Elements.About.Pages.{page}", true)!);

                Snap(errors, window, $"About-{page}-{theme}");
            }

            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Installer_pages_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            var window = new InstallerWindow();
            Show(window);

            // Navigate only. The Next button runs NextPageCallback, which on the Install page really installs.
            foreach (string page in new[] { "WelcomePage", "InstallPage", "CompletionPage" })
            {
                window.Navigate(typeof(InstallerWindow).Assembly.GetType($"Bloxstrap.UI.Elements.Installer.Pages.{page}", true)!);
                window.SetButtonEnabled("next", page != "CompletionPage");
                window.SetButtonEnabled("back", page == "InstallPage");
                Ui.Settle();

                if (page == "InstallPage")
                {
                    // the default is this user's own folder, which has no place in a picture
                    var content = (FrameworkElement)window.GetFrame().Content;
                    var viewModel = (InstallViewModel)content.DataContext;
                    viewModel.InstallLocation = @"C:\Users\Player\AppData\Local\VuneStrap";
                    content.DataContext = null;
                    content.DataContext = viewModel;
                }

                Snap(errors, window, $"Installer-{page}-{theme}");
            }

            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Editor_renders_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            WriteTheme();

            var window = new BootstrapperEditorWindow(ThemeName);
            Snap(errors, window, $"BootstrapperEditorWindow-{theme}");
            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Tray_windows_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            const string address = "203.0.113.5"; // documentation range

            var activityWatcher = new ActivityWatcher();
            typeof(ActivityWatcher).GetProperty(nameof(ActivityWatcher.Data))!.SetValue(activityWatcher, MadeUpActivity(1, "Made Up Obby", ServerType.Public, address));
            activityWatcher.History.Add(MadeUpActivity(2, "Another Made Up Game With A Rather Long Name That Goes On", ServerType.Public, address));
            activityWatcher.History.Add(MadeUpActivity(3, "Private Tycoon", ServerType.Private, address));

            // the real constructor adds a tray icon and in Debug builds starts Roblox
            var watcher = (Watcher)RuntimeHelpers.GetUninitializedObject(typeof(Watcher));
            typeof(Watcher).GetField(nameof(Watcher.ActivityWatcher))!.SetValue(watcher, activityWatcher);

            bool details = App.Settings.Prop.ShowServerDetails;
            App.Settings.Prop.ShowServerDetails = true;
            GlobalCache.ServerLocation[address] = "Amsterdam, North Holland, Netherlands"; // cached, so no lookup

            try
            {
                var history = new ServerHistory(activityWatcher);
                Snap(errors, history, $"ServerHistory-{theme}");
                history.Hide();

                var information = new ServerInformation(watcher);
                Snap(errors, information, $"ServerInformation-{theme}");
                information.Hide();
            }
            finally
            {
                App.Settings.Prop.ShowServerDetails = details;
                GlobalCache.ServerLocation.Remove(address);
            }

            var container = new MenuContainer(watcher);
            Show(container);
            container.ActivityWatcher_OnLogOpen(null, EventArgs.Empty);
            container.ActivityWatcher_OnGameJoin(null, EventArgs.Empty);
            ((MenuItem)container.FindName("RichPresenceMenuItem")).Visibility = Visibility.Visible;

            // opening the menu would put a popup on the real screen, so lay it out detached
            var menu = container.ContextMenu;
            container.ContextMenu = null;
            menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            menu.Arrange(new Rect(menu.DesiredSize));
            menu.UpdateLayout();
            container.Hide();

            var host = new Window
            {
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStyle = WindowStyle.None,
                Content = new System.Windows.Shapes.Rectangle
                {
                    Width = menu.ActualWidth,
                    Height = menu.ActualHeight,
                    Fill = new System.Windows.Media.VisualBrush(menu)
                }
            };
            Snap(errors, host, $"MenuContainer-{theme}");
            host.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Launch_screens_render_without_binding_errors(Theme theme) => Render(theme, errors =>
        {
            WriteTheme();
            string? selected = App.Settings.Prop.SelectedCustomTheme;
            App.Settings.Prop.SelectedCustomTheme = ThemeName;

            try
            {
                foreach (var style in Enum.GetValues<BootstrapperStyle>())
                {
                    // Vista is a native task dialog that opens modally on the real screen when its form loads
                    if (style == BootstrapperStyle.VistaDialog)
                        continue;

                    var dialog = Frontend.GetBootstrapperDialog(style);

                    // a broken custom theme silently falls back to Fluent
                    if (style == BootstrapperStyle.CustomDialog)
                        Assert.IsType<CustomDialog>(dialog);

                    if (dialog is Window window)
                    {
                        States(dialog, state => Snap(errors, window, $"{style}-{state}-{theme}"));
                        window.Hide();
                    }
                    else
                    {
                        using var form = (Forms.Form)dialog;
                        form.StartPosition = Forms.FormStartPosition.Manual;
                        form.Location = new Drawing.Point(-20000, 0);
                        form.ShowInTaskbar = false;
                        form.Show();
                        States(dialog, state => Snap(form, $"{style}-{state}-{theme}"));
                        form.Hide();
                    }
                }
            }
            finally
            {
                App.Settings.Prop.SelectedCustomTheme = selected;
            }
        });

        private static void States(IBootstrapperDialog dialog, Action<string> capture)
        {
            dialog.Message = "Downloading Roblox...";
            dialog.CancelEnabled = true;
            dialog.ProgressMaximum = 100;

            foreach (var (state, style, value) in new[] { ("0", Forms.ProgressBarStyle.Continuous, 0), ("40", Forms.ProgressBarStyle.Continuous, 40), ("indeterminate", Forms.ProgressBarStyle.Marquee, 0) })
            {
                dialog.ProgressStyle = style;
                dialog.ProgressValue = value;
                capture(state);
            }
        }

        private static void Render(Theme theme, Action<List<string>> test) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;

            // any stray message box answers itself instead of waiting forever
            bool quiet = App.LaunchSettings.QuietFlag.Active;
            App.LaunchSettings.QuietFlag.Active = true;

            // nothing here may reach the network
            var handler = typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var real = handler.GetValue(App.HttpClient);
            var offline = new Offline();
            handler.SetValue(App.HttpClient, offline);

            var errors = new List<string>();

            try
            {
                test(errors);
            }
            finally
            {
                handler.SetValue(App.HttpClient, real);
                App.LaunchSettings.QuietFlag.Active = quiet;
            }

            errors.AddRange(offline.Requests.Select(url => $"tried to fetch {url}"));

            Assert.True(errors.Count == 0, string.Join("\n", errors));
        });

        private static void Show(Window window)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Left = -20000;
            window.Top = 0;
            window.Show();
        }

        // Ui.Show also waits, and one wait per picture keeps the class short
        private static void Snap(List<string> errors, Window window, string name)
        {
            if (!window.IsVisible)
                Show(window);

            errors.AddRange(Ui.Capture(window, name).Select(error => $"{name}: {error}"));
        }

        private static void SnapOnce(List<string> errors, Window window, string name)
        {
            Snap(errors, window, name);
            window.Hide();
        }

        private static void Snap(Forms.Form form, string name)
        {
            Ui.Settle();

            using var bitmap = new Drawing.Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Drawing.Rectangle(0, 0, form.Width, form.Height));

            if (Environment.GetEnvironmentVariable("VUNE_SHOTS") is not string shots)
                return;

            Directory.CreateDirectory(shots);
            bitmap.Save(Path.Combine(shots, name + ".png"), Drawing.Imaging.ImageFormat.Png);
        }

        private static void WriteTheme()
        {
            string directory = Path.Combine(Paths.CustomThemes, ThemeName);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "Theme.xml"), CustomThemeTemplate.Simple.GetFileContents());
        }

        private static ActivityData MadeUpActivity(int id, string name, ServerType type, string address) => new()
        {
            UniverseId = id,
            PlaceId = 1000 + id,
            JobId = $"00000000-0000-0000-0000-00000000000{id}",
            ServerType = type,
            MachineAddress = address,
            StartTime = DateTime.UtcNow.AddHours(-3),
            TimeJoined = new DateTime(2026, 1, 1, 12, 0, 0),
            TimeLeft = new DateTime(2026, 1, 1, 13, 30, 0),
            // already filled in, so the history window fetches nothing
            UniverseDetails = new UniverseDetails
            {
                Data = new GameDetailResponse { Id = id, Name = name, Creator = new GameCreator { Name = "Made Up Studio" } },
                Thumbnail = new ThumbnailResponse { ImageUrl = "pack://application:,,,/Resources/MessageBox/Information.png" }
            }
        };

        private class Offline : HttpMessageHandler
        {
            public readonly List<string> Requests = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request.RequestUri!.ToString());
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
            }
        }
    }
}
