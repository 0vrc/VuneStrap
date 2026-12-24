namespace Bloxstrap.Models
{
    internal class WatcherData
    {
        public int ProcessId { get; set; }

        /// <summary>UTC, from just before Roblox was started</summary>
        public DateTime? LaunchedAt { get; set; }

        public string? LogFile { get; set; }

        public List<int>? AutoclosePids { get; set; }

        public long Handle { get; set; }

        public PrivateServerData? PrivateServer { get; set; }
    }
}
