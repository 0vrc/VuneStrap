using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.About.Pages;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.ViewModels.Settings;
using Xunit;

using CardAction = Wpf.Ui.Controls.CardAction;
using NavigationItem = Wpf.Ui.Controls.NavigationItem;
using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>Everything around the settings pages: search, keyboard, dropdowns, saving.</summary>
    public class ShellTests
    {
        /// <summary>It would look for an installed copy, use its settings, or open the installer on the real screen.</summary>
        [Fact]
        public void The_real_startup_never_runs_in_tests() => Ui.Run(() =>
        {
            Ui.Settle();
            Assert.Empty(App.HttpClient.DefaultRequestHeaders.UserAgent); // OnStartup sets it
        });

        [Fact]
        public void An_empty_markdown_text_shows_nothing() => Ui.Run(() =>
        {
            var block = new MarkdownTextBlock { MarkdownText = "text" };
            Assert.NotEmpty(block.Inlines);

            block.MarkdownText = "";
            Assert.Empty(block.Inlines);
        });

        private static SettingsWindow Open(Theme theme)
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = 1000, Height = 620 };

            var window = new SettingsWindow(false);
            Ui.Show(window);
            Ui.Settle(1000); // the search index fills up while the app is idle
            return window;
        }

        [Fact]
        public void The_search_box_takes_clicks_and_the_rest_of_the_title_bar_drags_the_window() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);
            bool Hits(FrameworkElement expected, Point point) => expected.IsAncestorOf((DependencyObject)window.InputHitTest(point));

            var search = window.SearchBox.TranslatePoint(new(), window);
            Assert.True(Hits(window.SearchBox, search + new Vector(window.SearchBox.ActualWidth / 2, window.SearchBox.ActualHeight / 2)));
            Assert.True(Hits(window.RootTitleBar, search - new Vector(20, 0)));
            Assert.True(Hits(window.RootTitleBar, window.PageTitle.TranslatePoint(new(10, 10), window)));
        });

        [Fact]
        public void Enter_in_the_search_box_opens_the_page_and_scrolls_to_the_setting() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);
            var popup = (Popup)window.SearchBox.Template.FindName("PART_Popup", window.SearchBox);
            popup.Child = null;

            window.SearchBox.Text = "vunestrap LOGS";
            Assert.Equal(new[] { Strings.Menu_Bootstrapper_Cleaner_IncludeBloxstrap_Title }, window.SearchBox.ItemsSource);

            window.Navigate(typeof(ModsPage));
            Ui.Settle();

            window.SearchBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Ui.Settle();

            var page = Assert.IsType<BehaviourPage>(window.RootFrame.Content);
            var option = Ui.Descendants<OptionControl>(page).Single(x => x.Header == Strings.Menu_Bootstrapper_Cleaner_IncludeBloxstrap_Title);
            var position = option.TranslatePoint(new Point(), window.RootFrame);

            Assert.InRange(position.Y, 0, window.RootFrame.ActualHeight - option.ActualHeight);
            Assert.Equal("", window.SearchBox.Text);

            window.SearchBox.Text = "qwertyuiop";
            Assert.Contains("qwertyuiop", Assert.Single(window.SearchBox.ItemsSource));

            window.Hide();
        });

        [Fact]
        public void Search_finds_links_and_shows_the_switch_above_a_hidden_setting() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);

            Search(window, Strings.Menu_Mods_OpenModsFolder_Title);
            var link = Ui.Descendants<CardAction>(Assert.IsType<ModsPage>(window.RootFrame.Content)).First();
            Assert.True(((Border)link.Template.FindName("Flash", link)).HasAnimatedProperties);

            Search(window, Strings.Menu_FastFlags_MeshDetail_Level);
            var rows = Ui.Descendants<OptionControl>(Assert.IsType<FastFlagsPage>(window.RootFrame.Content));
            Assert.True(rows.Single(x => x.Header == Strings.Menu_FastFlags_MeshDetail_Header).Flash.HasAnimatedProperties);
        });

        [Fact]
        public void Search_finds_both_Fleasion_settings() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);

            window.SearchBox.Text = "fleasion";
            Assert.Equal(new[] { Strings.Menu_Integrations_StartFleasion_Title, Strings.Menu_Integrations_FleasionLocation_Title }, window.SearchBox.ItemsSource);
        });

        private static void Search(SettingsWindow window, string text)
        {
            window.SearchBox.Text = text;
            Assert.Equal(text, window.SearchBox.ItemsSource.First());
            window.SearchBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Ui.Settle();
        }

        [Fact]
        public void Saving_writes_every_kind_of_setting_and_what_is_still_being_typed() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);
            string domain = App.Settings.Prop.RobloxDomain, framerate = App.GlobalSettings.GetPreset("Rendering.FramerateCap")!;
            string cursor = Path.Combine(Paths.Modifications, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png");

            try
            {
                App.GlobalSettings.SetPreset("Rendering.FramerateCap", "143");
                App.FastFlags.SetValue("FFlagMadeUp", "True");
                new ModsViewModel().CursorTypeTask.NewState = Bloxstrap.Enums.CursorType.From2006;

                window.Navigate(typeof(ChannelPage));
                Ui.Settle();

                var box = Ui.Descendants<TextBox>((DependencyObject)window.RootFrame.Content).First(x => x.Text == domain);
                Assert.True(box.Focus());
                box.Text = "typed.example.com";
                Assert.Equal(domain, App.Settings.Prop.RobloxDomain);

                window.Save();
                Assert.True(box.IsFocused);
                Assert.Contains("typed.example.com", File.ReadAllText(App.Settings.FileLocation));
                Assert.Contains("FFlagMadeUp", File.ReadAllText(App.FastFlags.FileLocation));
                Assert.Contains(">143<", File.ReadAllText(App.GlobalSettings.FileLocation));
                Assert.True(File.Exists(cursor));
                Assert.Empty(App.PendingSettingTasks);
            }
            finally
            {
                App.Settings.Prop.RobloxDomain = domain;
                App.GlobalSettings.SetPreset("Rendering.FramerateCap", framerate);
                App.FastFlags.SetValue("FFlagMadeUp", null);
                File.Delete(App.Settings.FileLocation);
                Directory.Delete(Paths.Modifications, true);
            }
        });

        [Fact]
        public void The_latest_cursor_is_written_recognised_and_removed() => Ui.Run(() =>
        {
            string folder = Path.Combine(Paths.Modifications, @"content\textures\Cursors\KeyboardMouse");
            string near = Path.Combine(folder, "ArrowCursor.png"), far = Path.Combine(folder, "ArrowFarCursor.png");
            string Hash(string file) => Convert.ToHexString(MD5.HashData(File.ReadAllBytes(file))).ToLowerInvariant();

            try
            {
                var task = new ModsViewModel().CursorTypeTask;
                task.NewState = Bloxstrap.Enums.CursorType.From2021;
                task.Execute();
                Assert.Equal("6a3368facabbe91e955a5ad23a19d929", Hash(near));
                Assert.Equal("2a9157492e98adc0e869f68adc7f3110", Hash(far));

                task = new ModsViewModel().CursorTypeTask;
                Assert.Equal(Bloxstrap.Enums.CursorType.From2021, task.NewState);

                task.NewState = Bloxstrap.Enums.CursorType.Default;
                task.Execute();
                Assert.False(File.Exists(near));
                Assert.False(File.Exists(far));
            }
            finally
            {
                if (Directory.Exists(Paths.Modifications))
                    Directory.Delete(Paths.Modifications, true);
            }
        });

        [Fact]
        public void The_app_contains_the_licenses_of_what_it_is_made_of() => Ui.Run(() =>
        {
            string texts = new LicensesPage().Texts.Text;

            foreach (string author in new[] { "returnrqt", "0vrc", "pizzaboxer", "Leszek Pomianowski", "SharpZipLib Contributors", "Apache License", "SIL OPEN FONT LICENSE" })
                Assert.Contains(author, texts);
        });

        [Fact]
        public void The_sidebar_can_be_used_with_the_keyboard() => Ui.Run(() =>
        {
            var window = Open(Theme.Dark);
            var pages = window.RootNavigation.Items.OfType<NavigationItem>().Where(x => x.IsVisible).ToList();

            window.SearchBox.Focus();
            Assert.Same(pages[0], Move(FocusNavigationDirection.Next));

            foreach (var page in pages.Skip(1).Concat(window.RootNavigation.Footer.OfType<NavigationItem>()))
                Assert.Same(page, Move(FocusNavigationDirection.Down));
        });

        private static IInputElement Move(FocusNavigationDirection direction)
        {
            ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(direction));
            return Keyboard.FocusedElement;
        }

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Popups_render(Theme theme) => Ui.Run(() =>
        {
            var window = Open(theme);

            var suggestions = (Popup)window.SearchBox.Template.FindName("PART_Popup", window.SearchBox);
            window.SearchBox.ItemsSource = new[] { "Framerate Limit", "Preserve rendering quality with display scaling", "Mouse cursor" };
            Ui.SavePopup(suggestions, $"Popup-Search-{theme}");

            window.Navigate(typeof(BehaviourPage));
            Ui.Settle();

            var combo = Ui.Descendants<ComboBox>((DependencyObject)window.RootFrame.Content).First();
            Ui.SavePopup((Popup)combo.Template.FindName("Popup", combo), $"Popup-Dropdown-{theme}");

            window.SettingsSavedSnackbar.Show();
            Assert.Empty(Ui.Capture(window, $"Saved-{theme}"));

            window.Hide();
        });
    }
}
