using Bloxstrap;
using Bloxstrap.Enums;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    public class RenderTests
    {
        private static readonly string[] Pages =
        {
            "HomePage", "ShadersPage", "BehaviourPage", "ChannelPage", "ShortcutsPage", "GlobalSettingsPage", "FastFlagsPage", "FastFlagEditorPage",
            "FastFlagEditorWarningPage", "FastFlagsDisabled", "ModsPage", "AppearancePage", "IntegrationsPage", "ImportPage"
        };

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Settings_pages_render_without_binding_errors(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            Bloxstrap.UI.ViewModels.Settings.ImportViewModel.FindSources = () => new() { new("Fishstrap", @"C:\Users\Player\AppData\Local\Fishstrap", new Version(3, 3, 1)) };

            App.State.Prop.SettingsWindow.Width = 1000;
            App.State.Prop.SettingsWindow.Height = int.Parse(Environment.GetEnvironmentVariable("VUNE_HEIGHT") ?? "680"); // raise it to review a whole page at once

            var window = new SettingsWindow(false);
            Ui.Show(window);

            var errors = Pages.SelectMany(page =>
            {
                window.Navigate(typeof(SettingsWindow).Assembly.GetType($"Bloxstrap.UI.Elements.Settings.Pages.{page}", true)!);
                return Ui.Capture(window, $"{page}-{theme}").Select(error => $"{page}: {error}");
            }).ToList();

            window.Hide(); // closing would shut the shared App down
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        });
    }
}
