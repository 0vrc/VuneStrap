using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.ViewModels.Settings;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    public class DeploymentTests
    {
        private static (SettingsWindow, T) Open<T>(Theme theme)
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = 1000, Height = 900 };

            var window = new SettingsWindow(false);
            Ui.Show(window);
            window.Navigate(typeof(T));
            Ui.Settle(1000);
            return (window, (T)window.RootFrame.Content);
        }

        private static void Set(ChannelViewModel model, string property, object? value)
        {
            typeof(ChannelViewModel).GetProperty(property)!.SetValue(model, value);
            model.OnPropertyChanged(property);
        }

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Channel_states_and_bad_domain(Theme theme) => Ui.Run(() =>
        {
            var (window, page) = Open<ChannelPage>(theme);
            T Find<T>(string name) where T : FrameworkElement => (T)page.FindName(name);

            // skips the constructor, which asks Roblox for the deploy info
            var model = (ChannelViewModel)RuntimeHelpers.GetUninitializedObject(typeof(ChannelViewModel));
            Set(model, nameof(model.ChannelInfoLoadingText), Strings.Menu_Channel_Switcher_Fetching);
            page.DataContext = model;

            App.Settings.Prop.RobloxDomain = "roblox.com";
            var row = LogicalDescendants(page).OfType<OptionControl>().Single(x => x.Header == Strings.Menu_Channel_RobloxDomain_Title);
            var field = ((StackPanel)row.InnerContent).Children;
            var box = (TextBox)field[0];
            var error = (TextBlock)field[1];

            void Capture(string state) => Assert.Empty(Ui.Capture(window, $"Deployment-{state}-{theme}"));

            Capture("Loading");
            double loading = page.ActualHeight;

            Set(model, nameof(model.ChannelDeployInfo), new DeployInfo { Version = "0.700.0.7000000", VersionGuid = "version-0123456789abcdef", Timestamp = "12/23/2026 10:00:00 AM" });
            Capture("Loaded");
            Assert.Equal(loading, page.ActualHeight);
            Assert.Equal("version-0123456789abcdef", Find<TextBox>("VersionGuidBox").Text);
            Assert.False(Find<FrameworkElement>("OutOfDate").IsVisible);

            foreach (string bad in new[] { "", "https://roblox.com", "roblox.com/games", "roblox", "a..com", "-a.com" })
            {
                box.Text = bad;
                box.GetBindingExpression(TextBox.TextProperty).UpdateSource();
                Assert.Equal("roblox.com", App.Settings.Prop.RobloxDomain);
                Assert.Equal(Strings.Menu_Channel_RobloxDomain_InvalidDomain, model.RobloxDomainError);
            }

            Set(model, nameof(model.ShowChannelWarning), true);
            Capture("Warning");
            Assert.True(Find<FrameworkElement>("OutOfDate").IsVisible);
            Assert.True(error.IsVisible);

            box.Text = " example.com ";
            box.GetBindingExpression(TextBox.TextProperty).UpdateSource();
            Assert.Equal("example.com", App.Settings.Prop.RobloxDomain);
            Assert.False(error.IsVisible);
            App.Settings.Prop.RobloxDomain = "roblox.com";

            Set(model, nameof(model.ChannelDeployInfo), null);
            Set(model, nameof(model.ShowLoadingError), true);
            Set(model, nameof(model.ChannelInfoLoadingText), Strings.Menu_Channel_Switcher_Unauthorized);
            Capture("Error");
            Assert.False(Find<FrameworkElement>("OutOfDate").IsVisible);
            Assert.False(Find<FrameworkElement>("Details").IsVisible);

            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Roblox_upgrades_switch_locks_version_choices(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.UpdateRoblox = true;
            var (window, page) = Open<ChannelPage>(theme);

            // skips the constructor, which asks Roblox for the deploy info
            var model = (ChannelViewModel)RuntimeHelpers.GetUninitializedObject(typeof(ChannelViewModel));
            Set(model, nameof(model.ChannelDeployInfo), new DeployInfo { Version = "0.700.0.7000000", VersionGuid = "version-0123456789abcdef", Timestamp = "12/23/2026 10:00:00 AM" });
            page.DataContext = model;
            Ui.Settle(300);

            var rows = LogicalDescendants(page).OfType<OptionControl>().ToList();
            var toggle = (Wpf.Ui.Controls.ToggleSwitch)rows.Single(x => x.Header == Strings.Menu_Channel_RobloxUpgrades).InnerContent;
            string[] Disabled() => rows.Where(x => !x.IsEnabled).Select(x => x.Header).ToArray();

            // the reinstall row can be disabled for its own reason
            string[] before = Disabled();

            toggle.IsChecked = false;
            Ui.Settle(300);
            Assert.False(App.Settings.Prop.UpdateRoblox);
            Assert.Equal(new[] { Strings.Menu_Channel_ClientDistribution_Title, Strings.Common_Channel, Strings.Menu_Channel_ChangeAction_Title }, Disabled().Except(before));
            Assert.Empty(Ui.Capture(window, $"Deployment-UpgradesOff-{theme}"));

            toggle.IsChecked = true;
            Ui.Settle(300);
            Assert.True(App.Settings.Prop.UpdateRoblox);
            Assert.Equal(before, Disabled());

            window.Hide();
        });

        /// <summary>A server answer that stops after <c>first</c> bytes until the test lets it go on.</summary>
        private class Held : MemoryStream
        {
            private readonly int _first;
            private readonly Task _open;

            public Held(byte[] bytes, int first, Task open) : base(bytes) => (_first, _open) = (first, open);

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                if (Position >= _first)
                    await _open;
                else
                    buffer = buffer[..Math.Min(buffer.Length, _first - (int)Position)];

                return Read(buffer.Span);
            }
        }

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Update_row_finds_downloads_and_restarts(Theme theme) => Ui.Run(() =>
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US"); // for the percentage

            string download = Path.Combine(Paths.TempUpdates, "VuneStrap-v99.0.0.exe");
            if (File.Exists(download))
                File.Delete(download); // the other theme's run left it there

            byte[] exe = Enumerable.Range(0, 1000).Select(x => (byte)x).ToArray();
            byte[] release = System.Text.Encoding.UTF8.GetBytes("{ \"tag_name\": \"v99.0.0\", \"assets\": [ { \"browser_download_url\": \"https://example.invalid/VuneStrap.exe\" } ] }");

            var (window, page) = Open<ChannelPage>(theme);
            var model = (ChannelViewModel)page.DataContext;
            var row = LogicalDescendants(page).OfType<OptionControl>().Single(x => x.Header == "Update VuneStrap");
            var panel = (StackPanel)row.InnerContent;
            var ring = panel.Children[0];
            var button = (Wpf.Ui.Controls.Button)panel.Children[1];

            var restarts = new List<string>();
            model.Restart = restarts.Add; // never the real one, which would start the file

            double right = 0;
            var heights = new Dictionary<string, double>();

            void Check(string state, string status, string action, bool enabled, bool primary)
            {
                Assert.Empty(Ui.Capture(window, $"Deployment-Update-{state}-{theme}"));
                Assert.Equal(status, row.Description);
                Assert.Equal(action, button.Content);
                Assert.Equal(enabled, button.IsEnabled);
                Assert.Equal(!enabled, ring.IsVisible);
                Assert.Equal(primary, button.Appearance == Wpf.Ui.Common.ControlAppearance.Primary);

                double edge = button.TranslatePoint(new Point(button.ActualWidth, 0), page).X;
                right = right == 0 ? edge : right;
                Assert.Equal(right, edge);
                heights[state] = row.ActualHeight;
            }

            void Click()
            {
                ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
                Ui.Settle(200);
            }

            // the page checked when it was created
            Assert.Contains("https://api.github.com/repos/0vrc/VuneStrap/releases/latest", Ui.Requests);
            Check("Newest", $"You have the newest version, {App.Version}.", "Check for updates", true, false);

            Ui.Server = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
            Click();
            Check("CheckFailed", "Couldn't check for updates. Check your internet connection and try again.", "Check for updates", true, false);

            var answer = new TaskCompletionSource();
            Ui.Server = _ => new HttpResponseMessage { Content = new StreamContent(new Held(release, 0, answer.Task)) };
            Click();
            Check("Checking", "Checking for updates...", "Check for updates", false, false);

            answer.SetResult();
            Ui.Settle(200);
            string available = $"Version 99.0.0 is available. You have {App.Version}. [See what's new](https://github.com/0vrc/VuneStrap/releases/tag/v99.0.0)";
            Check("Available", available, "Update now", true, true);

            string failed = "Couldn't update to version 99.0.0. Check your internet connection and try again, or get it from [GitHub](https://github.com/0vrc/VuneStrap/releases).";
            Ui.Server = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
            Click();
            Check("Failed", failed, "Update now", true, true);

            var rest = new TaskCompletionSource();
            Ui.Server = _ => new HttpResponseMessage { Content = new StreamContent(new Held(exe, 500, rest.Task)) };
            Click();
            Check("Downloading", "Downloading version 99.0.0... 50%", "Update now", false, true);

            rest.SetResult();
            Ui.Settle(200);
            string ready = "Version 99.0.0 is ready. VuneStrap saves your changes and restarts.";
            Check("Ready", ready, "Restart now", true, true);
            Assert.Equal(exe, File.ReadAllBytes(download));

            Updater.IsBlocked = () => true;
            Click();
            Check("Blocked", "Couldn't update to version 99.0.0. Close Roblox and all other VuneStrap windows, then try again.", "Restart now", true, true);
            Assert.Empty(restarts);

            Updater.IsBlocked = () => false;
            Click();
            Assert.Equal(new[] { download }, restarts);

            // a file that doesn't start is downloaded again
            model.Restart = _ => throw new InvalidOperationException("didn't start");
            Click();
            Assert.Equal(failed, row.Description);
            Assert.Equal("Update now", button.Content);

            Ui.Server = _ => new HttpResponseMessage { Content = new ByteArrayContent(exe) };
            Click();
            Assert.Equal(ready, row.Description);
            Assert.Equal(exe, File.ReadAllBytes(download));

            // only the longest texts may take a second line
            Assert.All(new[] { "CheckFailed", "Checking", "Available", "Downloading", "Ready" }, x => Assert.Equal(heights["Newest"], heights[x]));

            window.SearchBox.Text = "update";
            Assert.Contains("Update VuneStrap", window.SearchBox.ItemsSource);

            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Studio_shortcut_shows_and_hides(Theme theme) => Ui.Run(() =>
        {
            string guid = App.RobloxState.Prop.Studio.VersionGuid;

            foreach (bool studio in new[] { false, true })
            {
                App.RobloxState.Prop.Studio.VersionGuid = studio ? "version-test" : "";
                var (window, page) = Open<ShortcutsPage>(theme);

                var row = LogicalDescendants(page).OfType<OptionControl>().Single(x => x.Header == Strings.LaunchMenu_LaunchRobloxStudio);
                Assert.Equal(studio, row.IsVisible);

                var model = (ShortcutsViewModel)page.DataContext;
                model.GameLink = "nonsense";
                model.CreateGameShortcutCommand.Execute(null); // refused before anything is written
                Assert.Empty(Ui.Capture(window, $"Shortcuts-{(studio ? "Studio" : "NoStudio")}-{theme}"));

                window.Hide();
            }

            App.RobloxState.Prop.Studio.VersionGuid = guid;
        });

        private static IEnumerable<object> LogicalDescendants(DependencyObject parent) =>
            LogicalTreeHelper.GetChildren(parent).OfType<object>()
                .SelectMany(x => x is DependencyObject child ? LogicalDescendants(child).Prepend(x) : new[] { x });
    }
}
