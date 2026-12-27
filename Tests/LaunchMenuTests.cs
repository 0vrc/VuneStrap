using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Dialogs;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>The window that opens when someone starts VuneStrap itself</summary>
    public class LaunchMenuTests
    {
        private static string Name(object element) => UIElementAutomationPeer.CreatePeerForElement((UIElement)element).GetName();

        [Fact]
        public void Each_button_does_its_job_and_closes_the_window() => Ui.Run(() =>
        {
            foreach (var (name, action) in new[]
            {
                (Strings.LaunchMenu_LaunchRoblox, NextAction.LaunchRoblox),
                (Strings.LaunchMenu_ConfigureSettings, NextAction.LaunchSettings),
                (Strings.LaunchMenu_LaunchRobloxStudio, NextAction.LaunchRobloxStudio)
            })
            {
                var window = new LaunchMenuDialog();
                Ui.Show(window, 10);

                Ui.Descendants<ButtonBase>(window).Single(x => x.TemplatedParent is null && Name(x) == name).Command.Execute(null);

                Assert.Equal(action, window.CloseAction);
                Assert.False(window.IsVisible);
            }
        });

        [Fact]
        public void The_keyboard_reaches_everything() => Ui.Run(() =>
        {
            var window = new LaunchMenuDialog();
            Ui.Show(window);
            window.Activate();

            var reached = new List<string>();
            Keyboard.Focus(FocusManager.GetFocusedElement(window)); // so Enter starts Roblox right away

            while (reached.Count < 4)
            {
                reached.Add(Name(Keyboard.FocusedElement));
                ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            }

            Assert.Equal(new[] { Strings.LaunchMenu_LaunchRoblox, Strings.LaunchMenu_ConfigureSettings, Strings.LaunchMenu_LaunchRobloxStudio, Strings.About_Title }, reached);
            Assert.Equal(Strings.LaunchMenu_LaunchRoblox, Name(Keyboard.FocusedElement)); // and round again

            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });

            Assert.False(window.IsVisible);
            Assert.Equal(NextAction.Terminate, window.CloseAction);
        });

        [Fact]
        public void The_text_fits_in_every_language() => Ui.Run(() =>
        {
            var culture = Thread.CurrentThread.CurrentUICulture;
            var cut = new List<string>();

            try
            {
                foreach (string language in Locale.SupportedLocales.Keys.Where(x => x != "nil"))
                {
                    Locale.Set(language);

                    var window = new LaunchMenuDialog();
                    Ui.Show(window, 10);
                    Ui.Save((FrameworkElement)window.Content, $"LaunchMenu-{language}");

                    cut.AddRange(Ui.Descendants<TextBlock>(window).Where(x => x.IsVisible && IsCut(x)).Select(x => $"{language}: {x.Text}"));
                    window.Hide();
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentUICulture = culture;
                Locale.Set("nil");
            }

            Assert.Equal("", string.Join("\n", cut));

            static bool IsCut(TextBlock text)
            {
                double Width(string part)
                {
                    var line = new TextBlock { Text = part, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                    line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    return line.DesiredSize.Width;
                }

                // text that wraps only has to have room for each of its words
                return (text.TextWrapping == TextWrapping.NoWrap ? Width(text.Text) : text.Text.Split(' ').Max(Width)) > text.ActualWidth + 1;
            }
        });
    }
}
