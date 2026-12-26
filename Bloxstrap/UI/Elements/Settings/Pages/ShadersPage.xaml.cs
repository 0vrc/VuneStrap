using System.Windows;
using System.Windows.Controls;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ShadersPage.xaml
    /// </summary>
    public partial class ShadersPage
    {
        private readonly ShadersViewModel _viewModel = new();

        public ShadersPage()
        {
            DataContext = _viewModel;
            InitializeComponent();

            _viewModel.PropertyChanged += (_, _) => CheckPreset();
            CheckPreset();
        }

        private void CheckPreset()
        {
            foreach (var button in ((Panel)PresetRow.InnerContent).Children.OfType<RadioButton>())
                button.IsChecked = ShaderEffects.Presets[(ShaderPreset)button.Tag] == _viewModel.Effects;
        }

        private void PresetButton_Click(object sender, RoutedEventArgs e) => _viewModel.Apply((ShaderPreset)((FrameworkElement)sender).Tag);
    }
}
