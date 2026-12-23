using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

using Wpf.Ui.Controls;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Shared animation lengths. They're all zero when animations are switched off in Windows' accessibility settings.
    /// </summary>
    public static class Motion
    {
        public static readonly Duration Fast = Length(120);

        public static readonly Duration Normal = Length(180);

        /// <summary>
        /// Slides the highlight behind the current sidebar item. A page without an item of its own uses <paramref name="fallback"/>.
        /// </summary>
        public static void MoveSelection(NavigationFluent navigation, NavigationItem? fallback = null)
        {
            if (navigation.Template.FindName("PART_Selection", navigation) is not Border { Parent: Grid list } selection)
                return;

            var item = navigation.Items.OfType<NavigationItem>().FirstOrDefault(x => x.IsActive && x.IsVisible) ?? fallback;

            if (item is null)
                return;

            double top = item.TranslatePoint(new Point(), list).Y;

            if (selection.RenderTransform is TranslateTransform transform)
                transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(top, Normal) { EasingFunction = new CubicEase() });
            else
                selection.RenderTransform = new TranslateTransform(0, top); // the first time it just appears

            selection.Opacity = 1;
        }

        private static Duration Length(int milliseconds) => TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0);
    }
}
