using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Core;
using Windows.Foundation;
using Windows.UI;

namespace Nox.Design;

/// <summary>
/// Wiederverwendbare Liquid-Glass-App-Icon-Kachel (Squircle + Farbverlauf + Specular Sheen).
/// Verwendet in Desktop-Icons, Dock 2.0, Universeller Suche, Multitasking und Nox SDK Apps.
/// </summary>
public static class NoxIconFactory
{
    public static Grid CreateAppSquircle(NoxAppDescriptor app, double size = 48, bool showSpecular = true)
    {
        double radius = Math.Round(size * 0.27);
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        grad.GradientStops.Add(new GradientStop { Color = NoxGlassController.ParseColor(app.GradientStartHex), Offset = 0.0 });
        grad.GradientStops.Add(new GradientStop { Color = NoxGlassController.ParseColor(app.GradientEndHex), Offset = 1.0 });

        var root = new Grid { Width = size, Height = size };

        var baseBorder = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = grad,
            BorderBrush = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        root.Children.Add(baseBorder);

        if (showSpecular)
        {
            var sheen = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            sheen.GradientStops.Add(new GradientStop { Color = Color.FromArgb(88, 255, 255, 255), Offset = 0.0 });
            sheen.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0.55 });
            root.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(radius - 1),
                Margin = new Thickness(1),
                Background = sheen,
                IsHitTestVisible = false
            });
        }

        root.Children.Add(new FontIcon
        {
            Glyph = app.Glyph,
            FontSize = Math.Round(size * 0.44),
            Foreground = new SolidColorBrush(Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        return root;
    }
}
