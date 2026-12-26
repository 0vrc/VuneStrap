using System.Windows;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ImportPage.xaml
    /// </summary>
    public partial class ImportPage
    {
        public ImportPage()
        {
            var viewModel = new ImportViewModel();

            viewModel.BeforeImport = source =>
            {
                if (!viewModel.Ask(String.Format(Strings.Menu_Import_Question, source.Name)))
                    return false;

                ImportViewModel.DropUnsavedChanges();
                return true;
            };

            viewModel.SettingsReplaced = () => (Window.GetWindow(this) as MainWindow)?.ReloadPages(typeof(ImportPage));

            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportViewModel.IsBusy) && Window.GetWindow(this)?.DataContext is MainWindowViewModel window)
                    window.IsIdle = viewModel.IsIdle;
            };

            DataContext = viewModel;
            InitializeComponent();
        }
    }
}
