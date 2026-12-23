using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;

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
            var handler = typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var real = handler.GetValue(App.HttpClient);
            var server = new WrongFile();

            handler.SetValue(App.HttpClient, server);
            App.LaunchSettings.QuietFlag.Active = true; // answers the error dialog

            try
            {
                var task = new EmojiModPresetTask { NewState = EmojiType.Catmoji };
                task.Execute();
                Ui.Settle();

                Assert.Equal(1, server.Requests);
                Assert.False(File.Exists(Path.Combine(Paths.Modifications, @"content\fonts\TwemojiMozilla.ttf")));
                Assert.Equal(EmojiType.Default, task.OriginalState);
            }
            finally
            {
                handler.SetValue(App.HttpClient, real);
                App.LaunchSettings.QuietFlag.Active = false;
                App.PendingSettingTasks.Clear();
            }
        });

        private class WrongFile : HttpMessageHandler
        {
            public int Requests;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2, 3 }) });
            }
        }
    }
}
