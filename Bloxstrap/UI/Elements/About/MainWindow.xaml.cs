using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Bloxstrap.UI.Utility;
using Wpf.Ui.Controls;
using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

namespace Bloxstrap.UI.Elements.About
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        public MainWindow()
        {
            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing about window");

            RootNavigation.Navigated += (_, _) => MoveSelection();
        }

        // the sidebar's highlight, placed the same way as in the settings window
        private void MoveSelection()
        {
            if (RootNavigation.Template.FindName("PART_Selection", RootNavigation) is not Border { Parent: Grid list } selection)
                return;

            var item = RootNavigation.Items.OfType<NavigationItem>().FirstOrDefault(x => x.IsActive);

            if (item is null)
                return;

            double top = item.TranslatePoint(new Point(), list).Y;

            if (selection.RenderTransform is TranslateTransform transform)
                transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(top, Motion.Normal) { EasingFunction = new CubicEase() });
            else
                selection.RenderTransform = new TranslateTransform(0, top); // the first time it just appears

            selection.Opacity = 1;
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods
    }
}
