using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Core;
using Windows.UI;
using WinRT;

namespace Nox.Design;

/// <summary>
/// Nox Liquid Material System 2.0 — steuert echte Windows Composition Backdrops
/// (DesktopAcrylicController / MicaController) sowie transparente Fallbacks für alle 6 Materialvarianten.
/// </summary>
public sealed class NoxGlassController : IDisposable
{
    private readonly Window _window;
    private DesktopAcrylicController? _acrylic;
    private MicaController? _mica;
    private SystemBackdropConfiguration? _config;
    private NoxMaterialVariant _currentMaterial = NoxMaterialVariant.DarkGlass;

    public string ActiveMaterialDescription { get; private set; } = "Fallback (Graphite)";
    public bool UsesNativeBackdrop { get; private set; }
    public NoxMaterialVariant CurrentMaterial => _currentMaterial;

    public NoxGlassController(Window window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
    }

    public void Apply(NoxVisualMode mode, bool reducedMotion) =>
        ApplyMaterial(mode switch
        {
            NoxVisualMode.Minimal => NoxMaterialVariant.Solid,
            NoxVisualMode.Performance => NoxMaterialVariant.Performance,
            NoxVisualMode.Premium => NoxMaterialVariant.SilverGlass,
            _ => NoxMaterialVariant.DarkGlass
        }, isLightWallpaper: false);

    public void ApplyMaterial(NoxMaterialVariant variant, bool isLightWallpaper = false)
    {
        _currentMaterial = variant;
        NoxMaterialSpec spec = NoxMaterialSystem.GetMaterial(variant);
        DetachControllers();
        UsesNativeBackdrop = false;

        if (!spec.UsesNativeBackdrop)
        {
            ActiveMaterialDescription = $"{spec.DisplayName} (Solid — kein Blur)";
            return;
        }

        _config = new SystemBackdropConfiguration
        {
            IsInputActive = true,
            Theme = isLightWallpaper ? SystemBackdropTheme.Light : SystemBackdropTheme.Dark
        };

        var target = _window.As<ICompositionSupportsSystemBackdrop>();
        Color tint = ParseColor(spec.TintHex);

        if (spec.PreferAcrylic && DesktopAcrylicController.IsSupported())
        {
            _acrylic = new DesktopAcrylicController
            {
                Kind = DesktopAcrylicKind.Base,
                TintColor = tint,
                TintOpacity = spec.TintOpacity,
                LuminosityOpacity = spec.LuminosityOpacity,
                FallbackColor = tint
            };
            _acrylic.AddSystemBackdropTarget(target);
            _acrylic.SetSystemBackdropConfiguration(_config);
            UsesNativeBackdrop = true;
            ActiveMaterialDescription = $"{spec.DisplayName} (DesktopAcrylic nativ)";
            return;
        }

        if (MicaController.IsSupported())
        {
            _mica = new MicaController
            {
                Kind = variant == NoxMaterialVariant.SilverGlass ? MicaKind.BaseAlt : MicaKind.Base,
                TintColor = tint,
                TintOpacity = spec.TintOpacity,
                LuminosityOpacity = spec.LuminosityOpacity,
                FallbackColor = tint
            };
            _mica.AddSystemBackdropTarget(target);
            _mica.SetSystemBackdropConfiguration(_config);
            UsesNativeBackdrop = true;
            ActiveMaterialDescription = $"{spec.DisplayName} (Mica nativ)";
            return;
        }

        if (DesktopAcrylicController.IsSupported())
        {
            _acrylic = new DesktopAcrylicController
            {
                TintColor = tint,
                TintOpacity = spec.TintOpacity,
                LuminosityOpacity = spec.LuminosityOpacity,
                FallbackColor = tint
            };
            _acrylic.AddSystemBackdropTarget(target);
            _acrylic.SetSystemBackdropConfiguration(_config);
            UsesNativeBackdrop = true;
            ActiveMaterialDescription = $"{spec.DisplayName} (DesktopAcrylic Fallback)";
            return;
        }

        ActiveMaterialDescription = $"{spec.DisplayName} (Software-Fallback)";
    }

