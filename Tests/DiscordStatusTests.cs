using System.Text;

using Bloxstrap.Enums;
using Bloxstrap.Extensions;
using Bloxstrap.Integrations;
using DiscordRPC;
using Xunit;

namespace VuneStrap.Tests
{
    public class DiscordStatusTests
    {
        [Fact]
        public void Account_line_names_the_user_the_game_and_its_creator()
        {
            Assert.Equal("@someone Natural Disaster Survival by Stickmasterluke", DiscordRichPresence.GetAccountLine("someone", "Natural Disaster Survival", "Stickmasterluke"));
            Assert.Equal(StatusDisplayType.Details, DiscordRPCStatusDisplay.Account.ToStatusDisplayType());
        }

        [Theory, InlineData("\U0001F30A"), InlineData("x\U0001F30A"), InlineData("\u6D77"), InlineData("a")]
        public void Discord_accepts_a_line_that_was_too_long(string letter)
        {
            string line = DiscordRichPresence.GetAccountLine("someone", String.Concat(Enumerable.Repeat(letter, 100)), "Stickmasterluke");

            Assert.StartsWith("@someone " + letter, line);
            Assert.InRange(Encoding.UTF8.GetByteCount(line), 120, 128);
            Assert.DoesNotContain("\uFFFD", Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(line)));
            Assert.Equal(line, new RichPresence { Details = line }.Details);
        }
    }
}
