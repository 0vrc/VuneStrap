using Bloxstrap.RobloxInterfaces;
using System.Windows;
using CommunityToolkit.Mvvm.Input;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class ChannelViewModel : NotifyPropertyChangedViewModel
    {
        public bool IsRobloxInstallationMissing => String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid) && String.IsNullOrEmpty(App.RobloxState.Prop.Studio.VersionGuid);
        
        public ChannelViewModel()
        {
            Task.Run(() => LoadChannelDeployInfo(App.Settings.Prop.Channel));

            UpdateCommand = new AsyncRelayCommand(CheckOrUpdate);
            UpdateCommand.Execute(null);
        }

        private GithubRelease? _update;
        private string? _updateFile;

        /// <summary>Set by the page: closes this version and starts the downloaded one</summary>
        public Action<string>? Restart;

        public IAsyncRelayCommand UpdateCommand { get; } // disabled while it runs
        public string UpdateStatus { get; private set; } = null!;
        public bool HasUpdate => _update is not null;
        public string UpdateAction => _update is null ? Strings.Menu_Channel_Update_Check
            : _updateFile is null ? Strings.Menu_Channel_Update_Now
            : Strings.Menu_Channel_Update_Restart;

        // does whatever the button says
        private async Task CheckOrUpdate()
        {
            string Version() => _update!.TagName.TrimStart('v');

            try
            {
                if (_update is null)
                {
                    SetUpdateStatus(Strings.Menu_Channel_Update_Checking);
                    _update = await Updater.Find();

                    SetUpdateStatus(_update is null
                        ? String.Format(Strings.Menu_Channel_Update_Newest, Updater.InstalledVersion)
                        : String.Format(Strings.Menu_Channel_Update_Available, Version(), Updater.InstalledVersion, $"{App.ProjectDownloadLink}/tag/{_update.TagName}"));
                }
                else if (_updateFile is null)
                {
                    void Downloading(double done) => SetUpdateStatus(String.Format(Strings.Menu_Channel_Update_Downloading, Version(), done));
                    Downloading(0);

                    // on another thread, so that the last progress report can't arrive after the result
                    var progress = new Progress<double>(Downloading);
                    _updateFile = await Task.Run(() => Updater.Download(_update, progress));

                    SetUpdateStatus(String.Format(Strings.Menu_Channel_Update_Ready, Version()));
                }
                else if (Updater.IsBlocked())
                {
                    SetUpdateStatus(String.Format(Strings.Menu_Channel_Update_Blocked, Version()));
                }
                else
                {
                    Restart?.Invoke(_updateFile);
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("ChannelViewModel::CheckOrUpdate", ex);

                _updateFile = null;
                SetUpdateStatus(_update is null
                    ? Strings.Menu_Channel_Update_CheckFailed
                    : String.Format(Strings.Menu_Channel_Update_Failed, Version(), App.ProjectDownloadLink));
            }

            OnPropertyChanged(nameof(HasUpdate));
            OnPropertyChanged(nameof(UpdateAction));
        }

        private void SetUpdateStatus(string status)
        {
            if (status == UpdateStatus)
                return; // a download reports hundreds of times

            UpdateStatus = status;
            OnPropertyChanged(nameof(UpdateStatus));
        }
        
        private bool ValidateDomain(string domain)
        {
            const string domainPattern = @"^([a-zA-Z0-9.-]+)\.([a-zA-Z0-9]+)$";

            return Regex.IsMatch(domain, domainPattern) && Uri.CheckHostName(domain) == UriHostNameType.Dns;
        }

        private string? _loadingChannel;

        private async Task LoadChannelDeployInfo(string channel)
        {
            _loadingChannel = channel;

            ShowLoadingError = false;
            OnPropertyChanged(nameof(ShowLoadingError));

            ChannelInfoLoadingText = Strings.Menu_Channel_Switcher_Fetching;
            OnPropertyChanged(nameof(ChannelInfoLoadingText));

            ChannelDeployInfo = null;
            OnPropertyChanged(nameof(ChannelDeployInfo));

            try
            {
                bool isPrivate = await Deployment.IsChannelPrivate(channel);
                if (App.Cookies.Loaded && isPrivate && string.IsNullOrEmpty(Deployment.ChannelToken))
                {
                    UserChannel? userChannel = await Deployment.GetUserChannel("WindowsPlayer");

                    if (userChannel?.Token is not null)
                        Deployment.ChannelToken = userChannel.Token;
                }

                ClientVersion info = await Deployment.GetInfo(channel, true, true);

                if (channel != _loadingChannel)
                    return; // another channel was typed in the meantime

                ShowChannelWarning = info.IsBehindDefaultChannel;
                OnPropertyChanged(nameof(ShowChannelWarning));

                ChannelDeployInfo = new DeployInfo
                {
                    Version = info.Version,
                    VersionGuid = isPrivate ? "version-private" : info.VersionGuid, // we dont want to return the hash of private channels for obvious reason
                    Timestamp = info.Timestamp?.ToLocalTime().ToString() ?? "?"
                };

                App.State.Prop.IgnoreOutdatedChannel = true;

                OnPropertyChanged(nameof(ChannelDeployInfo));
            }
            catch (Exception) when (channel != _loadingChannel)
            {
            }
            catch (InvalidChannelException ex)
            {
                ShowLoadingError = true;
                OnPropertyChanged(nameof(ShowLoadingError));

                // channels that dont exist also throw HttpStatusCode.Unauthorized
                if (ex.StatusCode == HttpStatusCode.Unauthorized)
                    ChannelInfoLoadingText = Strings.Menu_Channel_Switcher_Unauthorized;
                else
                    ChannelInfoLoadingText = $"An HTTP error occurred ({ex.StatusCode})"; // i dont think we need strings for errors

                OnPropertyChanged(nameof(ChannelInfoLoadingText));
            }
            catch (Exception ex)
            {
                // without this a network error leaves the loading ring spinning forever
                App.Logger.WriteException("ChannelViewModel::LoadChannelDeployInfo", ex);

                ShowLoadingError = true;
                OnPropertyChanged(nameof(ShowLoadingError));

                ChannelInfoLoadingText = Strings.Menu_Channel_Switcher_Failed;
                OnPropertyChanged(nameof(ChannelInfoLoadingText));
            }
        }


        public bool ShowLoadingError { get; set; } = false;
        public bool ShowChannelWarning { get; set; } = false;

        public DeployInfo? ChannelDeployInfo { get; private set; } = null;
        public string ChannelInfoLoadingText { get; private set; } = null!;

        public string ViewChannel
        {
            get => App.Settings.Prop.Channel;
            set
            {
                value = value.Trim();
                Task.Run(() => LoadChannelDeployInfo(value));
                
                if (value.ToLower() == "live" || value.ToLower() == "zlive") // we are replacing those to prevent any issues
                {
                    App.Settings.Prop.Channel = Deployment.DefaultChannel;
                } else {
                    App.Settings.Prop.Channel = value;
                }
            }
        }

        public bool UpdateCheckingEnabled
        {
            get => App.Settings.Prop.CheckForUpdates;
            set => App.Settings.Prop.CheckForUpdates = value;
        }

        public bool StaticDirectory
        {
            get => App.Settings.Prop.StaticDirectory;
            set => App.Settings.Prop.StaticDirectory = value;
        }

        public bool UpdateRoblox
        {
            get => App.Settings.Prop.UpdateRoblox;
            set
            {
                App.Settings.Prop.UpdateRoblox = value;
                OnPropertyChanged(nameof(UpdateRoblox));
            }
        }

        public static List<string> ClientDistributions => Distributions.GetDistributions();

        public string SelectedDistribution
        {
            get => Distributions.ClientDistributions[App.Settings.Prop.DistributorType];
            set
            {
                DistributorType distributor = Distributions.GetDistributionFromName(value);

                Distributions.Set(distributor);
                SetRobloxDomainError("");
                OnPropertyChanged(nameof(RobloxDomain));
            }
        }

        public string RobloxDomain
        {
            get => App.Settings.Prop.RobloxDomain;
            set
            {
                value = value.Trim();

                if (value.Equals("libstanpreg.so", StringComparison.OrdinalIgnoreCase))
                    Frontend.ShowMessageBox("libstanpreg.so is real.", MessageBoxImage.Hand);

                if (ValidateDomain(value))
                {
                    App.Settings.Prop.RobloxDomain = value;
                    SetRobloxDomainError("");
                }
                else
                {
                    SetRobloxDomainError(Strings.Menu_Channel_RobloxDomain_InvalidDomain);
                }
            }
        }

        public string RobloxDomainError { get; private set; } = "";

        private void SetRobloxDomainError(string error)
        {
            RobloxDomainError = error;
            OnPropertyChanged(nameof(RobloxDomainError));
        }

        public IReadOnlyDictionary<string, ChannelChangeMode> ChannelChangeModes => new Dictionary<string, ChannelChangeMode>
        {
            { Strings.Menu_Channel_ChangeAction_Automatic, ChannelChangeMode.Automatic },
            { Strings.Menu_Channel_ChangeAction_Prompt, ChannelChangeMode.Prompt },
            { Strings.Menu_Channel_ChangeAction_Ignore, ChannelChangeMode.Ignore },
        };

        public string SelectedChannelChangeMode
        {
            get => ChannelChangeModes.FirstOrDefault(x => x.Value == App.Settings.Prop.ChannelChangeMode).Key;
            set => App.Settings.Prop.ChannelChangeMode = ChannelChangeModes[value];
        }

        public bool ForceRobloxReinstallation
        {
            get => App.State.Prop.ForceReinstall || IsRobloxInstallationMissing;
            set => App.State.Prop.ForceReinstall = value;
        }
    }
}
