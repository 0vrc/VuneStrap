using System.Runtime.CompilerServices;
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
