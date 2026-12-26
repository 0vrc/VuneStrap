using System.Runtime.InteropServices;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi.Common;

namespace Bloxstrap.Integrations.Shaders
{
    /// <summary>
    /// Draws a picture with the effects from Shaders.hlsl, on the graphics card.
    /// Use it on the thread that made it.
    /// </summary>
    internal sealed unsafe class ShaderRenderer : IDisposable
    {
        private const DXGI_FORMAT Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM;

        private readonly ID3D11DeviceContext _context;

        private readonly ID3D11VertexShader _cover;

        private readonly ID3D11PixelShader _glow, _effects;

        private readonly ID3D11Buffer _values;

        private readonly ID3D11SamplerState _smooth;

        /// <summary>The original, and its bright parts in half the size</summary>
        private Layer? _picture, _light;

        public ID3D11Device Device { get; }

        /// <param name="needsGraphicsCard">False lets Windows draw on the processor when there's no card. That is enough for the tests, but not for a game.</param>
        public ShaderRenderer(bool needsGraphicsCard = false)
        {
            var result = CreateDevice(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, out var device, out _context);

            if (result.Failed && !needsGraphicsCard)
                result = CreateDevice(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_WARP, out device, out _context);

            result.ThrowOnFailure();
            Device = device;

            using var file = Resource.GetStream("Shaders.hlsl");
            byte[] source = new BinaryReader(file).ReadBytes((int)file.Length);

            var code = Compile(source, "Cover", "vs_4_0");
            ID3D11VertexShader_unmanaged* cover;
            Device.CreateVertexShader(code.GetBufferPointer(), code.GetBufferSize(), null!, &cover);
            _cover = Own<ID3D11VertexShader>(cover);

            _glow = CreatePixelShader(source, "Glow");
            _effects = CreatePixelShader(source, "Effects");

            var buffer = new D3D11_BUFFER_DESC { ByteWidth = (uint)sizeof(Values), BindFlags = D3D11_BIND_FLAG.D3D11_BIND_CONSTANT_BUFFER };
            ID3D11Buffer_unmanaged* values;
            Device.CreateBuffer(&buffer, null, &values);
            _values = Own<ID3D11Buffer>(values);

            var sampler = new D3D11_SAMPLER_DESC
            {
                Filter = D3D11_FILTER.D3D11_FILTER_MIN_MAG_MIP_LINEAR,
                AddressU = D3D11_TEXTURE_ADDRESS_MODE.D3D11_TEXTURE_ADDRESS_CLAMP,
                AddressV = D3D11_TEXTURE_ADDRESS_MODE.D3D11_TEXTURE_ADDRESS_CLAMP,
                AddressW = D3D11_TEXTURE_ADDRESS_MODE.D3D11_TEXTURE_ADDRESS_CLAMP,
                MaxLOD = float.MaxValue
            };
            ID3D11SamplerState_unmanaged* smooth;
            Device.CreateSamplerState(&sampler, &smooth);
            _smooth = Own<ID3D11SamplerState>(smooth);
        }

        /// <summary>Returns a picture with the effects. Only the tests need this, because in a game the pictures stay on the graphics card.</summary>
        /// <param name="pixels">Four bytes per pixel: blue, green, red and one that is ignored</param>
        public byte[] Render(byte[] pixels, int width, int height, ShaderEffects effects)
        {
            if (pixels.Length != width * height * 4)
                throw new ArgumentException($"{pixels.Length} bytes are not a picture of {width} x {height}", nameof(pixels));

            var source = CreateTexture(width, height, D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE);
            var result = CreateTexture(width, height, D3D11_BIND_FLAG.D3D11_BIND_RENDER_TARGET);
            var copy = CreateTexture(width, height, 0, usage: D3D11_USAGE.D3D11_USAGE_STAGING);
            var target = CreateTarget(result);

            try
            {
                fixed (byte* data = pixels)
                    _context.UpdateSubresource(source, 0, null, data, (uint)width * 4, 0);

                Draw(source, 0, 0, target, width, height, effects);
                _context.CopyResource(copy, result);

                byte[] output = new byte[pixels.Length];
                D3D11_MAPPED_SUBRESOURCE map;
                _context.Map(copy, 0, D3D11_MAP.D3D11_MAP_READ, 0, &map);

                for (int y = 0; y < height; y++)
                    Marshal.Copy((IntPtr)((byte*)map.pData + y * map.RowPitch), output, y * width * 4, width * 4);

                _context.Unmap(copy, 0);
                return output;
            }
            finally
            {
                Release(target, copy, result, source);
            }
        }

        /// <summary>Draws the part of a picture that starts at a position, with the effects, over a whole target.</summary>
        public void Draw(ID3D11Texture2D source, int x, int y, ID3D11RenderTargetView target, int width, int height, ShaderEffects effects)
        {
            if (_picture is null || _picture.Width != width || _picture.Height != height)
            {
                ReleaseLayers();
                _picture = CreateLayer(width, height, Format, 1);
                _light = CreateLayer(Math.Max(1, width / 2), Math.Max(1, height / 2), DXGI_FORMAT.DXGI_FORMAT_R11G11B10_FLOAT, 0);
            }

            var part = new D3D11_BOX { left = (uint)x, top = (uint)y, right = (uint)(x + width), bottom = (uint)(y + height), back = 1 };
            _context.CopySubresourceRegion(_picture.Texture, 0, 0, 0, 0, source, 0, &part);

            // the numbers can come from a settings file that was edited by hand
            static float Share(int percent, int lowest = 0) => Math.Clamp(percent, lowest, 100) / 100f;

            var values = new Values(1f / width, 1f / height, Share(effects.Sharpness), Share(effects.Vibrance), Share(effects.Contrast), Share(effects.Warmth, -100), Share(effects.Bloom), Share(effects.Vignette));
            _context.UpdateSubresource(_values, 0, null, &values, 0, 0);

            _context.IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY.D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            _context.VSSetShader(_cover, null!, 0);
            _context.PSSetConstantBuffers(0, 1, new[] { _values });
            _context.PSSetSamplers(0, 1, new[] { _smooth });

            if (values.Bloom > 0)
            {
                DrawPass(_light!.Target, _light.Width, _light.Height, _glow, _picture.View);
                _context.GenerateMips(_light.View);
            }

            DrawPass(target, width, height, _effects, _picture.View, _light!.View);
        }

