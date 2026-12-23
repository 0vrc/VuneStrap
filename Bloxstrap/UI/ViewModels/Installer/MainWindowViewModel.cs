using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace Bloxstrap.UI.ViewModels.Installer
{
    public record InstallerStep(int Number, string Title, bool IsCurrent, bool IsDone);

    public class MainWindowViewModel : NotifyPropertyChangedViewModel
    {
        public List<InstallerStep> Steps { get; private set; } = new();

        public string PageTitle { get; private set; } = "";

        /// <summary>False while settings are being imported</summary>
        public bool IsIdle { get; private set; } = true;

        public string NextButtonText { get; private set; } = Strings.Common_Navigation_Next;

        public bool BackButtonEnabled { get; private set; } = false;

        public bool NextButtonEnabled { get; private set; } = true;

        public int ButtonWidth { get; } = Locale.CurrentCulture.Name.StartsWith("bg") ? 112 : 96;

        public ICommand BackPageCommand => new RelayCommand(BackPage);
        
        public ICommand NextPageCommand => new RelayCommand(NextPage);
        
        public ICommand CloseWindowCommand => new RelayCommand(CloseWindow);

        public event EventHandler<string>? PageRequest;

        public event EventHandler? CloseWindowRequest;

        public void SetButtonEnabled(string type, bool state)
        {
            if (type == "next")
            {
                NextButtonEnabled = state;
                OnPropertyChanged(nameof(NextButtonEnabled));
            }
            else if (type == "back")
            {
                BackButtonEnabled = state;
                OnPropertyChanged(nameof(BackButtonEnabled));
            }
        }

        public void SetStep(List<Type> pages, Type current)
        {
            int index = pages.IndexOf(current);

            Steps = pages.Select((page, i) => new InstallerStep(i + 1, TitleOf(page), i == index, i < index)).ToList();
            PageTitle = TitleOf(current);

            OnPropertyChanged(nameof(Steps));
            OnPropertyChanged(nameof(PageTitle));
        }

        private static string TitleOf(Type page) => page.Name switch
        {
            "WelcomePage" => Strings.Installer_Welcome_Title,
            "InstallPage" => Strings.Installer_Install_Title,
            "ImportPage" => Strings.Installer_Import_Title,
            _ => Strings.Installer_Completion_Title
        };

        public void SetIdle(bool idle)
        {
            IsIdle = idle;
            OnPropertyChanged(nameof(IsIdle));
        }

        public void SetNextButtonText(string text)
        {
            NextButtonText = text;
            OnPropertyChanged(nameof(NextButtonText));
        }

        private void BackPage() => PageRequest?.Invoke(this, "back");

        private void NextPage() => PageRequest?.Invoke(this, "next");

        private void CloseWindow() => CloseWindowRequest?.Invoke(this, new EventArgs());
    }
}
