using System.Windows;

using Bloxstrap.Enums.FlagPresets;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class HomeViewModel : NotifyPropertyChangedViewModel
    {
        public string InstallState => String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid) ? Strings.Menu_Home_NotInstalled : Strings.Menu_Home_Installed;

        public Visibility StudioVisibility => App.IsStudioVisible ? Visibility.Visible : Visibility.Collapsed;

        public string ActiveLine
        {
            get
            {
                var parts = new List<string>();

                if (App.Settings.Prop.UseFastFlagManager)
                    parts.Add(Signature is string preset ? String.Format(Strings.Menu_Home_FpsPreset, preset) : Strings.Menu_Home_OwnFlags);

                if (App.Settings.Prop.UseShaders)
                    parts.Add(ShaderName is string shader ? String.Format(Strings.Menu_Home_ShaderLine, shader) : Strings.Menu_Home_OwnShaders);

                if (App.Settings.Prop.StartFleasion)
                    parts.Add("Fleasion");

                return parts.Count > 0 ? String.Join(" \u00B7 ", parts) : Strings.Menu_Home_Default;
            }
        }

        public string FastFlagsState => !App.Settings.Prop.UseFastFlagManager ? Strings.Menu_Home_Off
            : Signature is string preset ? String.Format(Strings.Menu_Home_Preset, preset)
            : Strings.Menu_Home_OwnFlags;

        public string ShadersState => !App.Settings.Prop.UseShaders ? Strings.Menu_Home_Off : ShaderName ?? Strings.Menu_Home_OwnLook;

        public string DiscordState => App.Settings.Prop.EnableActivityTracking && App.Settings.Prop.UseDiscordRichPresence ? Strings.Menu_Home_On : Strings.Menu_Home_Off;

        public string FleasionState => App.Settings.Prop.StartFleasion ? Strings.Menu_Home_StartsWithRoblox : Strings.Menu_Home_Off;

        /// <summary>For when the page is shown again, after the settings changed on other pages</summary>
        public void Refresh() => OnPropertyChanged(String.Empty);

        private static string? Signature => App.FastFlags.GetSignature() switch
        {
            SignaturePreset.Quality => Strings.Enums_FlagPresets_SignaturePreset_Quality,
            SignaturePreset.Balanced => Strings.Enums_FlagPresets_SignaturePreset_Balanced,
            SignaturePreset.Performance => Strings.Enums_FlagPresets_SignaturePreset_Performance,
            _ => null
        };

        private static string? ShaderName => ShaderEffects.Presets.FirstOrDefault(x => x.Value == App.Settings.Prop.Shaders) is { Value: not null } match
            ? Strings.ResourceManager.GetStringSafe($"Menu.Shaders.Preset.{match.Key}")
            : null;
    }
}
