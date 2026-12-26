using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Common;
using Wpf.Ui.Controls;

using Bloxstrap.UI.ViewModels.Settings;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Utility;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow, IPageService
    {
        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        private readonly Dictionary<Type, FrameworkElement> _pages = new();

        private readonly List<SearchBarItem> _searchIndex = new();

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) => SettingsSavedSnackbar.Show();
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;

            InitializeComponent();

            AboutVersion.Text = String.Format(Strings.Menu_About_Version, App.Version);

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            gbs.IsEnabled = viewModel.GBSEnabled; // binding doesnt work as expected so we are setting it in here instead

            LoadState();

            App.RemoteData.Subscribe((object? sender, EventArgs e) => {
                RemoteDataBase Data = App.RemoteData.Prop;

                AlertBar.Visibility = Data.AlertEnabled ? Visibility.Visible : Visibility.Collapsed;
                AlertBar.Message = Data.AlertContent;
                AlertBar.Severity = Data.AlertSeverity;

                if (Data.KillFlags)
                    fastflags.PageType = typeof(FastFlagsDisabled);
            });

            SetPageService(this);

            // Fleasion may have been installed while another window was in front
            Activated += (_, _) => ((RootFrame.Content as FrameworkElement)?.DataContext as IntegrationsViewModel)?.FindFleasion();

            RootNavigation.Navigated += (_, _) =>
            {
                App.State.Prop.LastPage = RootNavigation.Current?.PageType.FullName!;
                Motion.MoveSelection(RootNavigation, fastflags); // the flag editor belongs to FastFlags
            };

            // the navigation only knows its items once it has loaded
            RootNavigation.Loaded += (_, _) =>
            {
                string? lastPageName = App.State.Prop.LastPage;
                Type? lastPage = lastPageName is null ? null : Type.GetType(lastPageName);
                var items = RootNavigation.Items.OfType<NavigationItem>().Where(x => x.IsEnabled);

                Navigate(items.Any(x => x.PageType == lastPage) ? lastPage! : typeof(BehaviourPage));

                BuildSearchIndex();
            };
        }

        // the title starts where the page's content does (SettingsPage: 860 wide at most, 32 at the sides)
        private void TitleArea_SizeChanged(object sender, SizeChangedEventArgs e) => PageTitle.Margin = new Thickness(Math.Max(32, (e.NewSize.Width - 860) / 2) + 2, 0, 16, 0);

        private bool IsIdle => ((MainWindowViewModel)DataContext).IsIdle;

        private void BuildSearchIndex()
        {
            _searchIndex.Clear();

            // one page at a time, so the window stays responsive
            foreach (var item in RootNavigation.Items.OfType<NavigationItem>().Where(x => x.IsEnabled))
                Dispatcher.InvokeAsync(() => AddToSearchIndex(item), DispatcherPriority.ApplicationIdle);
        }

        /// <summary>
        /// For when the settings were replaced: every other page is rebuilt from the new values.
        /// </summary>
        public void ReloadPages(Type keep)
        {
            foreach (var type in _pages.Keys.Where(x => x != keep).ToList())
                _pages.Remove(type);

            // the journal would bring an old page back
            while (RootFrame.CanGoBack)
                RootFrame.RemoveBackEntry();

            BuildSearchIndex();
            ApplyTheme();
        }

        /// <summary>
        /// Saves, starts a downloaded version that opens the settings again, and closes this one.
        /// </summary>
        public void Restart(string file)
        {
            Save();
            Updater.Start(file, new[] { "-settings" }); // if this throws, the window stays open
            App.LaunchSettings.TestModeFlag.Active = false; // or closing would start Roblox
            Close();
        }

        // nothing may be clicked, saved or navigated while settings are being replaced
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e) => e.Handled = !IsIdle;

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e) => e.Handled = !IsIdle && e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2;

        public void LoadState()
        {
            if (_state.Left > SystemParameters.VirtualScreenWidth)
                _state.Left = 0;

            if (_state.Top > SystemParameters.VirtualScreenHeight)
                _state.Top = 0;

            if (_state.Width > 0)
                this.Width = _state.Width;

            if (_state.Height > 0)
                this.Height = _state.Height;

            if (_state.Left > 0 && _state.Top > 0)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500); // wait for everything to finish loading
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        #region IPageService methods

        public T? GetPage<T>() where T : class => GetPage(typeof(T)) as T;

        // the sidebar and the search share the same pages
        public FrameworkElement? GetPage(Type pageType)
        {
            if (!_pages.TryGetValue(pageType, out var page))
                _pages[pageType] = page = (FrameworkElement)Activator.CreateInstance(pageType)!;

            return page;
        }

        #endregion IPageService methods

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            if (!IsIdle)
            {
                e.Cancel = true;
                return;
            }

            if (App.FastFlags.Changed || App.PendingSettingTasks.Any())
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    e.Cancel = true;
            }

            // unlike Width and Left, these don't change when the window is maximized or minimized
            _state.Width = RestoreBounds.Width;
            _state.Height = RestoreBounds.Height;

            _state.Top = RestoreBounds.Top;
            _state.Left = RestoreBounds.Left;

            App.State.Save();
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active)
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }

        private void AddToSearchIndex(NavigationItem item)
        {
            if (item.IsVisible)
                _searchIndex.Add(new SearchBarItem { DisplayName = (string)item.Content, PageType = item.PageType });

            foreach (var (title, _) in FindRows(GetPage(item.PageType)!))
            {
                if (!String.IsNullOrWhiteSpace(title))
                    _searchIndex.Add(new SearchBarItem { DisplayName = title, PageType = item.PageType });
            }
        }

        // the settings, and the rows that open something
        private static IEnumerable<(string? Title, Control Row)> FindRows(DependencyObject page)
        {
            foreach (var control in FindLogicalChildren<Control>(page))
            {
                if (control is OptionControl option)
                    yield return (option.Header, option);
                else if (control is CardAction)
                    yield return (FindLogicalChildren<TextBlock>(control).FirstOrDefault()?.Text, control);
            }
        }

        private static void Reveal(Control row)
        {
            row.UpdateLayout();
            row.BringIntoView(new Rect(0, -120, row.ActualWidth, row.ActualHeight + 240)); // with some room, not right at the edge

            var flash = row is OptionControl option ? option.Flash : row.Template.FindName("Flash", row) as Border;
            flash?.BeginAnimation(OpacityProperty, new DoubleAnimation(0.22, 0, TimeSpan.FromSeconds(1.4)));
        }

        private static IEnumerable<T> FindLogicalChildren<T>(DependencyObject depObj) where T : DependencyObject
        {
            if (depObj == null)
                yield break;

            foreach (object rawChild in LogicalTreeHelper.GetChildren(depObj))
            {
                if (rawChild is DependencyObject child)
                {
                    if (child is T t)
                    {
                        yield return t;
                    }

                    foreach (T childOfChild in FindLogicalChildren<T>(child))
                    {
                        yield return childOfChild;
                    }
                }
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control)
                return;

            if (e.Key == Key.F)
                SearchBox.Focus();
            else if (e.Key == Key.S)
                Save();
        }

        internal void Save()
        {
            var focused = Keyboard.FocusedElement;

            SaveButton.Focus(); // like a click: text boxes hand over their value when they lose the focus
            SaveButton.Command.Execute(null);
            focused?.Focus();
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string query = SearchBox.Text;

            if (String.IsNullOrWhiteSpace(query))
            {
                SearchBox.ItemsSource = null;
                SearchBox.IsSuggestionListOpen = false;
                return;
            }

            var results = _searchIndex.Select(x => x.DisplayName)
                .Where(x => x.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .Distinct()
                .ToList();

            SearchBox.ItemsSource = results.Any() ? results : new() { String.Format(Strings.Menu_Search_NoResults, query) };
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && SearchBox.ItemsSource?.FirstOrDefault() is string first)
                OpenSearchResult(first);
            else if (e.Key == Key.Escape)
                SearchBox.Clear();
        }

        private void SearchBox_SuggestionChosen(object sender, RoutedEventArgs e) => OpenSearchResult(SearchBox.Text);

        private void OpenSearchResult(string name)
        {
            SearchBox.Clear();

            var result = _searchIndex.FirstOrDefault(x => x.DisplayName == name);

            if (result is null)
                return;

            Navigate(result.PageType);

            // the page has to be on screen before it can scroll
            Dispatcher.InvokeAsync(() =>
            {
                var rows = FindRows(GetPage(result.PageType)!).ToList();
                int index = rows.FindIndex(x => x.Title == name);

                // some rows are hidden until the switch above them is on
                while (index > 0 && rows[index].Row.Visibility == Visibility.Collapsed)
                    index--;

                if (index >= 0)
                    Reveal(rows[index].Row);
            }, DispatcherPriority.Loaded);
        }
    }
}
