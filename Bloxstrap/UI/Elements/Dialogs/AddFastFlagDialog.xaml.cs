using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Bloxstrap.Resources;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Interaction logic for AddFastFlagDialog.xaml
    /// </summary>
    public partial class AddFastFlagDialog
    {
        public MessageBoxResult Result = MessageBoxResult.Cancel;

        public AddFastFlagDialog()
        {
            InitializeComponent();
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.FileTypes_JSONFiles}|*.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            JsonTextBox.Text = File.ReadAllText(dialog.FileName);
        }

        public static bool IsValidName(string name) => Regex.IsMatch(name, @"^[A-Za-z0-9_]+\z");

        private void FlagNameTextBox_TextChanged(object sender, TextChangedEventArgs e) => NameError.Visibility = Visibility.Collapsed;

        private void OKButton_Click(object sender, RoutedEventArgs e)
        {
            string name = FlagNameTextBox.Text.Trim();

            if (Tabs.SelectedIndex == 0 && !IsValidName(name))
            {
                NameError.Text = String.Format(Strings.Menu_FastFlagEditor_InvalidCharacter, name);
                NameError.Visibility = Visibility.Visible;
                FlagNameTextBox.Focus();
                return;
            }

            Result = MessageBoxResult.OK;
            Close();
        }
    }
}
