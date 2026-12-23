using System.IO;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models.SettingTasks;
using Xunit;

namespace VuneStrap.Tests
{
    public class EmojiFontTests
    {
        [Fact]
        public void A_download_that_is_not_the_expected_font_is_never_installed() => Ui.Run(() =>
        {
            App.LaunchSettings.QuietFlag.Active = true; // answers the error dialog

            try
            {
                var task = new EmojiModPresetTask { NewState = EmojiType.Catmoji };
                task.Execute();
                Ui.Settle();

                Assert.Single(Ui.Requests); // answered with something that isn't a font
                Assert.False(File.Exists(Path.Combine(Paths.Modifications, @"content\fonts\TwemojiMozilla.ttf")));
                Assert.Equal(EmojiType.Default, task.OriginalState);
            }
            finally
            {
                App.LaunchSettings.QuietFlag.Active = false;
                App.PendingSettingTasks.Clear();
            }
        });
    }
}
