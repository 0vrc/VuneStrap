namespace Bloxstrap.Integrations.Shaders
{
    /// <summary>
    /// Shows Roblox with the effects, in a window of its own on top of the game. Nothing in Roblox is changed.
    /// </summary>
    internal sealed class ShaderOverlay
    {
        /// <summary>Capturing one window needs Windows 10 version 1903.</summary>
        public static bool IsSupported => Environment.OSVersion.Version.Build >= 18362;
    }
}
