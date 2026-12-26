using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models;
using Bloxstrap.Models.Persistable;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Settings.Pages;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    public class ShadersPageTests
    {
        private static void Run(Theme theme, int width, Action<SettingsWindow> test) => Ui.Run(() =>
        {
            var shaders = App.Settings.Prop.Shaders;
            bool use = App.Settings.Prop.UseShaders;

            App.Settings.Prop.Theme = theme;
            App.Settings.Prop.Shaders = ShaderEffects.Presets[ShaderPreset.Vivid] with { };
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = width, Height = 1100 };

            var window = new SettingsWindow(false);

            try
            {
                Ui.Show(window);
                test(window);
            }
            finally
            {
                window.Hide();
                App.Settings.Prop.Shaders = shaders;
                App.Settings.Prop.UseShaders = use;
            }
        });

        private static ShadersPage Open(SettingsWindow window)
        {
            window.Navigate(typeof(ShadersPage));
            Ui.Settle(600);
            return Assert.IsType<ShadersPage>(window.RootFrame.Content);
        }

        private static Slider SliderNamed(ShadersPage page, string name) =>
            Ui.Descendants<Slider>(page).Single(x => AutomationProperties.GetName(x) == name);

        private static RadioButton Preset(ShadersPage page, ShaderPreset preset) =>
            Ui.Descendants<RadioButton>(page).Single(x => (ShaderPreset)x.Tag == preset);

        private static ShaderPreset? Checked(ShadersPage page) =>
            (ShaderPreset?)Ui.Descendants<RadioButton>(page).SingleOrDefault(x => x.IsChecked == true)?.Tag;

        private static void Click(ShadersPage page, ShaderPreset preset)
        {
            typeof(RadioButton).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(Preset(page, preset), null);
            Ui.Settle();
        }

        [Theory, InlineData(Theme.Dark, 1000), InlineData(Theme.Light, 900)]
        public void Presets_and_sliders_write_the_settings(Theme theme, int width) => Run(theme, width, window =>
        {
            var page = Open(window);
            var sharpness = SliderNamed(page, Strings.Menu_Shaders_Sharpness_Title);
            var warmth = SliderNamed(page, Strings.Menu_Shaders_Warmth_Title);

            Assert.Equal(ShaderPreset.Vivid, Checked(page));
            Assert.Empty(Ui.Capture(window, $"Shaders-{width}-{theme}"));

            Click(page, ShaderPreset.Cinematic);
            var expected = new ShaderEffects { Sharpness = 25, Vibrance = 15, Contrast = 40, Warmth = 20, Bloom = 40, Vignette = 45 };
            Assert.Equal(expected, App.Settings.Prop.Shaders);
            Assert.NotSame(ShaderEffects.Presets[ShaderPreset.Cinematic], App.Settings.Prop.Shaders);
            Assert.Equal(ShaderPreset.Cinematic, Checked(page));
            Assert.Equal(new double[] { 25, 15, 40, 20, 40, 45 }, Ui.Descendants<Slider>(page).Select(x => x.Value));

            // what the arrow keys do
            Slider.IncreaseSmall.Execute(null, sharpness);
            Ui.Settle();
            Assert.Equal(30, App.Settings.Prop.Shaders.Sharpness);
            Assert.Null(Checked(page));
            Assert.Equal(expected, ShaderEffects.Presets[ShaderPreset.Cinematic]);

            Slider.DecreaseSmall.Execute(null, sharpness);
            Ui.Settle();
            Assert.Equal(ShaderPreset.Cinematic, Checked(page));

            warmth.Value = -60;
            Ui.Settle();
            Assert.Equal(-60, App.Settings.Prop.Shaders.Warmth);
            Assert.Contains(Ui.Descendants<TextBlock>(page), x => x.Text == "-60");
            Assert.Empty(Ui.Capture(window, $"Shaders-Custom-{theme}"));

            foreach (ShaderPreset preset in Enum.GetValues<ShaderPreset>())
            {
                Click(page, preset);
                Assert.Equal(ShaderEffects.Presets[preset], App.Settings.Prop.Shaders);
                Assert.Equal(preset, Checked(page));
            }

            Ui.Descendants<ToggleButton>(page).Single(x => AutomationProperties.GetName(x) == Strings.Menu_Shaders_Title).IsChecked = true;
            Assert.True(App.Settings.Prop.UseShaders);

            string json = JsonSerializer.Serialize(App.Settings.Prop);
            var loaded = JsonSerializer.Deserialize<Settings>(json)!;
            Assert.True(loaded.UseShaders);
            Assert.Equal(App.Settings.Prop.Shaders, loaded.Shaders);
        });

        [Fact]
        public void Several_changes_give_one_picture_also_after_coming_back() => Run(Theme.Dark, 1000, window =>
        {
            var page = Open(window);
            var brush = (ImageBrush)((Border)page.FindName("AfterPicture")).Background;
            Assert.NotNull(brush.ImageSource);

            window.Navigate(typeof(HomePage));
            Ui.Settle(600);
            Open(window);

            int renders = 0;
            var property = DependencyPropertyDescriptor.FromProperty(ImageBrush.ImageSourceProperty, typeof(ImageBrush));
            EventHandler count = (_, _) => renders++;
            property.AddValueChanged(brush, count);

            SliderNamed(page, Strings.Menu_Shaders_Bloom_Title).Value = 50;
            SliderNamed(page, Strings.Menu_Shaders_Vignette_Title).Value = 50;
            Click(page, ShaderPreset.Cozy);

            property.RemoveValueChanged(brush, count);
            Assert.Equal(1, renders);
        });

        [Fact]
        public void The_right_half_of_the_preview_shows_the_effects() => Run(Theme.Dark, 1000, window =>
        {
            var page = Open(window);

            static byte[] Pixels(object picture)
            {
                var source = (BitmapSource)((ImageBrush)((Border)picture).Background).ImageSource;
                var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
                source.CopyPixels(pixels, source.PixelWidth * 4, 0);
                return pixels;
            }

            byte[] before = Pixels(page.FindName("BeforePicture")), vivid = Pixels(page.FindName("AfterPicture"));
            Assert.Equal(before.Length, vivid.Length);
            Assert.InRange(before.Zip(vivid, (a, b) => Math.Abs(a - b)).Average(), 5, 60);

            Click(page, ShaderPreset.Cozy);
            Ui.Settle(300);
            Assert.NotEqual(vivid, Pixels(page.FindName("AfterPicture")));
        });

        [Fact]
        public void A_missing_look_becomes_Vivid() => Run(Theme.Dark, 1000, window =>
        {
            App.Settings.Prop.Shaders = null!;

            Assert.Equal(ShaderPreset.Vivid, Checked(Open(window)));
            Assert.Equal(ShaderEffects.Presets[ShaderPreset.Vivid], App.Settings.Prop.Shaders);
            Assert.NotSame(ShaderEffects.Presets[ShaderPreset.Vivid], App.Settings.Prop.Shaders);
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Search_finds_Bloom_and_opens_the_page(Theme theme) => Run(theme, 1000, window =>
        {
            Ui.Settle(1000); // the search index fills up while the app is idle

            window.SearchBox.Text = Strings.Menu_Shaders_Bloom_Title;
            Assert.Equal(Strings.Menu_Shaders_Bloom_Title, window.SearchBox.ItemsSource.First());

            var popup = (Popup)window.SearchBox.Template.FindName("PART_Popup", window.SearchBox);
            popup.Child = null;
            window.SearchBox.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, System.Windows.Input.Key.Enter) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
            Ui.Settle(600);

            Assert.IsType<ShadersPage>(window.RootFrame.Content);
        });
    }
}
