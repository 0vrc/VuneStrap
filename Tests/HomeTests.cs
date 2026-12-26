using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Enums.FlagPresets;
using Bloxstrap.Models;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Settings.Pages;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    public class HomeTests
    {
        private static void Run(Theme theme, int width, Action<SettingsWindow> test) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = width, Height = 680 };

            var settings = App.Settings.Prop;
            var (manager, shaders, look, tracking, presence, fleasion) = (settings.UseFastFlagManager, settings.UseShaders, settings.Shaders, settings.EnableActivityTracking, settings.UseDiscordRichPresence, settings.StartFleasion);
            var (player, studio) = (App.RobloxState.Prop.Player.VersionGuid, App.RobloxState.Prop.Studio.VersionGuid);
            var flags = App.FastFlags.Prop;
            App.FastFlags.Prop = new();

            var window = new SettingsWindow(false);

            try
            {
                Ui.Show(window);
                test(window);
            }
            finally
            {
                window.Hide();
                App.FastFlags.Prop = flags;
                (settings.UseFastFlagManager, settings.UseShaders, settings.Shaders, settings.EnableActivityTracking, settings.UseDiscordRichPresence, settings.StartFleasion) = (manager, shaders, look, tracking, presence, fleasion);
                (App.RobloxState.Prop.Player.VersionGuid, App.RobloxState.Prop.Studio.VersionGuid) = (player, studio);
            }
        });

        private static T Open<T>(SettingsWindow window)
        {
            window.Navigate(typeof(T));
            Ui.Settle(600);
            return Assert.IsType<T>(window.RootFrame.Content);
        }

        private static string Text(HomePage page, string name) => ((TextBlock)page.FindName(name)).Text;

        private static string State(HomePage page, string card) =>
            Ui.Descendants<TextBlock>((Button)page.FindName(card)).Last(x => x.Text.Length > 1).Text;

        private static HomePage Reopen(SettingsWindow window)
        {
            Open<ShortcutsPage>(window);
            return Open<HomePage>(window);
        }

        private static void Expect(HomePage page, string line, params string[] states)
        {
            Assert.Equal(line, Text(page, "ActiveText"));
            Assert.Equal(states, new[] { "FastFlagsCard", "ShadersCard", "DiscordCard", "FleasionCard" }.Select(x => State(page, x)));
        }

        [Theory, InlineData(Theme.Dark, 900), InlineData(Theme.Light, 1400)]
        public void Texts_follow_the_settings_each_time_the_page_is_opened(Theme theme, int width) => Run(theme, width, window =>
        {
            var settings = App.Settings.Prop;
            settings.UseFastFlagManager = settings.UseShaders = settings.StartFleasion = false;
            settings.EnableActivityTracking = settings.UseDiscordRichPresence = false;
            App.RobloxState.Prop.Player.VersionGuid = App.RobloxState.Prop.Studio.VersionGuid = "";

            var page = Reopen(window);
            Expect(page, "Everything is at its default", "Off", "Off", "Off", "Off");
            Assert.Equal(Strings.Menu_Home_NotInstalled, Text(page, "InstallText"));
            Assert.False(((Button)page.FindName("StudioButton")).IsVisible);
            Assert.NotNull(((ButtonBase)page.FindName("PlayButton")).Command);
            Assert.Empty(Ui.Capture(window, $"Home-Off-{width}-{theme}"));

            settings.UseFastFlagManager = settings.UseShaders = settings.StartFleasion = true;
            settings.EnableActivityTracking = settings.UseDiscordRichPresence = true;
            settings.Shaders = ShaderEffects.Presets[ShaderPreset.Vivid] with { };
            App.FastFlags.SetSignature(SignaturePreset.Balanced);
            App.RobloxState.Prop.Player.VersionGuid = App.RobloxState.Prop.Studio.VersionGuid = "version-0123456789abcdef";

            page = Reopen(window);
            Expect(page, "Balanced FPS preset \u00B7 Vivid shaders \u00B7 Fleasion", "Balanced preset", "Vivid", "On", "Starts with Roblox");
            Assert.Equal(Strings.Menu_Home_Installed, Text(page, "InstallText"));
            Assert.True(((Button)page.FindName("StudioButton")).IsVisible);
            Assert.Empty(Ui.Capture(window, $"Home-On-{width}-{theme}"));

            settings.Shaders = new() { Bloom = 3 };
            settings.EnableActivityTracking = false;
            App.FastFlags.SetPreset("Rendering.MSAA", "4");

            Expect(Reopen(window), "Your own flags \u00B7 Your own shaders \u00B7 Fleasion", "Your own flags", "Your own look", "Off", "Starts with Roblox");
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Each_card_opens_its_page(Theme theme) => Run(theme, 1000, window =>
        {
            foreach (var (card, target) in new[]
            {
                ("FastFlagsCard", typeof(FastFlagsPage)),
                ("ShadersCard", typeof(ShadersPage)),
                ("DiscordCard", typeof(IntegrationsPage)),
                ("FleasionCard", typeof(IntegrationsPage))
            })
            {
                var button = (Button)Open<HomePage>(window).FindName(card);
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Ui.Settle(600);
                Assert.IsType(target, window.RootFrame.Content);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Search_leads_to_the_settings_and_not_to_Home(Theme theme) => Run(theme, 1000, window =>
        {
            Ui.Settle(1500); // the index is built one page at a time

            foreach (string query in new[] { Strings.Menu_Home_PlayRoblox, Strings.Menu_Home_QuickAccess })
            {
                window.SearchBox.Text = query;
                Ui.Settle(100);
                Assert.Equal(new[] { String.Format(Strings.Menu_Search_NoResults, query) }, window.SearchBox.ItemsSource.Cast<string>());
            }

            var index = (System.Collections.IEnumerable)typeof(SettingsWindow).GetField("_searchIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!;
            var fromHome = index.Cast<object>()
                .Where(x => (Type)x.GetType().GetProperty("PageType")!.GetValue(x)! == typeof(HomePage))
                .Select(x => (string)x.GetType().GetProperty("DisplayName")!.GetValue(x)!);

            Assert.Equal(new[] { Strings.Menu_Home_Title }, fromHome);
        });
    }
}
