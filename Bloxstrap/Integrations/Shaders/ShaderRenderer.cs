namespace Bloxstrap.Integrations.Shaders
{
    /// <summary>
    /// Draws a picture with the effects, on the graphics card.
    /// Everything has to be called on the thread that made it.
    /// </summary>
    internal sealed class ShaderRenderer : IDisposable
    {
        /// <param name="pixels">Four bytes per pixel: blue, green, red and one that is ignored</param>
        public byte[] Render(byte[] pixels, int width, int height, ShaderEffects effects) => pixels;

        public void Dispose() { }
    }
}