        private void DrawPass(ID3D11RenderTargetView target, int width, int height, ID3D11PixelShader shader, params ID3D11ShaderResourceView[] pictures)
        {
            // Direct3D refuses to draw on a texture that the previous pass still reads
            _context.PSSetShaderResources(0, 2, new ID3D11ShaderResourceView[2]);
            _context.OMSetRenderTargets(1, new[] { target }, null!);

            var area = new D3D11_VIEWPORT { Width = width, Height = height, MaxDepth = 1 };
            _context.RSSetViewports(1, &area);

            _context.PSSetShader(shader, null!, 0);
            _context.PSSetShaderResources(0, (uint)pictures.Length, pictures);
            _context.Draw(3, 0);
        }

        public ID3D11RenderTargetView CreateTarget(ID3D11Texture2D texture)
        {
            ID3D11RenderTargetView_unmanaged* target;
            Device.CreateRenderTargetView(texture, null, &target);
            return Own<ID3D11RenderTargetView>(target);
        }

        /// <param name="levels">0 adds every smaller size down to one pixel</param>
        private Layer CreateLayer(int width, int height, DXGI_FORMAT format, uint levels)
        {
            var texture = CreateTexture(width, height, D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_FLAG.D3D11_BIND_RENDER_TARGET, format, levels);

            ID3D11ShaderResourceView_unmanaged* view;
            Device.CreateShaderResourceView(texture, null, &view);

            return new(texture, Own<ID3D11ShaderResourceView>(view), CreateTarget(texture), width, height);
        }

        private ID3D11Texture2D CreateTexture(int width, int height, D3D11_BIND_FLAG use, DXGI_FORMAT format = Format, uint levels = 1, D3D11_USAGE usage = D3D11_USAGE.D3D11_USAGE_DEFAULT)
        {
            var description = new D3D11_TEXTURE2D_DESC
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = levels,
                ArraySize = 1,
                Format = format,
                SampleDesc = new() { Count = 1 },
                Usage = usage,
                BindFlags = use,
                CPUAccessFlags = usage == D3D11_USAGE.D3D11_USAGE_STAGING ? D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ : 0,
                MiscFlags = levels == 0 ? D3D11_RESOURCE_MISC_FLAG.D3D11_RESOURCE_MISC_GENERATE_MIPS : 0
            };

            ID3D11Texture2D_unmanaged* texture;
            Device.CreateTexture2D(&description, null, &texture);
            return Own<ID3D11Texture2D>(texture);
        }

        private ID3D11PixelShader CreatePixelShader(byte[] source, string function)
        {
            var code = Compile(source, function, "ps_4_0");
            ID3D11PixelShader_unmanaged* shader;
            Device.CreatePixelShader(code.GetBufferPointer(), code.GetBufferSize(), null!, &shader);
            return Own<ID3D11PixelShader>(shader);
        }

        private static ID3DBlob Compile(byte[] source, string function, string version)
        {
            fixed (byte* text = source)
            {
                var result = PInvoke.D3DCompile(text, (nuint)source.Length, "Shaders.hlsl", null, null, function, version, 0, 0, out var code, out var errors);

                if (result.Failed)
                    throw new InvalidOperationException($"Shaders.hlsl doesn't compile: {(errors is null ? result : Marshal.PtrToStringAnsi((IntPtr)errors.GetBufferPointer()))}");

                return code;
            }
        }

        private static HRESULT CreateDevice(D3D_DRIVER_TYPE type, out ID3D11Device device, out ID3D11DeviceContext context) =>
            PInvoke.D3D11CreateDevice(null!, type, default(HMODULE), D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT, null, 0, PInvoke.D3D11_SDK_VERSION, out device, null, out context);

        /// <summary>Wraps a pointer that Direct3D returned. The wrapper takes over its reference.</summary>
        private static T Own<T>(void* pointer) where T : class
        {
            var item = (T)Marshal.GetObjectForIUnknown((IntPtr)pointer);
            Marshal.Release((IntPtr)pointer);
            return item;
        }

        /// <summary>Frees graphics memory right away. The garbage collector doesn't know how much there is of it.</summary>
        internal static void Release(params object?[] items)
        {
            foreach (object? item in items)
            {
                if (item is not null)
                    Marshal.ReleaseComObject(item);
            }
        }

        private void ReleaseLayers()
        {
            foreach (var layer in new[] { _picture, _light })
                Release(layer?.Target, layer?.View, layer?.Texture);

            _picture = _light = null;
        }

        public void Dispose()
        {
            ReleaseLayers();
            Release(_smooth, _values, _effects, _glow, _cover, _context, Device);
        }

        private sealed record Layer(ID3D11Texture2D Texture, ID3D11ShaderResourceView View, ID3D11RenderTargetView Target, int Width, int Height);

        /// <summary>The same order as in Shaders.hlsl</summary>
        private readonly record struct Values(float PixelWidth, float PixelHeight, float Sharpness, float Vibrance, float Contrast, float Warmth, float Bloom, float Vignette);
    }
}
