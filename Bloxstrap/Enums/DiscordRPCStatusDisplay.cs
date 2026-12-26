using DiscordRPC;

namespace Bloxstrap.Enums
{
    public enum DiscordRPCStatusDisplay
    {
        [EnumName(FromTranslation = "Enums.DiscordRPCStatusDisplay.Name")]
        Name = StatusDisplayType.Name,

        [EnumName(FromTranslation = "Enums.DiscordRPCStatusDisplay.Details")]
        Details = StatusDisplayType.Details,

        [EnumName(FromTranslation = "Enums.DiscordRPCStatusDisplay.Account")]
        Account = 3, // Discord has no such type, it gets Details with a longer text
    }
}