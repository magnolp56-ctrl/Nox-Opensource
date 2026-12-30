using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Nox.Core;
using Nox.Desktop.Services;

namespace Nox.Desktop.Views;

public sealed partial class GalleryView : UserControl
{
    private readonly NoxAppHost _host;
    private List<string> _images = [];
    private int _index;
    private double _zoom = 1.0;

    public GalleryView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();
        string defaultDir = Path.Combine(AppContext.BaseDirectory, "Assets", "wallpapers");
        if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        LoadFolder(defaultDir);
    }

    public void OpenImage(string filePath)
    {
        if (!File.Exists(filePath)) return;
        string? dir = Path.GetDirectoryName(filePath);
        if (dir is not null) LoadFolder(dir, filePath);
    }

    private void LoadFolder(string folder, string? selectPath = null)
    {
        if (!Directory.Exists(folder)) return;
        _images = Directory.EnumerateFiles(folder)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _index = selectPath is not null
            ? Math.Max(0, _images.FindIndex(p => string.Equals(p, selectPath, StringComparison.OrdinalIgnoreCase)))
            : 0;
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        if (_images.Count == 0)
        {
            MetaText.Text = "Keine unterstützten Bilder im Ordner.";
            return;
        }
        string path = _images[_index];
        var bi = new BitmapImage(new Uri(path));
        ViewerImage.Source = bi;
        TitleText.Text = $"Nox Galerie — {Path.GetFileName(path)}";
        var fi = new FileInfo(path);
        MetaText.Text = $"{_index + 1} / {_images.Count} · {NoxFileOperationsService.FormatSize(fi.Length)} · {path}";
    }

    private void OnPrevClick(object sender, RoutedEventArgs e)
    {
        if (_images.Count == 0) return;
        _index = (_index - 1 + _images.Count) % _images.Count;
        ShowCurrent();
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_images.Count == 0) return;
        _index = (_index + 1) % _images.Count;
        ShowCurrent();
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) { _zoom = Math.Min(3.0, _zoom + 0.2); ApplyZoom(); }
    private void OnZoomOutClick(object sender, RoutedEventArgs e) { _zoom = Math.Max(0.4, _zoom - 0.2); ApplyZoom(); }

    private void ApplyZoom()
    {
        ViewerImage.Width = _zoom == 1.0 ? double.NaN : 960 * _zoom;
    }

    private async void OnSetWallpaperClick(object sender, RoutedEventArgs e)
    {
        if (_images.Count == 0) return;
        string p = _images[_index];
        await _host.UpdateSettingsAsync(_host.Settings with { CustomWallpaperPath = p });
        _host.ShowToast("Wallpaper aktualisiert.");
    }
}
