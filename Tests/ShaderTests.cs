using Bloxstrap.Enums;
using Bloxstrap.Integrations.Shaders;
using Bloxstrap.Models;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>Draws small pictures with the real shader. Without a graphics card, Windows draws them on the processor.</summary>
    public class ShaderTests
    {
        private const int Size = 64;

        private record struct Pixel(int Red, int Green, int Blue)
        {
            public int Brightness => Red + Green + Blue;
        }

        private static byte[] Paint(Func<int, int, Pixel> colour, int size = Size)
        {
            var pixels = new byte[size * size * 4];

            for (int i = 0; i < size * size; i++)
            {
                var (red, green, blue) = colour(i % size, i / size);
                (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = ((byte)blue, (byte)green, (byte)red, 255);
            }

            return pixels;
        }

        private static Pixel At(byte[] pixels, int x, int y) => new(pixels[(y * Size + x) * 4 + 2], pixels[(y * Size + x) * 4 + 1], pixels[(y * Size + x) * 4]);

        private static byte[] Render(byte[] pixels, ShaderEffects effects)
        {
            using var renderer = new ShaderRenderer();
            return renderer.Render(pixels, Size, Size, effects);
        }

        private static Pixel RenderColour(Pixel colour, ShaderEffects effects) => At(Render(Paint((_, _) => colour), effects), Size / 2, Size / 2);

        [Fact]
        public void Without_effects_the_picture_stays_exactly_the_same()
        {
            var random = new Random(1);
            byte[] pixels = Paint((_, _) => new(random.Next(256), random.Next(256), random.Next(256)));

            Assert.Equal(pixels, Render(pixels, new()));
        }

        [Fact]
        public void Sharpness_makes_edges_clearer_without_a_rim_and_leaves_plain_areas_alone()
        {
            // dark, a soft step, bright
            byte[] pixels = Paint((x, _) => x < 32 ? new(80, 80, 80) : x == 32 ? new(110, 110, 110) : new(160, 160, 160));
            byte[] sharp = Render(pixels, new() { Sharpness = 100 });

            Assert.Equal(new(80, 80, 80), At(sharp, 10, 32));
            Assert.Equal(new(160, 160, 160), At(sharp, 50, 32));
            Assert.InRange(At(sharp, 31, 32).Red, 74, 79);
            Assert.InRange(At(sharp, 33, 32).Red, 161, 168);
            Assert.InRange(At(sharp, 32, 32).Red, 90, 109);
        }

        [Fact]
        public void Vibrance_strengthens_pale_colours_more_than_strong_ones_and_grey_stays_grey()
        {
            static int Strength(Pixel x) => Math.Max(x.Red, Math.Max(x.Green, x.Blue)) - Math.Min(x.Red, Math.Min(x.Green, x.Blue));

            Pixel pale = new(120, 100, 90), strong = new(200, 60, 40), grey = new(128, 128, 128);
            var vibrance = new ShaderEffects { Vibrance = 60 };

            double paleGain = (double)Strength(RenderColour(pale, vibrance)) / Strength(pale), strongGain = (double)Strength(RenderColour(strong, vibrance)) / Strength(strong);
            Assert.InRange(paleGain, 1.4, 1.65);
            Assert.InRange(strongGain, 1.05, paleGain - 0.2);
            Assert.Equal(grey, RenderColour(grey, vibrance));
        }

        [Fact]
        public void Contrast_darkens_shadows_and_brightens_highlights_but_keeps_black_and_white()
        {
            var contrast = new ShaderEffects { Contrast = 100 };

            Assert.InRange(RenderColour(new(60, 60, 60), contrast).Red, 30, 50);
            Assert.InRange(RenderColour(new(195, 195, 195), contrast).Red, 205, 225);
            Assert.Equal(new(0, 0, 0), RenderColour(new(0, 0, 0), contrast));
            Assert.Equal(new(255, 255, 255), RenderColour(new(255, 255, 255), contrast));
        }

        [Fact]
        public void Warmth_moves_grey_towards_orange_or_blue()
        {
            var warm = RenderColour(new(128, 128, 128), new() { Warmth = 60 });
            Assert.True(warm.Red > warm.Green && warm.Green > warm.Blue, warm.ToString());

            var cold = RenderColour(new(128, 128, 128), new() { Warmth = -60 });
            Assert.True(cold.Blue > cold.Green && cold.Green > cold.Red, cold.ToString());
        }

        [Fact]
        public void Bloom_lets_only_bright_spots_glow_into_the_dark()
        {
            static byte[] Lamp(int brightness) => Paint((x, y) => x is >= 24 and < 40 && y is >= 24 and < 40 ? new(brightness, brightness, brightness) : new(20, 20, 20));
            var bloom = new ShaderEffects { Bloom = 100 };

            Assert.InRange(At(Render(Lamp(255), bloom), 44, 32).Red, 40, 200);
            Assert.True(At(Render(Lamp(255), bloom), 44, 32).Red > At(Render(Lamp(255), bloom), 60, 32).Red);
            Assert.Equal(20, At(Render(Lamp(120), bloom), 44, 32).Red);
        }

        [Fact]
        public void Vignette_darkens_the_corners_and_not_the_middle()
        {
            byte[] pixels = Render(Paint((_, _) => new(200, 200, 200)), new() { Vignette = 100 });

            Assert.InRange(At(pixels, 32, 32).Red, 199, 201);
            foreach (var (x, y) in new[] { (0, 0), (63, 0), (0, 63), (63, 63) })
                Assert.InRange(At(pixels, x, y).Red, 40, 80);
        }

        [Fact]
        public void Values_from_an_edited_settings_file_stop_at_the_limits()
        {
            byte[] pixels = Paint((x, y) => new(x * 4, y * 4, 128));

            Assert.Equal(
                Render(pixels, new() { Sharpness = 100, Vibrance = 100, Contrast = 100, Warmth = -100, Bloom = 100, Vignette = 100 }),
                Render(pixels, new() { Sharpness = 9999, Vibrance = 101, Contrast = int.MaxValue, Warmth = int.MinValue, Bloom = 500, Vignette = 200 }));
            Assert.Equal(pixels, Render(pixels, new() { Sharpness = -5, Vibrance = -1, Contrast = -100, Bloom = -1, Vignette = -1 }));
        }

        [Fact]
        public void Every_preset_changes_the_picture_in_its_own_way()
        {
            byte[] pixels = Paint((x, y) => new(x * 4, 255 - y * 4, 60 + (x ^ y)));
            var results = Enum.GetValues<ShaderPreset>().Select(x => Convert.ToHexString(Render(pixels, ShaderEffects.Presets[x]))).Append(Convert.ToHexString(pixels)).ToList();

            Assert.Equal(results.Count, results.Distinct().Count());
        }

        [Fact]
        public void The_size_of_the_picture_can_change_and_has_to_match()
        {
            using var renderer = new ShaderRenderer();

            foreach (int size in new[] { 64, 1, 7, 300 })
                Assert.Equal(size * size * 4, renderer.Render(Paint((_, _) => new(200, 100, 50), size), size, size, ShaderEffects.Presets[ShaderPreset.Cinematic]).Length);

            Assert.Throws<ArgumentException>(() => renderer.Render(new byte[10], 64, 64, new()));
        }
    }
}
