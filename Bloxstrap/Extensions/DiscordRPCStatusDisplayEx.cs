using System.Reflection;
using DiscordRPC;

namespace Bloxstrap.Extensions
{
    public static class DiscordRPCStatusDisplayEx
    {
        public static IReadOnlyList<DiscordRPCStatusDisplay> Selections => new DiscordRPCStatusDisplay[]
        {
            DiscordRPCStatusDisplay.Name,
            DiscordRPCStatusDisplay.Details,
            DiscordRPCStatusDisplay.Account,
        };

        public static StatusDisplayType ToStatusDisplayType(this DiscordRPCStatusDisplay statusDisplay)
        {
            return statusDisplay == DiscordRPCStatusDisplay.Account ? StatusDisplayType.Details : (StatusDisplayType)statusDisplay;
        }
    }
}
