using System.Drawing;
using System.Runtime.InteropServices;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.System.WinRT.Direct3D11;
using Windows.Win32.System.WinRT.Graphics.Capture;

#pragma warning disable CA1416 // ShaderOverlay.IsSupported covers the version of Windows

namespace Bloxstrap.Integrations.Shaders
{
    /// <summary>
    /// Gets every new picture of one window from Windows, the same way as screen recorders do (Windows.Graphics.Capture).
    /// The interfaces are written by hand, because Microsoft's package for them would add 25 MB to VuneStrap.
    /// </summary>
    internal sealed unsafe class WindowCapture : IDisposable
    {
        private const int B8G8R8A8 = 87, Buffers = 2;

        private readonly IDirect3DDevice _device;

        private readonly IGraphicsCaptureItem _window;

        private readonly IDirect3D11CaptureFramePool _pool;

        private readonly IGraphicsCaptureSession _session;

        private Size _size;

        /// <param name="pictureArrived">Called on another thread</param>
        public WindowCapture(ID3D11Device device, HWND window, Action pictureArrived)
        {
            PInvoke.CreateDirect3D11DeviceFromDXGIDevice((IDXGIDevice)device, out var inspectable).ThrowOnFailure();
            _device = (IDirect3DDevice)inspectable;

            var id = typeof(IGraphicsCaptureItem).GUID;
            GetFactory<IGraphicsCaptureItemInterop>("Windows.Graphics.Capture.GraphicsCaptureItem").CreateForWindow(window, &id, out object item);
            _window = (IGraphicsCaptureItem)item;
            _size = _window.GetSize();

            _pool = GetFactory<IDirect3D11CaptureFramePoolStatics2>("Windows.Graphics.Capture.Direct3D11CaptureFramePool").CreateFreeThreaded(_device, B8G8R8A8, Buffers, _size);
            _pool.AddFrameArrived(new FrameArrivedHandler(pictureArrived));
            _session = _pool.CreateCaptureSession(_window);

            // From here on it also works without. Windows draws the cursor over everything anyway.
            if (_session is IGraphicsCaptureSession2 cursor)
                cursor.SetIsCursorCaptureEnabled(false);

            // Windows 10 always draws its yellow frame around the window
            if (_session is IGraphicsCaptureSession3 border)
                border.SetIsBorderRequired(false);

            // the newest versions of Windows otherwise limit how many pictures there are per second
            if (_session is IGraphicsCaptureSession5 interval)
                interval.SetMinUpdateInterval(TimeSpan.FromMilliseconds(1).Ticks);

            _session.StartCapture();
        }

        /// <summary>Hands over the newest picture of the whole window, if there's one that wasn't read yet. It can only be used until the method returns.</summary>
        public void Read(Action<ID3D11Texture2D, Size> use)
        {
            var picture = _pool.TryGetNextFrame();

            if (picture is null)
                return;

            while (_pool.TryGetNextFrame() is IDirect3D11CaptureFrame newer)
            {
                Close(picture);
                picture = newer;
            }

            var size = picture.GetContentSize();
            object? surface = null, texture = null;

            try
            {
                surface = picture.GetSurface();
                var id = typeof(ID3D11Texture2D).GUID;
                ((IDirect3DDxgiInterfaceAccess)surface).GetInterface(&id, out texture);

                // while the window is being resized, the picture can be larger than the space that was reserved for it
                use((ID3D11Texture2D)texture, new(Math.Min(size.Width, _size.Width), Math.Min(size.Height, _size.Height)));
            }
            finally
            {
                ShaderRenderer.Release(texture, surface);
                Close(picture);
            }

            if (size != _size && size.Width > 0 && size.Height > 0)
            {
                _size = size;
                _pool.Recreate(_device, B8G8R8A8, Buffers, size);
            }
        }

        public void Dispose()
        {
            Close(_session);
            Close(_pool);
            ShaderRenderer.Release(_window, _device);
        }

        private static void Close(object item)
        {
            ((IClosable)item).Close();
            ShaderRenderer.Release(item);
        }

        private static T GetFactory<T>(string name) where T : class
        {
            PInvoke.WindowsCreateString(name, (uint)name.Length, out var text).ThrowOnFailure();

            using (text)
            {
                PInvoke.RoGetActivationFactory(text, typeof(T).GUID, out object factory).ThrowOnFailure();
                return (T)factory;
            }
        }

        private sealed class FrameArrivedHandler : IFrameArrivedHandler
        {
            private readonly Action _pictureArrived;

            public FrameArrivedHandler(Action pictureArrived) => _pictureArrived = pictureArrived;

            public void Invoke(IntPtr pool, IntPtr nothing) => _pictureArrived();
        }

        // From here on: Windows.Graphics.winmd. .NET can't call IInspectable, so its three methods come first in every interface.

        [ComImport, Guid("a37624ab-8d5f-4650-9d3e-9eae3d9bc670"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3DDevice
        {
        }

        [ComImport, Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IClosable
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            [PreserveSig] int Close();
        }

        [ComImport, Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IGraphicsCaptureItem
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void GetDisplayName();
            Size GetSize();
        }

        [ComImport, Guid("589b103f-6bbc-5df5-a991-02e28b3b66d5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3D11CaptureFramePoolStatics2
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            IDirect3D11CaptureFramePool CreateFreeThreaded(IDirect3DDevice device, int format, int buffers, Size size);
        }

        [ComImport, Guid("24eb6d22-1975-422e-82e7-780dbd8ddf24"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3D11CaptureFramePool
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void Recreate(IDirect3DDevice device, int format, int buffers, Size size);
            IDirect3D11CaptureFrame? TryGetNextFrame();
            long AddFrameArrived(IFrameArrivedHandler handler);
            void RemoveFrameArrived(long token);
            IGraphicsCaptureSession CreateCaptureSession(IGraphicsCaptureItem item);
        }

        [ComImport, Guid("fa50c623-38da-4b32-acf3-fa9734ad800e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDirect3D11CaptureFrame
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            [return: MarshalAs(UnmanagedType.IUnknown)] object GetSurface();
            long GetSystemRelativeTime();
            Size GetContentSize();
        }

        [ComImport, Guid("814e42a9-f70f-4ad7-939b-fddcc6eb880d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IGraphicsCaptureSession
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void StartCapture();
        }

        [ComImport, Guid("2c39ae40-7d2e-5044-804e-8b6799d4cf9e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IGraphicsCaptureSession2
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void GetIsCursorCaptureEnabled();
            [PreserveSig] int SetIsCursorCaptureEnabled([MarshalAs(UnmanagedType.U1)] bool value);
        }

        [ComImport, Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IGraphicsCaptureSession3
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void GetIsBorderRequired();
            [PreserveSig] int SetIsBorderRequired([MarshalAs(UnmanagedType.U1)] bool value);
        }

        [ComImport, Guid("67c0ea62-1f85-5061-925a-239be0ac09cb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IGraphicsCaptureSession5
        {
            void GetIids();
            void GetRuntimeClassName();
            void GetTrustLevel();
            void GetMinUpdateInterval();
            [PreserveSig] int SetMinUpdateInterval(long ticks);
        }

        /// <summary>TypedEventHandler&lt;Direct3D11CaptureFramePool, object&gt;. Its id is calculated from the names of both types.</summary>
        [ComImport, Guid("51a947f7-79cf-5a3e-a3a5-1289cfa6dfe8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFrameArrivedHandler
        {
            void Invoke(IntPtr pool, IntPtr nothing);
        }
    }
}
