namespace Bloxstrap.Enums
{
    public enum CursorType
    {
        [EnumSort(Order = 1)]
        [EnumName(FromTranslation = "Common.Default")]
        Default,

        [EnumSort(Order = 4)]
        From2006,

        [EnumSort(Order = 3)]
        From2013,

        // shortcut: a copy of the files in Roblox 0.751, replace it when Roblox draws a new cursor
        [EnumSort(Order = 2)]
        From2021
    }
}
