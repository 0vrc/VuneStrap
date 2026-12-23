using System.Windows.Controls;
using System.ComponentModel;
using System.Windows;

using Wpf.Ui.Animations;

using Bloxstrap.UI.ViewModels.Installer;
using Bloxstrap.UI.ViewModels.Settings;

using MainWindowViewModel = Bloxstrap.UI.ViewModels.Installer.MainWindowViewModel;
using Bloxstrap.UI.Elements.Installer.Pages;
using Bloxstrap.UI.Elements.Base;
using Bloxstrap.Resources;

namespace Bloxstrap.UI.Elements.Installer
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    /// 
    /// The logic behind this wizard-like interface is full of gross hacks, but there's no easy way to do this and I've tried to 
    /// make it as nice and MVVM-"""conformant""" as can possibly be ¯\_(ツ)_/¯
    /// 
    /// Page ViewModels can request changing of navigation button states through the following call flow:
    /// - Page ViewModel holds event for requesting button state change
    /// - Page CodeBehind subscribes to event on page creation
    /// - Page ViewModel invokes event when ready
    /// - Page CodeBehind receives it, gets MainWindow, and directly calls MainWindow.SetButtonEnabled()
    /// - MainWindow.SetButtonEnabled() directly calls MainWindowViewModel.SetButtonEnabled() which does the thing a voila
    /// 
    /// Page ViewModels can also be notified of when the next page button has been pressed and stop progression if needed through a callback
    /// - MainWindow has a single-set Func<bool> property named NextPageCallback which is reset on every page load
    /// - This callback is called when the next page button is pressed
    /// - Page CodeBehind gets MainWindow and sets the callback to its own local function on page load
    /// - CodeBehind's local function then directly calls its ViewModel to do whatever it needs to do

    public partial class MainWindow : WpfUiWindow
    {
        internal readonly MainWindowViewModel _viewModel = new();

        private Type _currentPage = typeof(WelcomePage);

        private readonly List<Type> _pages = new() { typeof(WelcomePage), typeof(InstallPage), typeof(CompletionPage) };

        // going back shows the page as it was left
        private readonly Dictionary<Type, FrameworkElement> _instances = new();

        private DateTimeOffset _lastNavigation = DateTimeOffset.Now;

        public Func<bool>? NextPageCallback;

        public NextAction CloseAction = NextAction.Terminate;

        /// <summary>Whether the install happened. Closing after that cancels nothing.</summary>
        public bool Finished { get; private set; }

        public MainWindow()
        {
            _viewModel.CloseWindowRequest += (_, _) => CloseWindow();

            _viewModel.PageRequest += (_, type) =>
            {
                // debounce
                if (DateTimeOffset.Now.Subtract(_lastNavigation).TotalMilliseconds < 500)
                    return;

                if (type == "next")
                    NextPage();
                else if (type == "back")
                    BackPage();

                _lastNavigation = DateTimeOffset.Now;
            };

            // there's only an import step when there is something to import
            if (ImportViewModel.FindSources().Count > 0)
                _pages.Insert(2, typeof(ImportPage));

            DataContext = _viewModel;
            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing installer window");

            // Alt+Left and Backspace must not walk back to an earlier page
            RootFrame.Navigated += (_, _) =>
            {
                while (RootFrame.CanGoBack)
                    RootFrame.RemoveBackEntry();
            };

            Navigate(typeof(WelcomePage));

            Closing += new CancelEventHandler(MainWindow_Closing);
        }

        void NextPage()
        {
            if (NextPageCallback is not null && !NextPageCallback())
                return;

            if (_currentPage == _pages.Last())
                return;

            if (_currentPage == typeof(InstallPage))
                Finished = true;

            var page = _pages[_pages.IndexOf(_currentPage) + 1];

            SetButtonEnabled("next", page != _pages.Last());
            SetButtonEnabled("back", !Finished);
            Navigate(page);
        }

        void BackPage()
        {
            if (Finished || _currentPage == _pages.First())
                return;

            var page = _pages[_pages.IndexOf(_currentPage) - 1];

            SetButtonEnabled("next", true);
            SetButtonEnabled("back", page != _pages.First());
            Navigate(page);
        }

        void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            // an import can't be interrupted
            if (!_viewModel.IsIdle)
            {
                e.Cancel = true;
                return;
            }

            if (Finished)
                return;

            var result = Frontend.ShowMessageBox(Strings.Installer_ShouldCancel, MessageBoxImage.Warning, MessageBoxButton.YesNo);

            if (result != MessageBoxResult.Yes)
                e.Cancel = true;
        }

        public void SetNextButtonText(string text) => _viewModel.SetNextButtonText(text);

        public void SetButtonEnabled(string type, bool state) => _viewModel.SetButtonEnabled(type, state);

        public Frame GetFrame() => RootFrame;

        public void Navigate(Type pageType)
        {
            _currentPage = pageType;
            NextPageCallback = null;

            if (!_instances.TryGetValue(pageType, out var page))
                _instances[pageType] = page = (FrameworkElement)Activator.CreateInstance(pageType)!;

            _viewModel.SetStep(_pages, pageType);
            RootFrame.Navigate(page);
            Transitions.ApplyTransition(page, TransitionType.FadeIn, PageTransition);
        }

        public void CloseWindow() => Close();
    }
}
