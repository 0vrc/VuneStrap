using System.Windows;
using System.Windows.Controls;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for HomePage.xaml
    /// </summary>
    public partial class HomePage
    {
        public HomePage()
        {
            var viewModel = new HomeViewModel();
            DataContext = viewModel;
            InitializeComponent();

            // the window keeps one instance, and the user changes settings elsewhere and comes back
            Loaded += (_, _) =>
            {
                viewModel.Refresh();

                // not a binding: the search creates pages outside a window, and it would report an error there
                PlayButton.Command = (Window.GetWindow(this)?.DataContext as MainWindowViewModel)?.SaveAndLaunchSettingsCommand;
            };
        }

        private void Card_Click(object sender, RoutedEventArgs e) =>
            (Window.GetWindow(this) as MainWindow)?.Navigate((Type)((Button)sender).Tag);

        private void Studio_Click(object sender, RoutedEventArgs e)
        {
            // saved first, like Play, so Studio gets what's on screen
            (Window.GetWindow(this) as MainWindow)?.Save();
            Process.Start(Paths.Application, "-studio");
        }
    }
}
