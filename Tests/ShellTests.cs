using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Settings.Pages;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>Everything around the settings pages: search, dropdowns, the saved message.</summary>
    public class ShellTests
    {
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
            var option = Descendants<OptionControl>(page).Single(x => x.Header == Strings.Menu_Bootstrapper_Cleaner_IncludeBloxstrap_Title);
            var position = option.TranslatePoint(new Point(), window.RootFrame);

            Assert.InRange(position.Y, 0, window.RootFrame.ActualHeight - option.ActualHeight);
            Assert.Equal("", window.SearchBox.Text);

            window.SearchBox.Text = "qwertyuiop";
            Assert.Contains("qwertyuiop", Assert.Single(window.SearchBox.ItemsSource));

            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Popups_render(Theme theme) => Ui.Run(() =>
        {
            var window = Open(theme);

            var suggestions = (Popup)window.SearchBox.Template.FindName("PART_Popup", window.SearchBox);
            window.SearchBox.ItemsSource = new[] { "Framerate Limit", "Preserve rendering quality with display scaling", "Mouse cursor" };
            Ui.SavePopup(suggestions, $"Popup-Search-{theme}");

            var combo = Descendants<ComboBox>((DependencyObject)window.RootFrame.Content).First();
            Ui.SavePopup((Popup)combo.Template.FindName("Popup", combo), $"Popup-Dropdown-{theme}");

            window.SettingsSavedSnackbar.Show();
            Ui.Capture(window, $"Saved-{theme}");

            window.Hide();
        });
    }
}
