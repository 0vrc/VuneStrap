using System.Windows;
using System.Windows.Controls;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>
    /// A titled, rounded list of settings. Put OptionControl, CardExpander or CardAction elements in it, and anything else in a ContentControl with the RowContent style.
    /// </summary>
    public class SettingsGroup : HeaderedItemsControl
    {
        public static readonly DependencyProperty DescriptionProperty =
            DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingsGroup));

        public string Description
        {
            get { return (string)GetValue(DescriptionProperty); }
            set { SetValue(DescriptionProperty, value); }
        }
    }
}
