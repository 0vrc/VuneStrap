using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Settings;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.ViewModels.Settings;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;
using InstallerWindow = Bloxstrap.UI.Elements.Installer.MainWindow;
using InstallerImportPage = Bloxstrap.UI.Elements.Installer.Pages.ImportPage;
using ToggleSwitch = Wpf.Ui.Controls.ToggleSwitch;
using CardExpander = Wpf.Ui.Controls.CardExpander;

namespace VuneStrap.Tests
{
    public class ImportPageTests
    {
        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Import_replaces_settings_on_pages_that_are_already_open(Theme theme) => WithSource(theme, source =>
        {
            var window = Open();
            window.Navigate(typeof(BehaviourPage));
            Ui.Settle();
            Assert.True(ConfirmLaunches(window));
            App.FastFlags.Prop["DFIntUnsaved"] = "1"; // another page's unsaved change

            var viewModel = OpenImportPage(window);
            Capture(window, $"Import-before-{theme}");

            string question = "";
            viewModel.Ask = text => { question = text; return true; };
            viewModel.ImportCommand.Execute(null);
            Assert.False(((MainWindowViewModel)window.DataContext).IsIdle);
            window.Close(); // refused while importing
            Wait(viewModel);

            Assert.True(window.IsVisible);
            Assert.True(((MainWindowViewModel)window.DataContext).IsIdle);
            Assert.Contains("Fishstrap", question);
            Assert.Equal(1, viewModel.Fraction);
            Assert.False(App.FastFlags.Prop.ContainsKey("DFIntUnsaved"));
            Assert.Equal(String.Format(Strings.Menu_Import_Summary, viewModel.Imported.Count, 1, 1, 1), viewModel.Notice!.Title);
            Assert.Contains(viewModel.Problems, x => x.Title == "Update Roblox");
            Assert.Contains(viewModel.Imported, x => x.Title == "Confirm Launches");
            Assert.True(File.Exists(viewModel.Notice.File));
            Capture(window, $"Import-results-{theme}");

            Find<CardExpander>((DependencyObject)window.RootFrame.Content).Single().IsExpanded = true;
            Capture(window, $"Import-results-open-{theme}");

            window.Navigate(typeof(BehaviourPage));
            Ui.Settle();
            Assert.False(ConfirmLaunches(window));

            // the search was rebuilt along with the pages
            window.SearchBox.Text = Strings.Menu_Behaviour_ConfirmLaunches_Title;
            Assert.Contains(Strings.Menu_Behaviour_ConfirmLaunches_Title, window.SearchBox.ItemsSource);
            window.SearchBox.Clear();
            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Reset_backs_up_first_and_keeps_mods(Theme theme) => WithSource(theme, source =>
        {
            App.Settings.Prop.ConfirmLaunches = false;
            App.Settings.Save();
            string mod = Path.Combine(Paths.Modifications, "made-up.txt");
            Directory.CreateDirectory(Paths.Modifications);
            File.WriteAllText(mod, "mod");

            var window = Open();
            var viewModel = OpenImportPage(window);

            viewModel.Ask = _ => false;
            viewModel.ResetCommand.Execute(null);
            Assert.False(App.Settings.Prop.ConfirmLaunches);

            viewModel.Ask = _ => true;
            viewModel.ResetCommand.Execute(null);

            Assert.True(App.Settings.Prop.ConfirmLaunches);
            Assert.True(File.Exists(mod));
            Assert.StartsWith("before-reset-", Path.GetFileName(viewModel.OwnNotice!.File));

            using (var zip = ZipFile.OpenRead(viewModel.OwnNotice.File!))
                Assert.Contains(zip.Entries, x => x.FullName == "Settings.json");

            Capture(window, $"Import-reset-{theme}");
            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Nothing_found_and_a_refused_backup_are_explained(Theme theme) => WithSource(theme, source =>
        {
            var window = Open();
            var viewModel = OpenImportPage(window);

            var save = viewModel.SaveBackup(source, Path.Combine(source.Folder, "inside.zip"));
            Ui.Settle();
            Assert.True(save.IsCompleted);
            Assert.Equal(Strings.Import_BackupInSource, viewModel.Notice!.Message);
            Capture(window, $"Import-backup-error-{theme}");

            ImportViewModel.FindSources = () => new();
            var fresh = new ImportViewModel();
            ((FrameworkElement)window.RootFrame.Content).DataContext = fresh;
            fresh.Refresh();
            Assert.True(fresh.NothingFound);
            Capture(window, $"Import-nothing-{theme}");
            window.Hide();
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Installer_has_an_import_step_that_can_be_skipped(Theme theme) => WithSource(theme, source =>
        {
            ImportViewModel.FindSources = () => new() { source, new("Bloxstrap", source.Folder, new Version(2, 12, 0)) };

            var window = new InstallerWindow();
            Ui.Show(window);
            window.Navigate(typeof(InstallerImportPage)); // never the Next button, it installs
            window.SetButtonEnabled("back", false);
            Ui.Settle();

            Assert.Equal(4, window._viewModel.Steps.Count);
            Assert.Equal(Strings.Installer_Import_Skip, window._viewModel.NextButtonText);
            Capture(window, $"Installer-Import-{theme}");

            var page = (InstallerImportPage)window.GetFrame().Content;
            var viewModel = (ImportViewModel)page.DataContext;
            viewModel.ImportCommand.Execute(null);
            Assert.False(window._viewModel.NextButtonEnabled);
            Wait(viewModel);

            Assert.True(window._viewModel.NextButtonEnabled);
            Assert.Equal(Strings.Common_Navigation_Next, window._viewModel.NextButtonText);
            Assert.False(App.Settings.Prop.ConfirmLaunches);
            Capture(window, $"Installer-Import-results-{theme}");
            window.Hide();
        });

        private static SettingsWindow Open()
        {
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = 1000, Height = 1100 };

            var window = new SettingsWindow(false);
            Ui.Show(window);
            return window;
        }

        private static ImportViewModel OpenImportPage(SettingsWindow window)
        {
            window.Navigate(typeof(ImportPage));
            Ui.Settle();
            return (ImportViewModel)((FrameworkElement)window.RootFrame.Content).DataContext;
        }

        private static void Capture(Window window, string name)
        {
            var errors = Ui.Capture(window, name);
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        private static void Wait(ImportViewModel viewModel)
        {
            for (int i = 0; i < 100 && viewModel.IsBusy; i++)
                Ui.Settle(50);

            Assert.False(viewModel.IsBusy);
            Ui.Settle();
        }

        private static bool ConfirmLaunches(SettingsWindow window) =>
            ((ToggleSwitch)Find<OptionControl>((DependencyObject)window.RootFrame.Content)
                .Single(x => x.Header == Strings.Menu_Behaviour_ConfirmLaunches_Title).InnerContent).IsChecked == true;

        private static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                if (child is T match)
                    yield return match;

                foreach (T nested in Find<T>(child))
                    yield return nested;
            }
        }

        private static void WithSource(Theme theme, Action<ImportSource> test) => Ui.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName(), "Fishstrap");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "Settings.json"),
                "{\"Theme\":" + (int)theme + ",\"ConfirmLaunches\":false,\"BootstrapperTitle\":\"Fishstrap\",\"UpdateRoblox\":true,\"Channel\":5}");

            var source = new ImportSource("Fishstrap", folder, new Version(3, 3, 1));
            var settings = App.Settings.Prop;
            var finder = ImportViewModel.FindSources;
            bool quiet = App.LaunchSettings.QuietFlag.Active;

            App.Settings.Prop = new() { Theme = theme };
            App.Settings.Save();
            App.LaunchSettings.QuietFlag.Active = true;
            ImportViewModel.FindSources = () => new() { source };

            try
            {
                test(source);
            }
            finally
            {
                ImportViewModel.FindSources = finder;
                App.LaunchSettings.QuietFlag.Active = quiet;
                App.Settings.Prop = settings;
                File.Delete(App.Settings.FileLocation);

                foreach (string made in new[] { "Backups", "Modifications" }.Select(x => Path.Combine(Paths.Base, x)).Where(Directory.Exists))
                    Directory.Delete(made, true);

                Directory.Delete(Path.GetDirectoryName(folder)!, true);
            }
        });
    }
}
