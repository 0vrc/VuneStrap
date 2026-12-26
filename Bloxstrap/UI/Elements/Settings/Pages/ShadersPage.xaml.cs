using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ShadersPage.xaml
    /// </summary>
    public partial class ShadersPage
    {
        public ShadersPage()
        {
            DataContext = new ShadersViewModel();
            InitializeComponent();
        }
    }
}
