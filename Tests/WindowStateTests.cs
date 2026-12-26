using System.Windows;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Integrations;
using Bloxstrap.UI.Elements.ContextMenu;
using Bloxstrap.UI.Elements.Dialogs;
using Xunit;

using AboutWindow = Bloxstrap.UI.Elements.About.MainWindow;
using Controls = System.Windows.Controls;

namespace VuneStrap.Tests
{
    /// <summary>States of the About window, dialogs and tray windows that the default renders don't show.</summary>
    public class WindowStateTests
    {
        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Other_states_render(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            var errors = new List<string>();

            void Snap(Window window, string name) => errors.AddRange(Ui.Capture(window, $"{name}-{theme}"));

            // whole About pages, taller than the window normally is
            var about = new AboutWindow { Height = 1800 };
            Ui.Show(about);

            foreach (string page in new[] { "AboutPage", "TranslatorsPage", "LicensesPage" })
            {
                about.Navigate(typeof(AboutWindow).Assembly.GetType($"Bloxstrap.UI.Elements.About.Pages.{page}", true)!);
                Snap(about, $"Tall-{page}");

                // the end of the pages that don't fit even then
                if (Ui.Descendants<Controls.ScrollViewer>(about.RootFrame).FirstOrDefault(x => x.ScrollableHeight > 0) is Controls.ScrollViewer scroll)
                {
                    scroll.ScrollToEnd();
                    Snap(about, $"End-{page}");
                }

                foreach (var expander in Ui.Descendants<Wpf.Ui.Controls.CardExpander>(about.RootFrame))
                {
                    expander.IsExpanded = true;
                    Snap(about, $"Open-{page}");
                }
            }

            about.Hide();

            var uninstaller = new UninstallerDialog();
            Ui.Show(uninstaller);
            Ui.Descendants<Controls.CheckBox>(uninstaller).Single().IsChecked = false;
            Snap(uninstaller, "Uninstaller-remove-data");
            uninstaller.Hide();

            // no icon, so no sound
            var box = new FluentMessageBox("Made up question?", MessageBoxImage.None, MessageBoxButton.YesNoCancel);
            Ui.Show(box);
            Assert.False(box.ButtonOne.IsDefault); // a stray Enter must not answer Yes
            Assert.True(box.ButtonThree.IsCancel);
            Assert.False(box.ButtonTwo.IsCancel);
            Snap(box, "MessageBox-three");
            box.Hide();

            var empty = new ServerHistory(new ActivityWatcher());
            Ui.Show(empty);
            Snap(empty, "ServerHistory-empty");
            empty.Hide();

            var launch = new LaunchMenuDialog();
            Ui.Show(launch);
            Assert.DoesNotContain(Ui.Descendants<Controls.TextBlock>(launch), x => x.Text.Contains("Discord"));
            launch.Hide();

            Assert.Empty(errors);
        });
    }
}
