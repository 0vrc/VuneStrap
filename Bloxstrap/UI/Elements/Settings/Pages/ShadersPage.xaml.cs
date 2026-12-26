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
        private const int PreviewWidth = 860, PreviewHeight = 360; // Scene.jpg is 1720x720

        private readonly ShadersViewModel _viewModel = new();

        private readonly BitmapSource _scene;

        private readonly byte[] _pixels = new byte[PreviewWidth * PreviewHeight * 4];

        private ShaderRenderer? _renderer;

        private bool _isRendering, _isOutdated;

        public ShadersPage()
        {
            DataContext = _viewModel;
            InitializeComponent();

            var picture = new BitmapImage();
            picture.BeginInit();
            picture.UriSource = new Uri("pack://application:,,,/Resources/Scene.jpg");
            picture.DecodePixelWidth = PreviewWidth;
            picture.EndInit();

            _scene = new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0);
            _scene.CopyPixels(_pixels, PreviewWidth * 4, 0);
            _scene.Freeze();

            BeforePicture.Background = new ImageBrush(_scene) { Stretch = Stretch.UniformToFill };
            AfterPicture.Background = new ImageBrush { Stretch = Stretch.UniformToFill };

            _viewModel.PropertyChanged += (_, _) =>
            {
                CheckPreset();
                Render();
            };

            CheckPreset();

            Loaded += (_, _) => Render();
            Unloaded += (_, _) => ReleaseRenderer();
        }

        private async void Render()
        {
            _isOutdated = true;

            if (_isRendering)
                return;

            _isRendering = true;

            while (_isOutdated)
            {
                // a preset or a dragged slider can change several values before the next picture
                await Dispatcher.Yield(DispatcherPriority.Background);
                _isOutdated = false;
                var effects = _viewModel.Effects with { };

                try
                {
                    // not on this thread, because starting the graphics driver would hold up the window
                    byte[] result = await Task.Run(() =>
                    {
                        lock (_pixels)
                            return (_renderer ??= new ShaderRenderer()).Render(_pixels, PreviewWidth, PreviewHeight, effects);
                    });

                    var bitmap = BitmapSource.Create(PreviewWidth, PreviewHeight, 96, 96, PixelFormats.Bgr32, null, result, PreviewWidth * 4);
                    bitmap.Freeze();
                    ((ImageBrush)AfterPicture.Background).ImageSource = bitmap;
                    ShowNotice(false);
                }
                catch (Exception ex)
                {
                    ReleaseRenderer();
                    PreviewFailed(ex);
                }
            }

            _isRendering = false;
        }

        private void ReleaseRenderer() => Task.Run(() =>
        {
            lock (_pixels)
            {
                _renderer?.Dispose();
                _renderer = null;
            }
        });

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
