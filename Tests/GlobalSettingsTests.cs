using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Settings.Pages;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>Global Settings and Mods. Only the in-memory document is touched, never saved.</summary>
    public class GlobalSettingsTests
    {
        private static SettingsWindow Open(Theme theme, Type page)
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.SettingsWindow = new() { Width = 1000, Height = 900 };

            var window = new SettingsWindow(false);
            Ui.Show(window);
            window.Navigate(page);
            Ui.Settle();
            return window;
        }

        private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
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

        private static TextBox Box(SettingsWindow window, string property) =>
            Descendants<TextBox>((DependencyObject)window.RootFrame.Content).Single(x => x.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == property);

        /// <summary>What a paste followed by leaving the box does, without touching this PC's clipboard.</summary>
        private static void Enter(TextBox box, string text)
        {
            box.Text = text;
            box.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        }

        private static bool Typing(TextBox box, string text)
        {
            var args = new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, box, text)) { RoutedEvent = UIElement.PreviewTextInputEvent };
            box.RaiseEvent(args);
            return !args.Handled;
        }

        [Theory]
        [InlineData("FramerateCap", "Rendering.FramerateCap", "144", new[] { "abc", "", "1.2.3", "-5", "99999999999" })]
        [InlineData("MouseSensitivity", "User.MouseSensitivity", "0.5", new[] { "abc", "", "1.2.3", "0", "NaN", "Infinity" })]
        public void Bad_input_is_refused_and_the_box_shows_the_old_value(string property, string preset, string good, string[] bad) => Ui.Run(() =>
        {
            var window = Open(Theme.Dark, typeof(GlobalSettingsPage));
            var box = Box(window, property);

            Assert.False(Typing(box, "a"));
            Assert.False(Typing(box, "-"));
            Assert.True(Typing(box, "7"));

            Enter(box, good);
            string shown = box.Text;

            foreach (string text in bad)
            {
                Enter(box, text);
                Assert.Equal(shown, box.Text);
                Assert.Equal(good, App.GlobalSettings.GetPreset(preset));
            }

            window.Hide();
        });

        [Fact]
        public void A_comma_culture_writes_a_dot_to_the_file() => Ui.Run(() =>
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

            try
            {
                var window = Open(Theme.Dark, typeof(GlobalSettingsPage));
                var box = Box(window, "MouseSensitivity");

                Assert.True(Typing(box, ","));
                Enter(box, "1,25");

                Assert.Equal("1.25", App.GlobalSettings.GetPreset("User.MouseSensitivity"));
                Assert.Equal("1,25", box.Text);

                var slider = Descendants<Slider>((DependencyObject)window.RootFrame.Content).Single(x => x.Maximum == 3);
                slider.Value = 0.3;

                Assert.Equal("0.3", App.GlobalSettings.GetPreset("UI.Transparency"));
                Assert.Contains(Descendants<TextBlock>((DependencyObject)window.RootFrame.Content), x => x.Text == "0,3");

                window.Hide();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Automatic_graphics_quality_is_named(Theme theme) => Ui.Run(() =>
        {
            string before = App.GlobalSettings.GetPreset("Rendering.SavedQualityLevel")!;
            App.GlobalSettings.SetPreset("Rendering.SavedQualityLevel", "0");

            var window = Open(theme, typeof(GlobalSettingsPage));

            Assert.Contains(Descendants<TextBlock>((DependencyObject)window.RootFrame.Content), x => x.Text == Strings.Menu_GBSEditor_GraphicsQuality_Automatic);
            Assert.Equal("0", App.GlobalSettings.GetPreset("Rendering.SavedQualityLevel")); // opening the page changes nothing
            Assert.Empty(Ui.Capture(window, $"GlobalSettingsAuto-{theme}"));

            App.GlobalSettings.SetPreset("Rendering.SavedQualityLevel", before);
            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Custom_font_row_offers_remove_only_when_a_font_is_applied(Theme theme) => Ui.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.CustomFont)!);
            File.WriteAllBytes(Paths.CustomFont, new byte[] { 0, 1, 0, 0 });

            try
            {
                var window = Open(theme, typeof(ModsPage));

                Button Visible() => Descendants<Wpf.Ui.Controls.Button>((DependencyObject)window.RootFrame.Content)
                    .Single(x => x.IsVisible && (x.Content as string == Strings.Menu_Mods_Misc_CustomFont_Choose || x.Content as string == Strings.Menu_Mods_Misc_CustomFont_Remove));

                Assert.Equal(Strings.Menu_Mods_Misc_CustomFont_Remove, Visible().Content);
                Assert.Empty(Ui.Capture(window, $"ModsFont-{theme}"));

                Visible().Command.Execute(null); // removing only queues the change, choosing would open a file dialog
                Ui.Settle();

                Assert.Equal(Strings.Menu_Mods_Misc_CustomFont_Choose, Visible().Content);

                window.Hide();
            }
            finally
            {
                App.PendingSettingTasks.Clear();
                File.Delete(Paths.CustomFont);
            }
        });
    }
}
