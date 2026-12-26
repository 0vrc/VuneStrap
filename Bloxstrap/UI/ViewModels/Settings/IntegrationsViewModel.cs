using Bloxstrap.Integrations;
using Bloxstrap.UI.Elements.Controls;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Wpf.Ui.Common.Interfaces;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class IntegrationsViewModel : NotifyPropertyChangedViewModel, INavigationAware
    {

        public bool VulkanFullscreenAllowed => App.Settings.Prop.EnableWindowManipulation && (App.FastFlags.GetPreset("Rendering.Mode.Vulkan") ?? "False").Equals("True", StringComparison.OrdinalIgnoreCase);

        public bool EnableRobloxBackgroundApp
        {
            get => App.Settings.Prop.EnableRobloxBackgroundApp;
            set => App.Settings.Prop.EnableRobloxBackgroundApp = value;
        }

        public IReadOnlyCollection<RobloxTheme> RobloxThemes { get; } = RobloxThemeEx.Selections;

        public RobloxTheme RobloxTheme
        {
            get => App.Settings.Prop.RobloxTheme;
            set => App.Settings.Prop.RobloxTheme = value;
        }

        public ICommand AddIntegrationCommand => new RelayCommand(AddIntegration);

        public ICommand DeleteIntegrationCommand => new RelayCommand(DeleteIntegration);

        public ICommand BrowseIntegrationLocationCommand => new RelayCommand(BrowseIntegrationLocation);

        public ICommand BrowseFleasionLocationCommand => new RelayCommand(BrowseFleasionLocation);

        public ICommand UseInstalledFleasionCommand => new RelayCommand(() => FleasionLocation = InstalledFleasion!);

        private const string FleasionDownloadPage = "https://fleasion.github.io/download/";

        private static string FleasionDescription => String.Format(Strings.Menu_Integrations_FleasionLocation_Description, FleasionDownloadPage);

        public IAsyncRelayCommand DownloadFleasionCommand { get; } // disabled while it runs

        public string FleasionStatus { get; private set; } = FleasionDescription;

        public IntegrationsViewModel() => DownloadFleasionCommand = new AsyncRelayCommand(DownloadFleasion);

        public bool StartFleasion
        {
            get => App.Settings.Prop.StartFleasion;
            set
            {
                App.Settings.Prop.StartFleasion = value;
                OnPropertyChanged(nameof(StartFleasion));
                OnPropertyChanged(nameof(IsFleasionMissing));
            }
        }

        public string FleasionLocation
        {
            get => App.Settings.Prop.FleasionLocation;
            set
            {
                App.Settings.Prop.FleasionLocation = value;
                SetFleasionStatus(FleasionDescription); // the old one was about the previous file
                OnPropertyChanged(nameof(FleasionLocation));
                OnPropertyChanged(nameof(OtherFleasionText));
                OnPropertyChanged(nameof(FleasionFileName));
                OnPropertyChanged(nameof(FleasionMissingText));
                OnPropertyChanged(nameof(IsFleasionMissing));
            }
        }

        public string FleasionFileName => Path.GetFileName(FleasionLocation);

        public bool IsFleasionMissing => StartFleasion && !File.Exists(FleasionLocation);

        // downloading again doesn't help if an antivirus program removes the file each time
        public string FleasionMissingText => FleasionLocation == Fleasion.DownloadedFile
            ? Strings.Menu_Integrations_FleasionDownload_Gone
            : Strings.Menu_Integrations_FleasionLocation_Missing;

        public string? InstalledFleasion { get; private set; }

        public string? OtherFleasionText => InstalledFleasion is null || InstalledFleasion.Equals(FleasionLocation, StringComparison.OrdinalIgnoreCase)
            ? null
            : String.Format(Strings.Menu_Integrations_FleasionLocation_Other, Path.GetFileName(InstalledFleasion));

        /// <summary>Somebody may install or remove Fleasion while the settings are open</summary>
        public void FindFleasion()
        {
            InstalledFleasion = Fleasion.FindInstalled();

            if (InstalledFleasion is not null && !File.Exists(FleasionLocation))
            {
                FleasionLocation = InstalledFleasion;
                SetFleasionStatus(Strings.Menu_Integrations_FleasionLocation_Found);
            }

            OnPropertyChanged(nameof(InstalledFleasion));
            OnPropertyChanged(nameof(OtherFleasionText));
            OnPropertyChanged(nameof(IsFleasionMissing));
        }

        public void OnNavigatedTo()
        {
            OnPropertyChanged(nameof(VulkanFullscreenAllowed));
            OnPropertyChanged(nameof(EnableFakeBorderlessFullscreen));
            FindFleasion();
        } // vulkan is updated on a different page so we do this

        public void OnNavigatedFrom() { }

        private void AddIntegration()
        {
            CustomIntegrations.Add(new CustomIntegration()
            {
                Name = Strings.Menu_Integrations_Custom_NewIntegration
            });

            SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;

            OnPropertyChanged(nameof(SelectedCustomIntegrationIndex));
            OnPropertyChanged(nameof(IsCustomIntegrationSelected));
        }

        private void DeleteIntegration()
        {
            if (SelectedCustomIntegration is null)
                return;

            CustomIntegrations.Remove(SelectedCustomIntegration);

            if (CustomIntegrations.Count > 0)
            {
                SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;
                OnPropertyChanged(nameof(SelectedCustomIntegrationIndex));
            }

            OnPropertyChanged(nameof(IsCustomIntegrationSelected));
        }

        private async Task DownloadFleasion()
        {
            if (Fleasion.IsDownloadedFileOpen())
            {
                SetFleasionStatus(Strings.Menu_Integrations_FleasionDownload_Open);
                return;
            }

            try
            {
                void Downloading(double done) => SetFleasionStatus(String.Format(Strings.Menu_Integrations_FleasionDownload_Running, done));
                Downloading(0);

                // on another thread, so that the last progress report can't arrive after the result
                var progress = new Progress<double>(Downloading);
                string version = await Task.Run(() => Fleasion.Download(progress));

                FleasionLocation = Fleasion.DownloadedFile;
                StartFleasion = true;
                SetFleasionStatus(String.Format(Strings.Menu_Integrations_FleasionDownload_Done, version));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("IntegrationsViewModel::DownloadFleasion", ex);
                SetFleasionStatus(String.Format(Strings.Menu_Integrations_FleasionDownload_Failed, FleasionDownloadPage));
            }
        }

        private void SetFleasionStatus(string status)
        {
            if (status == FleasionStatus)
                return; // a download reports hundreds of times

            FleasionStatus = status;
            OnPropertyChanged(nameof(FleasionStatus));
        }

        private void BrowseFleasionLocation()
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_Integrations_FleasionLocation_Title}|*.exe"
            };

            if (dialog.ShowDialog() == true)
                FleasionLocation = dialog.FileName;
        }

        private void BrowseIntegrationLocation()
        {
            if (SelectedCustomIntegration is null)
                return;

            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_AllFiles}|*.*"
            };

            if (dialog.ShowDialog() != true)
                return;

            SelectedCustomIntegration.Name = dialog.SafeFileName;
            SelectedCustomIntegration.Location = dialog.FileName;
            OnPropertyChanged(nameof(SelectedCustomIntegration));
        }

        public bool ActivityTrackingEnabled
        {
            get => App.Settings.Prop.EnableActivityTracking;
            set
            {
                App.Settings.Prop.EnableActivityTracking = value;

                if (!value)
                {
                    ShowServerDetailsEnabled = value;
                    DisableAppPatchEnabled = value;
                    DiscordActivityEnabled = value;
                    DiscordActivityJoinEnabled = value;

                    OnPropertyChanged(nameof(ShowServerDetailsEnabled));
                    OnPropertyChanged(nameof(DisableAppPatchEnabled));
                    OnPropertyChanged(nameof(DiscordActivityEnabled));
                    OnPropertyChanged(nameof(DiscordActivityJoinEnabled));
                }
            }
        }

        public bool ShowServerDetailsEnabled
        {
            get => App.Settings.Prop.ShowServerDetails;
            set => App.Settings.Prop.ShowServerDetails = value;
        }

        public bool DiscordActivityEnabled
        {
            get => App.Settings.Prop.UseDiscordRichPresence;
            set
            {
                App.Settings.Prop.UseDiscordRichPresence = value;

                if (!value)
                {
                    DiscordActivityJoinEnabled = value;
                    DiscordInvitesEnabled = value;
                    DiscordAccountOnProfile = value;
                    OnPropertyChanged(nameof(DiscordActivityJoinEnabled));
                    OnPropertyChanged(nameof(DiscordInvitesEnabled));
                    OnPropertyChanged(nameof(DiscordAccountOnProfile));
                }
            }
        }
        public IReadOnlyList<DiscordRPCStatusDisplay> DiscordActivityStatusDisplayTypes => DiscordRPCStatusDisplayEx.Selections;

        public DiscordRPCStatusDisplay DiscordActivityStatusDisplayType
        {
            get => App.Settings.Prop.RichPresenceStatusDisplayType;
            set => App.Settings.Prop.RichPresenceStatusDisplayType = value;
        }

        public bool DiscordActivityJoinEnabled
        {
            get => !App.Settings.Prop.HideRPCButtons;
            set => App.Settings.Prop.HideRPCButtons = !value;
        }

        public bool DiscordInvitesEnabled
        {
            get => App.Settings.Prop.AllowDiscordInvites;
            set => App.Settings.Prop.AllowDiscordInvites = value;
        }

        public bool DiscordAccountOnProfile
        {
            get => App.Settings.Prop.ShowAccountOnRichPresence;
            set => App.Settings.Prop.ShowAccountOnRichPresence = value;
        }

        public bool DisableAppPatchEnabled
        {
            get => App.Settings.Prop.UseDisableAppPatch;
            set => App.Settings.Prop.UseDisableAppPatch = value;
        }

        public ObservableCollection<CustomIntegration> CustomIntegrations
        {
            get => App.Settings.Prop.CustomIntegrations;
            set => App.Settings.Prop.CustomIntegrations = value;
        }

        public bool EnableWindowManipulation
        {
            get => App.Settings.Prop.EnableWindowManipulation;
            set
            {
                App.Settings.Prop.EnableWindowManipulation = value;

                if (!value)
                    EnableFakeBorderlessFullscreen = false;

                OnPropertyChanged(nameof(VulkanFullscreenAllowed));
                OnPropertyChanged(nameof(EnableFakeBorderlessFullscreen));
            }
        }

        public bool EnableFakeBorderlessFullscreen
        {
            get => App.Settings.Prop.FakeBorderlessFullscreen;
            set => App.Settings.Prop.FakeBorderlessFullscreen = VulkanFullscreenAllowed && value;
        }

        private CustomIntegration? _selectedCustomIntegration;

        public CustomIntegration? SelectedCustomIntegration
        {
            get => _selectedCustomIntegration;
            set
            {
                _selectedCustomIntegration = value;
                _delayText = value?.Delay.ToString(CultureInfo.InvariantCulture) ?? "";
                DelayError = "";

                OnPropertyChanged(nameof(IsCustomIntegrationSelected));
                OnPropertyChanged(nameof(SelectedCustomIntegrationDelay));
                OnPropertyChanged(nameof(DelayError));
            }
        }

        private string _delayText = "";

        // text, so that a bad value can be explained instead of the binding silently dropping it
        public string SelectedCustomIntegrationDelay
        {
            get => _delayText;
            set
            {
                _delayText = value;

                if (SelectedCustomIntegration is null)
                    return;

                if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int delay))
                {
                    SelectedCustomIntegration.Delay = delay;
                    DelayError = "";
                }
                else
                {
                    DelayError = String.Format(Strings.Menu_Integrations_Custom_LaunchDelay_Invalid, SelectedCustomIntegration.Delay);
                }

                OnPropertyChanged(nameof(DelayError));
            }
        }

        public string DelayError { get; private set; } = "";

        public int SelectedCustomIntegrationIndex { get; set; }
        public bool IsCustomIntegrationSelected => SelectedCustomIntegration is not null;
    }
}
