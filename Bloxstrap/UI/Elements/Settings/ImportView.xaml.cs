using System.Windows;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Importing from Fishstrap or Bloxstrap. The host sets an ImportViewModel as the data context.
    /// </summary>
    public partial class ImportView
    {
        public ImportView() => InitializeComponent();

        // looked up when the view is on screen, not when the search builds the page
        private void UserControl_Loaded(object sender, RoutedEventArgs e) => (DataContext as ImportViewModel)?.Refresh();
    }
}
