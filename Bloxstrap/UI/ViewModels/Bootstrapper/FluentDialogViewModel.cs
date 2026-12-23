using Bloxstrap.AppData;
using Bloxstrap.RobloxInterfaces;
using System;
using System.Threading.Channels;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;

namespace Bloxstrap.UI.ViewModels.Bootstrapper
{
    public class FluentDialogViewModel : BootstrapperDialogViewModel
    {
        //TODO: FIX THE VERSION TEXT!
        public BackgroundType WindowBackdropType { get; set; } = BackgroundType.Mica;
        public SolidColorBrush MainWindowBackgroundBrush { get; set; } = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        public string VersionText { get; set; }
        public string ChannelText
        {
            get => _channelText;
            set
            {
                _channelText = value;
                OnPropertyChanged(nameof(ChannelText));
            }
        }
        private string _channelText = string.Empty;
        public FluentDialogViewModel(IBootstrapperDialog dialog, bool aero, string version) : base(dialog)
        {
            WindowBackdropType = aero ? BackgroundType.Aero : BackgroundType.Mica;

            if (App.Settings.Prop.UseAcrylicBackground)
            {
                byte opactiy = App.Settings.Prop.AcrylicBackgroundOpacity;

                MainWindowBackgroundBrush = App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Light ?
                    new SolidColorBrush(Color.FromArgb(opactiy, 250, 250, 250)) :
                    new SolidColorBrush(Color.FromArgb(opactiy, 32, 32, 32));
            }

            if (aero)
            {
                // solid if transparency effects are switched off in Windows
                bool transparent = Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) is not 0;
                byte alpha = (byte)(transparent ? 205 : 255); // keeps the text readable over a white and over a black window

                MainWindowBackgroundBrush = App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Light ?
                    new SolidColorBrush(Color.FromArgb(alpha, 225, 225, 225)) :
                    new SolidColorBrush(Color.FromArgb(alpha, 30, 30, 30));
            }

            VersionText = $"{Strings.Common_Version}: {version}";
            ChannelText = $"{Strings.Common_Channel}: {Deployment.Channel}";

            Deployment.ChannelChanged += (_, newChannel) =>
            {
                ChannelText = $"{Strings.Common_Channel}: {newChannel}";
            };
        }
    }
}
