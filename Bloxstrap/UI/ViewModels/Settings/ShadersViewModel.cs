using Bloxstrap.Integrations.Shaders;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class ShadersViewModel : NotifyPropertyChangedViewModel
    {
        // null only in a settings file that someone edited by hand
        public ShaderEffects Effects => App.Settings.Prop.Shaders ??= ShaderEffects.Presets[ShaderPreset.Vivid] with { };

        public bool UseShaders
        {
            get => App.Settings.Prop.UseShaders;
            set => App.Settings.Prop.UseShaders = value;
        }

        public bool IsSupported => ShaderOverlay.IsSupported;

        public bool IsUnsupported => !IsSupported;

        public bool DrawsFrame => IsSupported && Environment.OSVersion.Version.Build < 22000;

        public int Sharpness
        {
            get => Effects.Sharpness;
            set { Effects.Sharpness = value; OnPropertyChanged(nameof(Sharpness)); }
        }

        public int Vibrance
        {
            get => Effects.Vibrance;
            set { Effects.Vibrance = value; OnPropertyChanged(nameof(Vibrance)); }
        }

        public int Contrast
        {
            get => Effects.Contrast;
            set { Effects.Contrast = value; OnPropertyChanged(nameof(Contrast)); }
        }

        public int Warmth
        {
            get => Effects.Warmth;
            set { Effects.Warmth = value; OnPropertyChanged(nameof(Warmth)); }
        }

        public int Bloom
        {
            get => Effects.Bloom;
            set { Effects.Bloom = value; OnPropertyChanged(nameof(Bloom)); }
        }

        public int Vignette
        {
            get => Effects.Vignette;
            set { Effects.Vignette = value; OnPropertyChanged(nameof(Vignette)); }
        }

        public void Apply(ShaderPreset preset)
        {
            App.Settings.Prop.Shaders = ShaderEffects.Presets[preset] with { };
            OnPropertyChanged(""); // every value
        }
    }
}
