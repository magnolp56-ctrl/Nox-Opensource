using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Platform;
using Nox.Core;
using Nox.Desktop.Services;

namespace Nox.Desktop.Views;

public sealed partial class ControlCenterView : UserControl
{
    private readonly NoxAppHost _host;
    private readonly MainWindow _window;
    private bool _suppressVolumeEvent;

    public ControlCenterView(NoxAppHost host, MainWindow window)
    {
        InitializeComponent();
        _host = host;
        _window = window;
    }

    public async Task RefreshAsync()
    {
        AudioStateSnapshot audio = _host.AudioControl.GetState();
        _suppressVolumeEvent = true;
        VolumeSlider.IsEnabled = audio.IsSupported;
        VolumeSlider.Value = audio.VolumePercent;
        VolumeValueText.Text = audio.IsSupported ? $"{audio.VolumePercent} %{(audio.IsMuted ? " (Stumm)" : "")}" : "Nicht verfügbar";
        MuteButton.Content = audio.IsMuted ? "Ton aktivieren" : "Stummschalten";
        MuteButton.IsEnabled = audio.IsSupported;
        _suppressVolumeEvent = false;
        AudioStatusText.Text = audio.StatusMessage;

        AudioDevicesPanel.Children.Clear();
        foreach (AudioDeviceInfo dev in audio.OutputDevices)
        {
            AudioDevicesPanel.Children.Add(new TextBlock
            {
                Text = $"{(dev.IsDefault ? "●" : "○")} {dev.Name}",
                FontSize = 12,
                Foreground = dev.IsDefault
                    ? (Brush)Application.Current.Resources["NoxIceBlueBrush"]
                    : (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
        }

        NetworkStateSnapshot net = _host.NetworkStatus.GetState();
        NetworkSummaryText.Text = net.StatusMessage;
        NetworkDetailText.Text = $"Typ: {net.ConnectionType} | Adapter: {net.AdapterName} | Link: {net.LinkSpeedText}";

        DisplayInfo disp = _host.DisplayInfo.GetDisplayInfo();
        DisplayInfoText.Text = $"Monitore: {disp.MonitorCount} · Primär: {disp.PrimaryWidthPx}×{disp.PrimaryHeightPx} · Skalierung: {disp.ScaleFactorPercent:0}% ({disp.SystemDpi} DPI)";

        MaterialStatusText.Text = $"Material: {_window.ActiveMaterialDescription} · Visual: {_host.Settings.VisualMode} · Profil: {_host.Settings.PerformanceProfile}";
        AiModeDetailText.Text = $"Aktiver Datenschutzmodus: {_host.Settings.PrivacyMode} · Netzwerk: {_host.Settings.NetworkMode}";

        RenderPowerSchemes();
        RenderProcesses();

        SystemTelemetrySnapshot snap = await _host.HardwareMonitor.CaptureSnapshotAsync();
        UpdateTelemetry(snap);

        NoxPerformanceProfile recommended = AdaptivePerformanceProfiles.RecommendForHardware(
            snap.Memory.TotalBytes, snap.Cpu.LogicalProcessors, snap.Battery.HasBattery && !snap.Battery.IsOnAcPower);
        PerfRecommendationText.Text = $"Empfehlung für diese Hardware: {recommended} ({AdaptivePerformanceProfiles.GetSpec(recommended).DescriptionDe})";
    }

    private void RenderPowerSchemes()
    {
        PowerSchemesPanel.Children.Clear();
        IReadOnlyList<PowerSchemeInfo> schemes = _host.PowerSchemes.GetAvailableSchemes();
        if (schemes.Count == 0)
        {
            PowerSchemesPanel.Children.Add(new TextBlock { Text = "Keine umschaltbaren Energieprofile gefunden.", FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
            return;
        }

        foreach (PowerSchemeInfo s in schemes.Take(4))
        {
            var btn = new Button
            {
                Content = s.IsActive ? $"● {s.Name}" : s.Name,
                Style = (Style)Application.Current.Resources[s.IsActive ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"],
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 12
            };
            btn.Click += async (_, _) =>
            {
                if (_host.PowerSchemes.TrySetActiveScheme(s.SchemeGuid, out string err))
                {
                    _host.ShowToast($"Energieprofil aktiviert: {s.Name}");
                    await RefreshAsync();
                }
                else
                {
                    _host.ShowToast(err);
                }
            };
            PowerSchemesPanel.Children.Add(btn);
        }
    }

    private void RenderProcesses()
    {
        ProcessesPanel.Children.Clear();
        foreach (RunningProcessInfo p in _host.ProcessMonitor.GetRunningProcesses(8))
        {
            ProcessesPanel.Children.Add(new TextBlock
            {
                Text = string.Create(CultureInfo.GetCultureInfo("de-DE"), $"• {p.ProcessName} (PID {p.ProcessId}) — {p.WorkingSetBytes / (1024d * 1024d):0.0} MB RAM{(p.WindowTitle is not null ? " · " + p.WindowTitle : "")}"),
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"],
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
    }

    public void UpdateTelemetry(SystemTelemetrySnapshot snap)
    {
        double ramUsed = snap.Memory.UsedBytes / (1024d * 1024d * 1024d);
        double ramTot = snap.Memory.TotalBytes / (1024d * 1024d * 1024d);
        string gpuText = snap.Gpus.Count > 0
            ? string.Join(" | ", snap.Gpus.Select(g => g.UsagePercent.HasValue
                ? string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{g.Name} ({g.UsagePercent.Value:0.0} %, Treiber {g.DriverVersion})")
                : $"{g.Name} (Treiber {g.DriverVersion})"))
            : "Nicht ermittelt";
        string diskText = string.Join(" | ", snap.Disks.Select(d =>
            string.Create(CultureInfo.GetCultureInfo("de-DE"), $"{d.DriveName} {d.FreeBytes / (1024d * 1024d * 1024d):0.0} GB frei von {d.TotalBytes / (1024d * 1024d * 1024d):0.0} GB")));
        string battery = snap.Battery.HasBattery
            ? $"{snap.Battery.ChargePercent}% ({(snap.Battery.IsOnAcPower ? "Netzteil" : "Akku")})"
            : "Kein Akku";

        HardwareDetailsText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"),
            $"OS: {snap.OsDescription}\n" +
            $"CPU: {snap.Cpu.ProcessorName} — {snap.Cpu.UsagePercent:0.0}% ({snap.Cpu.LogicalProcessors} logische Kerne)\n" +
            $"GPU: {gpuText}\n" +
            $"RAM: {ramUsed:0.00} / {ramTot:0.00} GB ({snap.Memory.UsagePercent:0.0}%)  |  Nox Working Set: {snap.NoxProcessWorkingSetBytes / (1024d * 1024d):0.0} MB\n" +
            $"Speicher: {diskText}\n" +
            $"Akku & Energieprofil: {battery} — {snap.PowerSchemeName}");
    }

    private void OnVolumeSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_suppressVolumeEvent) return;
        int val = (int)Math.Round(e.NewValue);
        if (_host.AudioControl.TrySetVolume(val))
        {
            VolumeValueText.Text = $"{val} %";
        }
    }

    private void OnToggleMuteClick(object sender, RoutedEventArgs e)
    {
        AudioStateSnapshot audio = _host.AudioControl.GetState();
        if (_host.AudioControl.TrySetMuted(!audio.IsMuted)) _ = RefreshAsync();
    }

    private async void OnVisualModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxVisualMode mode))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { VisualMode = mode });
            MaterialStatusText.Text = $"Material: {_window.ActiveMaterialDescription} · Visual: {mode} · Profil: {_host.Settings.PerformanceProfile}";
            _host.ShowToast($"Designmodus: {mode}");
        }
    }

    private async void OnPerfProfileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxPerformanceProfile profile))
        {
            PerformanceProfileSpec spec = AdaptivePerformanceProfiles.GetSpec(profile);
            await _host.UpdateSettingsAsync(_host.Settings with
            {
                PerformanceProfile = profile,
                VisualMode = profile == NoxPerformanceProfile.Custom ? _host.Settings.VisualMode : spec.RecommendedVisualMode,
                ReducedMotion = !spec.EnableAnimations
            });
            _host.ShowToast($"Leistungsprofil: {profile}");
            await RefreshAsync();
        }
    }

    private async void OnShellModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxShellMode mode))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { ShellMode = mode });
            _window.ApplyShellMode(mode);
            _host.ShowToast($"Betriebsmodus: {mode}");
        }
    }

    private async void OnPrivacyModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse(tag, out NoxPrivacyMode mode))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { PrivacyMode = mode });
            AiModeDetailText.Text = $"Aktiver Datenschutzmodus: {mode} · Netzwerk: {_host.Settings.NetworkMode}";
            _host.ShowToast($"KI-Modus: {mode}");
        }
    }

    private void OnOpenSoundSettingsClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:sound", out _);
    private void OnOpenWifiSettingsClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:network-wifi", out _);
    private void OnOpenBluetoothSettingsClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:bluetooth", out _);
    private void OnOpenDisplaySettingsClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:display", out _);
    private void OnOpenPowerSettingsClick(object sender, RoutedEventArgs e) => _host.ProcessLauncher.TryOpenWindowsSettings("ms-settings:powersleep", out _);
}
