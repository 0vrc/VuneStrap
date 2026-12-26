using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Bloxstrap.Integrations.Shaders;
using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ShadersPage.xaml
    /// </summary>
    public partial class ShadersPage
    {
        private const int Width860 = 860, Height360 = 360; // Scene.jpg is 1720x720

        private readonly ShadersViewModel _viewModel = new();

        private readonly BitmapSource _scene;

        private readonly byte[] _pixels = new byte[Width860 * Height360 * 4];

        private ShaderRenderer? _renderer;

        private bool _renderQueued;

        public ShadersPage()
        {
            DataContext = _viewModel;
            InitializeComponent();

            var picture = new BitmapImage();
            picture.BeginInit();
            picture.UriSource = new Uri("pack://application:,,,/Resources/Scene.jpg");
            picture.DecodePixelWidth = Width860;
            picture.EndInit();

            _scene = new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0);
            _scene.CopyPixels(_pixels, Width860 * 4, 0);
            _scene.Freeze();

            BeforePicture.Background = new ImageBrush(_scene) { Stretch = Stretch.UniformToFill };
            AfterPicture.Background = new ImageBrush { Stretch = Stretch.UniformToFill };

            _viewModel.PropertyChanged += (_, _) =>
            {
                CheckPreset();
                QueueRender();
            };

            CheckPreset();

            Loaded += (_, _) => StartPreview();

            Unloaded += (_, _) =>
            {
                _renderer?.Dispose();
                _renderer = null;
            };
        }

        private void StartPreview()
        {
            try
            {
                _renderer ??= new ShaderRenderer();
                ShowNotice(false);
                QueueRender();
            }
            catch (Exception ex)
            {
                PreviewFailed(ex);
            }
        }

        // a dragged slider or a preset changes several values before the next frame
        private void QueueRender()
        {
            if (_renderQueued)
                return;

            _renderQueued = true;
            Dispatcher.InvokeAsync(Render, DispatcherPriority.Background);
        }

        private void Render()
        {
            _renderQueued = false;

            if (_renderer is null)
                return;

            try
            {
                byte[] result = _renderer.Render(_pixels, Width860, Height360, _viewModel.Effects);
                var bitmap = BitmapSource.Create(Width860, Height360, 96, 96, PixelFormats.Bgr32, null, result, Width860 * 4);
                bitmap.Freeze();
                ((ImageBrush)AfterPicture.Background).ImageSource = bitmap;
            }
            catch (Exception ex)
            {
                _renderer.Dispose();
                _renderer = null;
                PreviewFailed(ex);
            }
        }

        private void PreviewFailed(Exception ex)
        {
            App.Logger.WriteException("ShadersPage::Preview", ex);
            ShowNotice(true);
        }

        private void ShowNotice(bool failed)
        {
            Notice.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
            AfterPill.Visibility = failed ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CheckPreset()
        {
            foreach (var button in ((Panel)PresetRow.InnerContent).Children.OfType<RadioButton>())
                button.IsChecked = ShaderEffects.Presets[(ShaderPreset)button.Tag] == _viewModel.Effects;
        }

        private void PresetButton_Click(object sender, RoutedEventArgs e) => _viewModel.Apply((ShaderPreset)((FrameworkElement)sender).Tag);
    }
}
