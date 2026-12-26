using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.ViewModels.Settings;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    /// <summary>The states of Appearance and Integrations that the default render doesn't show.</summary>
    public class AppearanceTests
    {
        private static (SettingsWindow, T) Open<T>(Theme theme) where T : class
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.SettingsWindow = new() { Width = 1000, Height = 1500 };

            var window = new SettingsWindow(false);
            Ui.Show(window);
            window.Navigate(typeof(T));
            Ui.Settle(600);
            return (window, (T)window.RootFrame.Content);
        }

        private static void Shot(SettingsWindow window, string name) => Assert.Empty(Ui.Capture(window, name));

        // the custom integrations are at the bottom, and the window can't be taller than the screen
        private static void ShotBottom(SettingsWindow window, IntegrationsPage page, string name)
        {
            ((FrameworkElement)page.Content).BringIntoView(new Rect(0, ((FrameworkElement)page.Content).ActualHeight - 1, 1, 1));
            Shot(window, name);
        }

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Appearance_states(Theme theme) => Ui.Run(() =>
        {
            var style = App.Settings.Prop.BootstrapperStyle;
            var selected = App.Settings.Prop.SelectedCustomTheme;
            bool manipulation = App.Settings.Prop.EnableWindowManipulation;
            var themes = new[] { "Made up theme", "Second made up theme with a much longer name that has to wrap" }.Select(x => Path.Combine(Paths.CustomThemes, x)).ToArray();

            try
            {
                foreach (string directory in themes)
                {
                    Directory.CreateDirectory(directory);
                    File.WriteAllText(Path.Combine(directory, "Theme.xml"), "<BloxstrapCustomBootstrapper />");
                }

                App.Settings.Prop.BootstrapperStyle = BootstrapperStyle.CustomDialog;
                App.Settings.Prop.SelectedCustomTheme = "Made up theme";

                foreach (bool enabled in new[] { false, true })
                {
                    App.Settings.Prop.EnableWindowManipulation = enabled;
                    var (window, page) = Open<AppearancePage>(theme);

                    var list = (ListBox)page.FindName("CustomThemesListBox");
                    Assert.True(list.IsVisible);
                    Assert.Equal("Made up theme", list.SelectedItem);
                    Assert.Equal(enabled, ((TextBox)Find(page, x => x is TextBox box && box.Text == App.Settings.Prop.RobloxTitle && System.Windows.Automation.AutomationProperties.GetName(box) == Bloxstrap.Resources.Strings.Menu_Appearance_RobloxTitle_Title)).IsEnabled);
                    Shot(window, $"Appearance-Custom-{(enabled ? "on" : "off")}-{theme}");

                    if (enabled)
                    {
                        list.SelectedIndex = -1;
                        Shot(window, $"Appearance-NoneSelected-{theme}");
                    }

                    window.Hide();
                }
            }
            finally
            {
                App.Settings.Prop.BootstrapperStyle = style;
                App.Settings.Prop.SelectedCustomTheme = selected;
                App.Settings.Prop.EnableWindowManipulation = manipulation;

                foreach (string directory in themes.Where(Directory.Exists))
                    Directory.Delete(directory, true);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Integrations_states_and_a_bad_delay_is_refused(Theme theme) => Ui.Run(() =>
        {
            var integrations = App.Settings.Prop.CustomIntegrations;

            try
            {
                App.Settings.Prop.CustomIntegrations = new()
                {
                    new CustomIntegration { Name = "Made up overlay", Location = @"C:\Made\Up\overlay.exe", Delay = 200, PreLaunch = true },
                    new CustomIntegration { Name = "Another made up tool" }
                };

                var (window, page) = Open<IntegrationsPage>(theme);
                var viewModel = (IntegrationsViewModel)page.DataContext;
                var delay = (TextBox)page.FindName("DelayBox");
                var error = (TextBlock)page.FindName("DelayError");

                Assert.Equal("200", delay.Text);
                Assert.False(error.IsVisible);
                ShotBottom(window, page, $"Integrations-Selected-{theme}");

                foreach (string bad in new[] { "abc", "-1", "1.5", "", "99999999999" })
                {
                    delay.Text = bad;
                    Ui.Settle(50);

                    Assert.True(error.IsVisible, bad);
                }

                delay.Text = "abc";
                Assert.Equal(200, viewModel.SelectedCustomIntegration!.Delay);
                ShotBottom(window, page, $"Integrations-BadDelay-{theme}");

                delay.Text = "750";
                Ui.Settle(50);
                Assert.Equal(750, viewModel.SelectedCustomIntegration.Delay);
                Assert.False(error.IsVisible);

                var list = (ListBox)page.FindName("CustomIntegrationsListBox");
                list.SelectedIndex = 1;
                Ui.Settle(50);
                Assert.Equal("0", delay.Text);

                list.SelectedIndex = -1;
                Ui.Settle(50);
                Assert.False(delay.IsVisible);
                ShotBottom(window, page, $"Integrations-NoneSelected-{theme}");

                window.Hide();
            }
            finally
            {
                App.Settings.Prop.CustomIntegrations = integrations;
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Fleasion_warns_only_while_it_is_on_and_the_file_is_missing(Theme theme) => Ui.Run(() =>
        {
            bool start = App.Settings.Prop.StartFleasion;
            string location = App.Settings.Prop.FleasionLocation;
            string file = Path.Combine(Ui.Folder, "Fleasion.exe");
            string longFile = Path.Combine(Ui.Folder, "Fleasion-v2.5.0b1+g1234567-Windows-with-a-longer-name.exe");

            try
            {
                File.WriteAllText(file, "");
                File.WriteAllText(longFile, "");
                App.Settings.Prop.StartFleasion = false;
                App.Settings.Prop.FleasionLocation = "";

                var (window, page) = Open<IntegrationsPage>(theme);
                var viewModel = (IntegrationsViewModel)page.DataContext;
                var toggle = (Wpf.Ui.Controls.ToggleSwitch)((OptionControl)page.FindName("StartFleasionOption")).InnerContent;
                var row = (ContentControl)page.FindName("FleasionMissingRow");
                var name = (TextBlock)((StackPanel)((OptionControl)page.FindName("FleasionLocationOption")).InnerContent).Children[0];

                void State(string shot, bool missing, string fileName)
                {
                    Ui.Settle(50);
                    Assert.Equal(missing, row.IsVisible);
                    Assert.Equal(fileName, name.IsVisible ? name.Text : "");

                    // the window can't be taller than the screen, so put the end of the group at the bottom
                    var group = (FrameworkElement)LogicalTreeHelper.GetParent(row);
                    group.BringIntoView(new Rect(0, 0, group.ActualWidth, group.ActualHeight + 24));
                    Shot(window, $"Fleasion-{shot}-{theme}");
                }

                State("Off", false, "");

                toggle.IsChecked = true;
                Assert.True(App.Settings.Prop.StartFleasion);
                State("NoFile", true, "");
                Assert.Equal("The Fleasion program is missing, so Roblox starts without it. Download it or choose the file.", ((DockPanel)row.Content).Children.OfType<TextBlock>().Single().Text);

                viewModel.FleasionLocation = file;
                Assert.Equal(file, App.Settings.Prop.FleasionLocation);
                State("Chosen", false, "Fleasion.exe");
                Assert.Equal(file, name.ToolTip);

                viewModel.FleasionLocation = longFile;
                State("LongName", false, Path.GetFileName(longFile));

                File.Delete(longFile);
                window.Navigate(typeof(AppearancePage));
                Ui.Settle();
                window.Navigate(typeof(IntegrationsPage));
                Ui.Settle();
                Assert.Same(page, window.RootFrame.Content);
                State("Deleted", true, Path.GetFileName(longFile));

                toggle.IsChecked = false;
                Assert.False(App.Settings.Prop.StartFleasion);
                State("OffAgain", false, Path.GetFileName(longFile));

                window.Hide();
            }
            finally
            {
                App.Settings.Prop.StartFleasion = start;
                App.Settings.Prop.FleasionLocation = location;
                File.Delete(file);
                File.Delete(longFile);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Fleasion_that_was_installed_without_VuneStrap_is_found(Theme theme) => Ui.Run(() =>
        {
            bool start = App.Settings.Prop.StartFleasion;
            string location = App.Settings.Prop.FleasionLocation;
            string chosen = Path.Combine(Ui.Folder, "Fleasion.exe"), installed = Path.Combine(Ui.Folder, "Fleasion-v2.5.0-Windows.exe");

            try
            {
                File.WriteAllText(chosen, "");
                File.WriteAllText(installed, "");
                App.Settings.Prop.StartFleasion = false;
                App.Settings.Prop.FleasionLocation = "";

                var (window, page) = Open<IntegrationsPage>(theme);
                var viewModel = (IntegrationsViewModel)page.DataContext;
                var option = (OptionControl)page.FindName("FleasionLocationOption");
                var row = (ContentControl)page.FindName("OtherFleasionRow");
                string description = option.Description;

                void State(string shot, string path, string status, string? other)
                {
                    Ui.Settle(50);
                    Assert.Equal(path, App.Settings.Prop.FleasionLocation);
                    Assert.Equal(status, option.Description);
                    Assert.Equal(other, row.IsVisible ? ((DockPanel)row.Content).Children.OfType<TextBlock>().Single().Text : null);
                    ((FrameworkElement)LogicalTreeHelper.GetParent(option)).BringIntoView();
                    Shot(window, $"FleasionInstalled-{shot}-{theme}");
                }

                State("None", "", description, null);

                // somebody installs it and comes back to this window
                Bloxstrap.Integrations.Fleasion.InstalledPaths = () => new[] { installed };
                typeof(Window).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, new object[] { EventArgs.Empty });
                State("Found", installed, "VuneStrap found the Fleasion that is installed on this PC.", null);
                Assert.False(App.Settings.Prop.StartFleasion); // that is up to the user

                viewModel.FleasionLocation = chosen;
                State("Other", chosen, description, "Fleasion-v2.5.0-Windows.exe is also installed on this PC.");

                ((DockPanel)row.Content).Children.OfType<Wpf.Ui.Controls.Button>().Single().Command.Execute(null);
                State("Used", installed, description, null);

                App.Settings.Prop.FleasionLocation = chosen;
                File.Delete(chosen);
                window.Navigate(typeof(AppearancePage));
                Ui.Settle();
                window.Navigate(typeof(IntegrationsPage));
                Ui.Settle();
                State("Reopened", installed, "VuneStrap found the Fleasion that is installed on this PC.", null);

                window.Hide();
            }
            finally
            {
                App.Settings.Prop.StartFleasion = start;
                App.Settings.Prop.FleasionLocation = location;
                File.Delete(chosen);
                File.Delete(installed);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Fleasion_download_ends_with_the_switch_on(Theme theme) => Ui.Run(() =>
        {
            bool start = App.Settings.Prop.StartFleasion;
            string location = App.Settings.Prop.FleasionLocation;
            string file = Bloxstrap.Integrations.Fleasion.DownloadedFile;

            try
            {
                App.Settings.Prop.StartFleasion = false;
                App.Settings.Prop.FleasionLocation = "";

                var (window, page) = Open<IntegrationsPage>(theme);
                var viewModel = (IntegrationsViewModel)page.DataContext;
                var toggle = (Wpf.Ui.Controls.ToggleSwitch)((OptionControl)page.FindName("StartFleasionOption")).InnerContent;
                var option = (OptionControl)page.FindName("FleasionLocationOption");
                var button = ((StackPanel)option.InnerContent).Children.OfType<Wpf.Ui.Controls.Button>().First();

                void Click(string shot, string status)
                {
                    button.Command.Execute(null);
                    Assert.True(SpinWait.SpinUntil(() => { Ui.Settle(20); return !viewModel.DownloadFleasionCommand.IsRunning; }, 10000));
                    Assert.Equal(status, option.Description);
                    ((FrameworkElement)LogicalTreeHelper.GetParent(option)).BringIntoView();
                    Shot(window, $"FleasionDownload-{shot}-{theme}");
                }

                Ui.Server = _ => new(System.Net.HttpStatusCode.InternalServerError);
                Click("Failed", "Couldn't download Fleasion. Check your internet connection and your antivirus program, or get it from the [official download page](https://fleasion.github.io/download/).");
                Assert.False(App.Settings.Prop.StartFleasion);

                FleasionTests.Serve();
                Click("Done", "Fleasion 2.5.0 is installed. It starts with Roblox once you save.");
                Assert.True(toggle.IsChecked);
                Assert.Equal((true, file), (App.Settings.Prop.StartFleasion, App.Settings.Prop.FleasionLocation));

                using (File.OpenRead(file)) // like Windows does while a program is open
                    Click("Open", "Fleasion is open. Exit it from its tray icon, then try again.");

                File.WriteAllText(file, "older version");
                File.SetAttributes(file, FileAttributes.ReadOnly); // access is denied, like when an antivirus program blocks the file
                Click("Blocked", "Couldn't download Fleasion. Check your internet connection and your antivirus program, or get it from the [official download page](https://fleasion.github.io/download/).");
                File.SetAttributes(file, FileAttributes.Normal);

                File.Delete(file); // like an antivirus program does
                viewModel.OnNavigatedTo();
                Ui.Settle();
                var notice = (ContentControl)page.FindName("FleasionMissingRow");
                Assert.True(notice.IsVisible);
                Assert.StartsWith("The downloaded Fleasion is gone. Your antivirus program may have removed it.", ((DockPanel)notice.Content).Children.OfType<TextBlock>().Single().Text);
                notice.BringIntoView();
                Shot(window, $"FleasionDownload-Gone-{theme}");

                window.Hide();
            }
            finally
            {
                App.Settings.Prop.StartFleasion = start;
                App.Settings.Prop.FleasionLocation = location;
                File.Delete(file);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Add_theme_dialog_explains_a_bad_name(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            Directory.CreateDirectory(Paths.CustomThemes);

            var dialog = new AddCustomThemeDialog();
            Ui.Show(dialog);

            var name = (TextBox)dialog.FindName("NameBox");
            Assert.Same(name, System.Windows.Input.FocusManager.GetFocusedElement(dialog));

            name.Text = "bad:name?";
            var ok = (System.Windows.Controls.Primitives.ButtonBase)Find(dialog, x => x is Wpf.Ui.Controls.Button button && button.IsDefault);
            ok.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

            Assert.False(dialog.Created);
            Assert.Empty(Ui.Capture(dialog, $"AddTheme-BadName-{theme}"));
            dialog.Hide();
        });

        /// <summary>The accent is the colour of links as well as the background of buttons, so it has to be readable as both.</summary>
        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Text_stands_out_from_its_background(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            new LaunchMenuDialog().ApplyTheme();

            void Check(string text, string background)
            {
                var light = new[] { text, background }.Select(x => (Color)Application.Current.Resources[x]).Select(x => 0.2126 * x.ScR + 0.7152 * x.ScG + 0.0722 * x.ScB + 0.05).OrderBy(x => x).ToArray();
                Assert.True(light[1] / light[0] >= 4.5, $"{text} on {background} has a contrast of {light[1] / light[0]:0.0}, not 4.5");
            }

            foreach (string background in new[] { "ContentBackground", "GroupBackground", "PopupBackground" })
                foreach (string text in new[] { "TextFillColorPrimary", "TextFillColorSecondary", "TextFillColorTertiary", "AccentColor" })
                    Check(text, background);

            Check("TextOnAccentFillColorPrimary", "AccentColor");
        });

        private static DependencyObject Find(DependencyObject root, Func<DependencyObject, bool> match)
        {
            var queue = new Queue<DependencyObject>(new[] { root });

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                if (match(current))
                    return current;

                foreach (var child in LogicalTreeHelper.GetChildren(current).OfType<DependencyObject>())
                    queue.Enqueue(child);
            }

            throw new InvalidOperationException("Not found");
        }
    }
}
