using System.IO;
using Bloxstrap.Integrations;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>Made-up processes and log files: nothing here looks for the real Fleasion or Roblox.</summary>
    public class FleasionTests
    {
        private static readonly DateTime Launch = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData("Fleasion", true)]
        [InlineData("Fleasion-v2.5.0", true)]
        [InlineData("fleasion", true)] // from source
        [InlineData("VuneStrap", false)]
        [InlineData("RobloxPlayerBeta", false)]
        public void Fleasion_is_recognised_by_name(string process, bool expected) => Assert.Equal(expected, Fleasion.IsFleasion(process));

        [Fact]
        public void The_restarted_Roblox_is_followed()
        {
            Fleasion.RunningRoblox[] running = { new(100, Launch.AddSeconds(1)), new(200, Launch.AddSeconds(4)), new(300, Launch.AddSeconds(7)) };

            Assert.Equal(300, Fleasion.PickRoblox(running, 100, Launch)?.Id);
        }

        [Fact]
        public void Other_Roblox_windows_are_not_followed()
        {
            Fleasion.RunningRoblox[] running = { new(50, Launch.AddMinutes(-5)), new(100, Launch.AddSeconds(1)) };

            Assert.Null(Fleasion.PickRoblox(running, 100, Launch)); // one from before the launch, and the one that is closing
        }

        [Fact]
        public void Only_the_new_log_is_used()
        {
            string logs = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName())).FullName;
            DateTime restart = Launch.AddSeconds(4);

            void Create(string name, DateTime created)
            {
                string path = Path.Combine(logs, name);
                File.WriteAllText(path, "");
                File.SetCreationTimeUtc(path, created);
            }

            Create("0.700_Player_OLD_last.log", restart.AddSeconds(-1));
            Create("0.700_CrashHandler_Player_last.log", restart.AddSeconds(1));
            Create("0.700_Studio_last.log", restart.AddSeconds(1));
            Assert.Null(Fleasion.FindLog(logs, restart));

            Create("0.700_Player_NEW_last.log", restart.AddSeconds(1));
            Assert.Equal("0.700_Player_NEW_last.log", Path.GetFileName(Fleasion.FindLog(logs, restart)));
        }
    }
}
