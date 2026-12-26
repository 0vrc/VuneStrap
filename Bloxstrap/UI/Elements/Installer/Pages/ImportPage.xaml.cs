using System.Windows;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Installer.Pages
{
    /// <summary>
    /// Interaction logic for ImportPage.xaml. Comes after the install, so it writes into the new folder.
    /// </summary>
    public partial class ImportPage
    {
        private readonly ImportViewModel _viewModel = new();

        public ImportPage()
        {
            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportViewModel.IsBusy) && Window.GetWindow(this) is MainWindow window)
                {
                    window._viewModel.SetIdle(_viewModel.IsIdle);
                    window.SetButtonEnabled("next", _viewModel.IsIdle);
                }
            };

            _viewModel.SettingsReplaced = () =>
            {
                if (Window.GetWindow(this) is MainWindow window)
                {
                    window.ApplyTheme();
                    SetNextText(window);
                }
            };

            DataContext = _viewModel;
            InitializeComponent();
        }

        // until something was imported, moving on skips the step
        private void SetNextText(MainWindow window) =>
            window.SetNextButtonText(_viewModel.HasImported ? Strings.Common_Navigation_Next : Strings.Installer_Import_Skip);

        private void UiPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is MainWindow window)
                SetNextText(window);
        }
    }
}
