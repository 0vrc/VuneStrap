using System.Windows;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Shared animation lengths. They're all zero when animations are switched off in Windows' accessibility settings.
    /// </summary>
    public static class Motion
    {
        public static readonly Duration Fast = Length(120);

        public static readonly Duration Normal = Length(180);

        private static Duration Length(int milliseconds) => TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0);
    }
}
