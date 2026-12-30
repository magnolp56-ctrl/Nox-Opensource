using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Core;
using Nox.Design;
using Windows.Foundation;
using Windows.UI;

namespace Nox.Desktop.Controls;

/// <summary>
/// Echtes schwebendes Liquid-Glass-Anwendungsfenster innerhalb des Nox Desktops:
/// Ziehbar (Titlebar-Drag), skalierbar (Corner-Resize), Fokus/Z-Order,
/// Minimieren, Maximieren, Snap (Links/Rechts/Zentriert) und Schließen.
/// </summary>
public sealed class NoxFloatingWindow : Grid
{
    private readonly Border _frameBorder;
    private readonly Border _titleBar;
    private readonly Border _accentRing;
    private readonly Grid _bodyHost;
    private readonly Border _resizeHandle;
    private readonly TextBlock _titleText;
    private readonly Canvas _parentCanvas;

    private bool _dragging;
    private bool _resizing;
    private Point _dragStartPointer;
    private double _dragStartX;
    private double _dragStartY;
    private double _resizeStartW;
    private double _resizeStartH;
    private uint _activePointerId;

    public NoxAppDescriptor AppDescriptor { get; }
    public UIElement InnerContent { get; }
    public bool IsFocusedWindow { get; private set; }

    public event Action<NoxFloatingWindow>? FocusRequested;
    public event Action<NoxFloatingWindow>? MinimizeRequested;
    public event Action<NoxFloatingWindow>? MaximizeToggleRequested;
    public event Action<NoxFloatingWindow, NoxSnapZone>? SnapRequested;
    public event Action<NoxFloatingWindow>? CloseRequested;
    public event Action<NoxFloatingWindow, double, double, double, double>? BoundsChanged;

    public NoxFloatingWindow(NoxAppDescriptor descriptor, UIElement content, Canvas parentCanvas)
    {
        AppDescriptor = descriptor;
        InnerContent = content;
        _parentCanvas = parentCanvas;

        _frameBorder = new Border
        {
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromArgb(242, 16, 18, 26)),
            BorderBrush = (Brush)Application.Current.Resources["NoxRimBorderBrush"],
            Shadow = new ThemeShadow(),
            Translation = new System.Numerics.Vector3(0, 0, 32)
        };

        _accentRing = new Border
        {
            CornerRadius = new CornerRadius(17),
            BorderThickness = new Thickness(0),
            BorderBrush = (Brush)Application.Current.Resources["NoxVioletEdgeBrush"],
            IsHitTestVisible = false
        };

