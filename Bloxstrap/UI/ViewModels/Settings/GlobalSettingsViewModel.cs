using System.Globalization;

using Bloxstrap.Enums.GBSPresets;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class GlobalSettingsViewModel : NotifyPropertyChangedViewModel
    {
        public bool ReadOnly
        {
            get => App.GlobalSettings.GetReadOnly();
            set
            {
                App.GlobalSettings.SetReadOnly(value);
                OnPropertyChanged(nameof(ReadOnly)); // switches back if Windows refused
            }
        }

        // text boxes: a value that doesn't parse is not saved, and the change notification puts the last good one back
        public string FramerateCap
        {
            get
            {
                // -1 is default framerate cap set by `DFIntTaskSchedulerTargetFps`
                if (int.TryParse(App.GlobalSettings.GetPreset("Rendering.FramerateCap"), out int framerate) && framerate >= 1)
                    return framerate.ToString();

                return "60";
            }
            set
            {
                // digits and surrounding spaces only, so no signs or separators
                if (int.TryParse(value, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int framerate))
                {
                    // setting the framerate cap to 0 will break roblox's renderer so we want to avoid that
                    App.GlobalSettings.SetPreset("Rendering.FramerateCap", framerate < 1 ? -1 : framerate);
                }

                OnPropertyChanged(nameof(FramerateCap));
            }
        }

        public double UITransparency
        {
            get => double.TryParse(App.GlobalSettings.GetPreset("UI.Transparency"), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 1;
            set
            {
                App.GlobalSettings.SetPreset("UI.Transparency", Math.Round(value, 1).ToString(CultureInfo.InvariantCulture));

                OnPropertyChanged(nameof(UITransparency));
                OnPropertyChanged(nameof(UITransparencyText));
            }
        }

        public string UITransparencyText => UITransparency.ToString("0.0", CultureInfo.CurrentCulture);

        public string GraphicsQuality
        {
            get => App.GlobalSettings.GetPreset("Rendering.SavedQualityLevel")!;
            set
            {
                App.GlobalSettings.SetPreset("Rendering.SavedQualityLevel", value);

                OnPropertyChanged(nameof(GraphicsQuality));
                OnPropertyChanged(nameof(GraphicsQualityText));
            }
        }

        // 0 is automatic, which the slider can't show
        public string GraphicsQualityText => GraphicsQuality == "0" ? Strings.Menu_GBSEditor_GraphicsQuality_Automatic : GraphicsQuality;

        public bool ReducedMotion
        {
            get => App.GlobalSettings.GetPreset("UI.ReducedMotion")?.ToLower() == "true";
            set => App.GlobalSettings.SetPreset("UI.ReducedMotion", value ? "true" : "false");
        }

        public IReadOnlyDictionary<FontSize, string?> FontSizes => GlobalSettingsManager.FontSizes;
        public FontSize SelectedFontSize
        {
            get => FontSizes.FirstOrDefault(x => x.Value == App.GlobalSettings.GetPreset("UI.FontSize")).Key;
            set => App.GlobalSettings.SetPreset("UI.FontSize", FontSizes[value]);
        }

        // the file always uses a dot, the box shows the user's decimal separator and accepts either
        public string MouseSensitivity
        {
            get
            {
                string raw = App.GlobalSettings.GetPreset("User.MouseSensitivity")!;

                return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value.ToString(CultureInfo.CurrentCulture) : raw;
            }
            set
            {
                const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

                if (float.TryParse(value.Replace(',', '.'), style, CultureInfo.InvariantCulture, out float sensitivity) && float.IsFinite(sensitivity) && sensitivity > 0)
                    App.GlobalSettings.SetPreset("User.MouseSensitivity", sensitivity.ToString(CultureInfo.InvariantCulture));

                OnPropertyChanged(nameof(MouseSensitivity));
            }
        }

        public bool VREnabled
        {
            get => App.GlobalSettings.GetPreset("User.VREnabled")?.ToLower() == "true";
            set => App.GlobalSettings.SetPreset("User.VREnabled", value ? "true" : "false");
        }
    }
}
