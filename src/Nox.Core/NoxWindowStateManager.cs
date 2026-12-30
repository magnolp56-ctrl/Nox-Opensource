using Nox.Contracts;
using Nox.Contracts.Sdk;

namespace Nox.Core;

public sealed record NoxRect(double X, double Y, double Width, double Height);

/// <summary>
/// Reiner, unit-testbarer Fenster-Zustandsverwalter für Nox-Anwendungsfenster:
/// Z-Order, Fokus, Snap-Zonen, Arbeitsbereiche, Clamping und Sitzungswiederherstellung.
/// </summary>
public sealed class NoxWindowStateManager
{
    public const double MinWidth = 420;
    public const double MinHeight = 300;
    private int _zCounter = 10;
    private readonly Dictionary<string, NoxWindowBoundsRecord> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _zOrders = new(StringComparer.OrdinalIgnoreCase);

    public string? FocusedAppId { get; private set; }
    public NoxWorkspaceKind ActiveWorkspace { get; set; } = NoxWorkspaceKind.Desktop;

    public IReadOnlyCollection<string> OpenAppIds => _states.Keys;

    public bool IsOpen(string appId) => _states.ContainsKey(appId);

    public NoxWindowBoundsRecord? GetState(string appId) =>
        _states.GetValueOrDefault(appId);

    public int GetZIndex(string appId) =>
        _zOrders.GetValueOrDefault(appId, 10);

    public IReadOnlyList<NoxWindowBoundsRecord> GetAllStates() =>
        _states.Values.ToList();

    public IReadOnlyList<NoxWindowBoundsRecord> GetWorkspaceStates(NoxWorkspaceKind workspace) =>
        _states.Values.Where(s => s.Workspace == workspace).ToList();

    public NoxWindowBoundsRecord OpenOrFocus(
        string appId,
        double defaultWidth,
        double defaultHeight,
        double canvasWidth,
        double canvasHeight,
        NoxWindowBoundsRecord? restored = null)
    {
        if (_states.TryGetValue(appId, out NoxWindowBoundsRecord? existing))
        {
            NoxWindowBoundsRecord unmin = existing with { IsMinimized = false };
            _states[appId] = unmin;
            Focus(appId);
            return unmin;
        }

        int stagger = (_states.Count % 6) * 28;
        double w = Math.Clamp(restored?.Width ?? defaultWidth, MinWidth, Math.Max(MinWidth, canvasWidth - 32));
        double h = Math.Clamp(restored?.Height ?? defaultHeight, MinHeight, Math.Max(MinHeight, canvasHeight - 32));
        double x = restored?.X ?? Math.Max(20, (canvasWidth - w) / 2.0 + stagger - 40);
        double y = restored?.Y ?? Math.Max(16, (canvasHeight - h) / 2.0 + stagger - 36);

        NoxWindowBoundsRecord record = Clamp(new NoxWindowBoundsRecord(
            appId, x, y, w, h,
            restored?.IsMaximized ?? false,
            IsMinimized: false,
            restored?.Workspace ?? ActiveWorkspace), canvasWidth, canvasHeight);

        _states[appId] = record;
        Focus(appId);
        return record;
    }

    public int Focus(string appId)
    {
        if (!_states.ContainsKey(appId)) return 0;
        FocusedAppId = appId;
        _zCounter++;
        _zOrders[appId] = _zCounter;
        return _zCounter;
    }

    public void UpdateBounds(string appId, double x, double y, double width, double height, double canvasWidth, double canvasHeight)
    {
        if (!_states.TryGetValue(appId, out NoxWindowBoundsRecord? existing)) return;
        _states[appId] = Clamp(existing with { X = x, Y = y, Width = width, Height = height, IsMaximized = false }, canvasWidth, canvasHeight);
    }

    public void SetMinimized(string appId, bool minimized)
    {
        if (!_states.TryGetValue(appId, out NoxWindowBoundsRecord? existing)) return;
        _states[appId] = existing with { IsMinimized = minimized };
        if (minimized && string.Equals(FocusedAppId, appId, StringComparison.OrdinalIgnoreCase))
        {
            FocusedAppId = _states.Values
                .Where(s => !s.IsMinimized && s.Workspace == ActiveWorkspace)
                .OrderByDescending(s => GetZIndex(s.AppId))
                .FirstOrDefault()?.AppId;
        }
    }

    public NoxWindowBoundsRecord ToggleMaximize(string appId, double canvasWidth, double canvasHeight)
    {
        if (!_states.TryGetValue(appId, out NoxWindowBoundsRecord? existing))
            throw new KeyNotFoundException($"Fenster ‚{appId}‘ ist nicht geöffnet.");

        NoxWindowBoundsRecord next = existing with { IsMaximized = !existing.IsMaximized, IsMinimized = false };
        _states[appId] = next;
        Focus(appId);
        return next;
    }

    public NoxRect ComputeSnapRect(NoxSnapZone zone, double canvasWidth, double canvasHeight, double padding = 14)
    {
        double usableW = Math.Max(MinWidth, canvasWidth - padding * 2);
        double usableH = Math.Max(MinHeight, canvasHeight - padding * 2);
        return zone switch
        {
            NoxSnapZone.LeftHalf => new NoxRect(padding, padding, (usableW - padding) / 2.0, usableH),
            NoxSnapZone.RightHalf => new NoxRect(padding + (usableW - padding) / 2.0 + padding, padding, (usableW - padding) / 2.0, usableH),
            NoxSnapZone.CenterFocus => new NoxRect(
                padding + usableW * 0.08,
                padding + usableH * 0.04,
                usableW * 0.84,
                usableH * 0.90),
            NoxSnapZone.Maximized => new NoxRect(padding, padding, usableW, usableH),
            _ => new NoxRect(padding + 40, padding + 24, Math.Min(1040, usableW), Math.Min(640, usableH))
        };
    }

    public void Close(string appId)
    {
        _states.Remove(appId);
        _zOrders.Remove(appId);
        if (string.Equals(FocusedAppId, appId, StringComparison.OrdinalIgnoreCase))
        {
            FocusedAppId = _states.Values
                .Where(s => !s.IsMinimized)
                .OrderByDescending(s => GetZIndex(s.AppId))
                .FirstOrDefault()?.AppId;
        }
    }

    public void CloseAll()
    {
        _states.Clear();
        _zOrders.Clear();
        FocusedAppId = null;
    }

    public static NoxWindowBoundsRecord Clamp(NoxWindowBoundsRecord rec, double canvasWidth, double canvasHeight)
    {
        double safeCw = Math.Max(MinWidth + 20, canvasWidth);
        double safeCh = Math.Max(MinHeight + 20, canvasHeight);
        double w = Math.Clamp(rec.Width, MinWidth, safeCw - 16);
        double h = Math.Clamp(rec.Height, MinHeight, safeCh - 16);
        double x = Math.Clamp(rec.X, 8 - w * 0.3, safeCw - Math.Min(160, w));
        double y = Math.Clamp(rec.Y, 4, safeCh - 64);
        return rec with { X = x, Y = y, Width = w, Height = h };
    }
}