        var topSpecular = new Border
        {
            Height = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(18, 0, 18, 0),
            IsHitTestVisible = false,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0 },
                    new GradientStop { Color = Color.FromArgb(95, 255, 255, 255), Offset = 0.5 },
                    new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1 }
                }
            }
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Titlebar (Drag + Window Controls)
        _titleBar = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(190, 21, 24, 34)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(17, 17, 0, 0),
            Padding = new Thickness(14, 0, 10, 0)
        };

        var barGrid = new Grid { ColumnSpacing = 10 };
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // macOS/Nox-inspired left window lights (Close / Minimize / Maximize)
        var lights = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        lights.Children.Add(MakeTrafficButton("#F27474", "Schließen", () => CloseRequested?.Invoke(this)));
        lights.Children.Add(MakeTrafficButton("#F0B866", "Minimieren", () => MinimizeRequested?.Invoke(this)));
        lights.Children.Add(MakeTrafficButton("#4FD1A5", "Maximieren / Wiederherstellen", () => MaximizeToggleRequested?.Invoke(this)));
        Grid.SetColumn(lights, 0);

        // App icon + Title
        var titleCenter = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        titleCenter.Children.Add(NoxIconFactory.CreateAppSquircle(descriptor, 20, showSpecular: false));
        _titleText = new TextBlock
        {
            Text = descriptor.DisplayName,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        };
        titleCenter.Children.Add(_titleText);
        Grid.SetColumn(titleCenter, 1);

        // Snap Quick Controls on right
        var rightControls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        rightControls.Children.Add(MakeSnapButton("\uE949", "Links ausrichten", () => SnapRequested?.Invoke(this, NoxSnapZone.LeftHalf)));
        rightControls.Children.Add(MakeSnapButton("\uE73F", "Zentrieren", () => SnapRequested?.Invoke(this, NoxSnapZone.CenterFocus)));
        rightControls.Children.Add(MakeSnapButton("\uE948", "Rechts ausrichten", () => SnapRequested?.Invoke(this, NoxSnapZone.RightHalf)));
        Grid.SetColumn(rightControls, 2);

        barGrid.Children.Add(lights);
        barGrid.Children.Add(titleCenter);
        barGrid.Children.Add(rightControls);
        _titleBar.Child = barGrid;

        _titleBar.PointerPressed += OnTitleBarPointerPressed;
        _titleBar.PointerMoved += OnTitleBarPointerMoved;
        _titleBar.PointerReleased += OnTitleBarPointerReleased;
        _titleBar.DoubleTapped += (_, _) => MaximizeToggleRequested?.Invoke(this);

        Grid.SetRow(_titleBar, 0);

        // Content Body
        _bodyHost = new Grid { Padding = new Thickness(12, 10, 12, 12) };
        _bodyHost.Children.Add(content);
        Grid.SetRow(_bodyHost, 1);

        // Resize corner grip (bottom-right)
        _resizeHandle = new Border
        {
            Width = 20,
            Height = 20,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(Colors.Transparent),
            CornerRadius = new CornerRadius(0, 0, 16, 0),
            Child = new FontIcon
            {
                Glyph = "\uE76F",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromArgb(120, 191, 197, 206)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 4, 4)
            }
        };
        _resizeHandle.PointerPressed += OnResizePointerPressed;
        _resizeHandle.PointerMoved += OnResizePointerMoved;
        _resizeHandle.PointerReleased += OnResizePointerReleased;
        Grid.SetRow(_resizeHandle, 1);

        layout.Children.Add(_titleBar);
        layout.Children.Add(_bodyHost);
        layout.Children.Add(_resizeHandle);

        var outerGrid = new Grid();
        outerGrid.Children.Add(layout);
        outerGrid.Children.Add(topSpecular);
        outerGrid.Children.Add(_accentRing);
        _frameBorder.Child = outerGrid;
        Children.Add(_frameBorder);

        PointerPressed += (_, _) => FocusRequested?.Invoke(this);
    }

    public void ApplyMaterial(NoxMaterialSpec spec, bool isFocused)
    {
        IsFocusedWindow = isFocused;
        _frameBorder.Background = NoxGlassController.CreateBrushFromHex(spec.WindowChromeHex);
        _frameBorder.BorderBrush = isFocused
            ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
            : NoxGlassController.CreateBrushFromHex(spec.RimTopHex);
        _accentRing.BorderThickness = new Thickness(isFocused ? 0.5 : 0);
        _frameBorder.Translation = new System.Numerics.Vector3(0, 0, isFocused ? 40f : 16f);
        _titleText.Opacity = isFocused ? 1.0 : 0.72;
    }

    private static Button MakeTrafficButton(string hex, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 13,
            Height = 13,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(999),
            Background = NoxGlassController.CreateBrushFromHex(hex),
            BorderThickness = new Thickness(0),
            MinWidth = 13,
            MinHeight = 13
        };
        ToolTipService.SetToolTip(btn, tooltip);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button MakeSnapButton(string glyph, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 26,
            Height = 24,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Content = new FontIcon { Glyph = glyph, FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(190, 188, 198, 214)) }
        };
        ToolTipService.SetToolTip(btn, tooltip);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void OnTitleBarPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.OriginalSource is Button) return;
        FocusRequested?.Invoke(this);
        PointerPoint pt = e.GetCurrentPoint(_parentCanvas);
        if (!pt.Properties.IsLeftButtonPressed) return;
        _dragging = true;
        _activePointerId = pt.PointerId;
        _dragStartPointer = pt.Position;
        _dragStartX = Canvas.GetLeft(this);
        _dragStartY = Canvas.GetTop(this);
        _titleBar.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnTitleBarPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging || e.Pointer.PointerId != _activePointerId) return;
        Point cur = e.GetCurrentPoint(_parentCanvas).Position;
        double dx = cur.X - _dragStartPointer.X;
        double dy = cur.Y - _dragStartPointer.Y;
        double nx = Math.Clamp(_dragStartX + dx, -Width * 0.4, Math.Max(100, _parentCanvas.ActualWidth - 120));
        double ny = Math.Clamp(_dragStartY + dy, 0, Math.Max(60, _parentCanvas.ActualHeight - 56));
        Canvas.SetLeft(this, nx);
        Canvas.SetTop(this, ny);
        e.Handled = true;
    }

    private void OnTitleBarPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        _titleBar.ReleasePointerCapture(e.Pointer);
        BoundsChanged?.Invoke(this, Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height);
        e.Handled = true;
    }

    private void OnResizePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        FocusRequested?.Invoke(this);
        PointerPoint pt = e.GetCurrentPoint(_parentCanvas);
        _resizing = true;
        _activePointerId = pt.PointerId;
        _dragStartPointer = pt.Position;
        _resizeStartW = double.IsNaN(Width) ? ActualWidth : Width;
        _resizeStartH = double.IsNaN(Height) ? ActualHeight : Height;
        _resizeHandle.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnResizePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_resizing || e.Pointer.PointerId != _activePointerId) return;
        Point cur = e.GetCurrentPoint(_parentCanvas).Position;
        double nw = Math.Clamp(_resizeStartW + (cur.X - _dragStartPointer.X), NoxWindowStateManager.MinWidth, Math.Max(NoxWindowStateManager.MinWidth, _parentCanvas.ActualWidth - 20));
        double nh = Math.Clamp(_resizeStartH + (cur.Y - _dragStartPointer.Y), NoxWindowStateManager.MinHeight, Math.Max(NoxWindowStateManager.MinHeight, _parentCanvas.ActualHeight - 20));
        Width = nw;
        Height = nh;
        e.Handled = true;
    }

    private void OnResizePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        _resizeHandle.ReleasePointerCapture(e.Pointer);
        BoundsChanged?.Invoke(this, Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height);
        e.Handled = true;
    }
}
