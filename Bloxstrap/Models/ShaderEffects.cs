namespace Bloxstrap.Models
{
    /// <summary>
    /// How strong each effect is, in percent. With everything at 0 the picture stays as it is.
    /// </summary>
    public record ShaderEffects
    {
        public static readonly IReadOnlyDictionary<ShaderPreset, ShaderEffects> Presets = new Dictionary<ShaderPreset, ShaderEffects>
        {
            [ShaderPreset.Crisp] = new() { Sharpness = 55, Contrast = 10 },
            [ShaderPreset.Vivid] = new() { Sharpness = 40, Vibrance = 55, Contrast = 25, Bloom = 15 },
            [ShaderPreset.Cinematic] = new() { Sharpness = 25, Vibrance = 15, Contrast = 40, Warmth = 20, Bloom = 40, Vignette = 45 },
            [ShaderPreset.Cozy] = new() { Vibrance = 25, Warmth = 50, Bloom = 50, Vignette = 25 }
        };

        public int Sharpness { get; set; }

        public int Vibrance { get; set; }

        public int Contrast { get; set; }

        /// <summary>From -100, cold, to 100, warm</summary>
        public int Warmth { get; set; }

        public int Bloom { get; set; }

        public int Vignette { get; set; }
    }
}