    public static Color ParseColor(string hex)
    {
        string clean = hex.TrimStart('#');
        if (clean.Length == 8)
        {
            return Color.FromArgb(
                Convert.ToByte(clean[..2], 16),
                Convert.ToByte(clean[2..4], 16),
                Convert.ToByte(clean[4..6], 16),
                Convert.ToByte(clean[6..8], 16));
        }

        if (clean.Length == 6)
        {
            return Color.FromArgb(
                255,
                Convert.ToByte(clean[..2], 16),
                Convert.ToByte(clean[2..4], 16),
                Convert.ToByte(clean[4..6], 16));
        }

        return Color.FromArgb(255, 9, 10, 14);
    }

    public void UpdateActivationState(bool isActive)
    {
        if (_config is not null)
        {
            _config.IsInputActive = isActive;
        }
    }

    public static SolidColorBrush CreateBrushFromHex(string hex, byte alpha = 255)
    {
        Color c = ParseColor(hex);
        return new SolidColorBrush(Color.FromArgb(hex.TrimStart('#').Length == 8 ? c.A : alpha, c.R, c.G, c.B));
    }

    public static void ApplyAccentResources(
        ResourceDictionary resources,
        string? accentHex,
        string? secondaryAccentHex)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (!NoxDesignTokens.TryNormalizeHexColor(accentHex, out string normAccent))
        {
            normAccent = NoxDesignTokens.ElectricBlueHex;
        }

        if (!NoxDesignTokens.TryNormalizeHexColor(secondaryAccentHex, out string normSecondary))
        {
            normSecondary = NoxDesignTokens.VioletHex;
        }

        Color primary = ParseColor(normAccent);
        Color secondary = ParseColor(normSecondary);
        Color primaryOpaque = Color.FromArgb(255, primary.R, primary.G, primary.B);
        Color secondaryOpaque = Color.FromArgb(255, secondary.R, secondary.G, secondary.B);

        SetSolidBrushColor(resources, "NoxElectricBlueBrush", primaryOpaque);
        SetSolidBrushColor(resources, "NoxIceBlueBrush", primaryOpaque);
        SetSolidBrushColor(resources, "NoxCyanBrush", Color.FromArgb(255,
            (byte)Math.Min(255, primary.R + 40),
            (byte)Math.Min(255, primary.G + 40),
            (byte)Math.Min(255, primary.B + 25)));
        SetSolidBrushColor(resources, "NoxVioletAccentBrush", secondaryOpaque);

        SetGradientStop(resources, "NoxVioletEdgeBrush", 0, Color.FromArgb(153, secondary.R, secondary.G, secondary.B));
        SetGradientStop(resources, "NoxVioletEdgeBrush", 1, Color.FromArgb(122, primary.R, primary.G, primary.B));
        SetGradientStop(resources, "NoxHeroAccentBrush", 0, Color.FromArgb(48, primary.R, primary.G, primary.B));
        SetGradientStop(resources, "NoxHeroAccentBrush", 1, Color.FromArgb(36, secondary.R, secondary.G, secondary.B));
        SetGradientStop(resources, "NoxRimBorderBrush", 2, Color.FromArgb(76, secondary.R, secondary.G, secondary.B));
        SetGradientStop(resources, "NoxDockRimBrush", 2, Color.FromArgb(61, secondary.R, secondary.G, secondary.B));
    }

    private static void SetSolidBrushColor(ResourceDictionary resources, string key, Color color)
    {
        if (resources.TryGetValue(key, out object? existing) && existing is SolidColorBrush brush)
        {
            brush.Color = color;
        }
    }

    private static void SetGradientStop(ResourceDictionary resources, string key, int index, Color color)
    {
        if (resources.TryGetValue(key, out object? existing) &&
            existing is LinearGradientBrush lgb &&
            index >= 0 && index < lgb.GradientStops.Count)
        {
            lgb.GradientStops[index].Color = color;
        }
    }

    private void DetachControllers()
    {
        _acrylic?.Dispose();
        _acrylic = null;
        _mica?.Dispose();
        _mica = null;
        _config = null;
    }

    public void Dispose() => DetachControllers();
}
