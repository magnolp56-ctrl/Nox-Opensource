using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Nox.Contracts.Platform;
using Nox.Desktop.Services;
using Nox.Platform.Windows;
using Windows.Foundation;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class SystemMonitorView : UserControl
{
    private const int HistoryCapacity = 48;
    private readonly NoxAppHost _host;
    private readonly DispatcherTimer _timer;
    private readonly Queue<double> _cpuHistory = new();
    private readonly Queue<double> _ramHistory = new();
    private readonly Queue<double> _gpuHistory = new();
    private List<RunningProcessInfo> _latestProcesses = [];
    private long _prevRx;
    private long _prevTx;
    private DateTime _prevNetTime = DateTime.UtcNow;

    public SystemMonitorView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();
        (_prevRx, _prevTx) = WindowsNetworkDiagnostics.GetTotalThroughputCounters();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) => { await RefreshAsync(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    public async Task RefreshAsync()
    {
        try
        {
            SystemTelemetrySnapshot snap = await _host.HardwareMonitor.CaptureSnapshotAsync();
            string gpuName = snap.Gpus.Count > 0 ? snap.Gpus[0].Name : "—";
            double? gpuPct = snap.Gpus.Count > 0 ? snap.Gpus[0].UsagePercent : null;
            double usedGb = snap.Memory.UsedBytes / (1024.0 * 1024 * 1024);
            double totalGb = snap.Memory.TotalBytes / (1024.0 * 1024 * 1024);
            double freeDiskGb = (snap.Disks.Count > 0 ? snap.Disks[0].FreeBytes : 0) / (1024.0 * 1024 * 1024);

            HardwareSummaryText.Text = $"{snap.Cpu.ProcessorName} · {gpuName}";

            CpuValueText.Text = $"{snap.Cpu.UsagePercent:0.0}%";
            RamValueText.Text = $"{snap.Memory.UsagePercent:0}%";
            RamDetailText.Text = $"{usedGb:0.00} / {totalGb:0.00} GB";
            GpuValueText.Text = gpuPct.HasValue ? $"{gpuPct.Value:0.0}%" : "n. v.";
            GpuDetailText.Text = gpuName;

            PushSample(_cpuHistory, Math.Clamp(snap.Cpu.UsagePercent, 0, 100));
            PushSample(_ramHistory, Math.Clamp(snap.Memory.UsagePercent, 0, 100));
            PushSample(_gpuHistory, Math.Clamp(gpuPct ?? 0, 0, 100));

            DrawSparkline(CpuChartCanvas, _cpuHistory, Color.FromArgb(255, 118, 184, 255));
            DrawSparkline(RamChartCanvas, _ramHistory, Color.FromArgb(255, 149, 107, 255));
            DrawSparkline(GpuChartCanvas, _gpuHistory, Color.FromArgb(255, 79, 209, 165));

            (long rx, long tx) = WindowsNetworkDiagnostics.GetTotalThroughputCounters();
            double secs = Math.Max(0.5, (DateTime.UtcNow - _prevNetTime).TotalSeconds);
            double rxKb = Math.Max(0, rx - _prevRx) / 1024.0 / secs;
            double txKb = Math.Max(0, tx - _prevTx) / 1024.0 / secs;
            _prevRx = rx; _prevTx = tx; _prevNetTime = DateTime.UtcNow;
            NetRateText.Text = $"↓ {rxKb:0.0} KB/s";
            NetTxText.Text = $"↑ {txKb:0.0} KB/s";
            BatteryDiskText.Text = $"Akku: {(snap.Battery.HasBattery ? $"{snap.Battery.ChargePercent}%" : "Netz")} · SSD frei: {freeDiskGb:0.0} GB";

            _latestProcesses = _host.ProcessMonitor.GetRunningProcesses(80).ToList();
            RenderProcesses();
        }
        catch { }
    }

    private static void PushSample(Queue<double> q, double val)
    {
        q.Enqueue(val);
        while (q.Count > HistoryCapacity) q.Dequeue();
    }

    private static void DrawSparkline(Canvas canvas, Queue<double> samples, Color color)
    {
        canvas.Children.Clear();
        double w = canvas.ActualWidth > 20 ? canvas.ActualWidth : 210;
        double h = canvas.Height > 10 ? canvas.Height : 42;
        // Dezente Rasterlinien bei 25 % / 50 % / 75 %
        foreach (double pct in new[] { 0.25, 0.5, 0.75 })
        {
            double gy = h - 3 - pct * (h - 6);
            canvas.Children.Add(new Line
            {
                X1 = 0, Y1 = gy, X2 = w, Y2 = gy,
                Stroke = new SolidColorBrush(Color.FromArgb(24, 196, 203, 214)),
                StrokeThickness = 1
            });
        }
        if (samples.Count < 2) return;
        double[] arr = samples.ToArray();
        var line = new Polyline
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };
        double step = w / Math.Max(1, HistoryCapacity - 1);
        for (int i = 0; i < arr.Length; i++)
        {
            double x = i * step;
            double y = h - 3 - (arr[i] / 100.0) * (h - 6);
            line.Points.Add(new Point(x, y));
        }
        canvas.Children.Add(line);
    }

    private void RenderProcesses()
    {
        ProcessesPanel.Children.Clear();
        string q = ProcessSearchBox.Text?.Trim() ?? string.Empty;
        List<RunningProcessInfo> filtered = string.IsNullOrEmpty(q)
            ? _latestProcesses
            : _latestProcesses.Where(p => p.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        ProcessCountText.Text = $"{filtered.Count} Prozesse";

        foreach (RunningProcessInfo p in filtered.Take(50))
        {
            bool isProtected = WindowsProcessSafetyService.IsProtectedProcess(p.ProcessName, p.ProcessId);
            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(8, 4, 8, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

            var nameTxt = new TextBlock { Text = p.WindowTitle is not null ? $"{p.ProcessName} — {p.WindowTitle}" : p.ProcessName, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var pidTxt = new TextBlock { Text = p.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), FontSize = 10.5, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], VerticalAlignment = VerticalAlignment.Center };
            var ramTxt = new TextBlock { Text = $"{p.WorkingSetBytes / (1024.0 * 1024):0.0} MB", FontSize = 11, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            Grid.SetColumn(nameTxt, 0);
            Grid.SetColumn(pidTxt, 1);
            Grid.SetColumn(ramTxt, 2);
            row.Children.Add(nameTxt);
            row.Children.Add(pidTxt);
            row.Children.Add(ramTxt);

            if (isProtected)
            {
                var badge = new TextBlock { Text = "Geschützt", FontSize = 10, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(badge, 3);
                row.Children.Add(badge);
            }
            else
            {
                var killBtn = new Button { Content = "Beenden", Padding = new Thickness(8, 2, 8, 2), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, Style = (Style)Application.Current.Resources["NoxPillButtonStyle"] };
                killBtn.Click += async (_, _) =>
                {
                    var dlg = new ContentDialog
                    {
                        Title = "Prozess beenden?",
                        Content = $"Soll ‚{p.ProcessName}‘ (PID {p.ProcessId}) beendet werden? Ungespeicherte Daten in dieser App gehen ggf. verloren.",
                        PrimaryButtonText = "Beenden",
                        CloseButtonText = "Abbrechen",
                        XamlRoot = XamlRoot
                    };
                    if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
                    WindowsProcessSafetyService.TryTerminateProcess(p.ProcessId, p.ProcessName, out string msg);
                    _host.ShowToast(msg);
                    await RefreshAsync();
                };
                Grid.SetColumn(killBtn, 3);
                row.Children.Add(killBtn);
            }

            ProcessesPanel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                Child = row
            });
        }
    }

    private void OnProcessSearchChanged(object sender, TextChangedEventArgs e) => RenderProcesses();
    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void OnOpenTaskMgrFallbackClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = "taskmgr.exe", UseShellExecute = true });
        }
        catch (Exception ex) { _host.ShowToast(ex.Message); }
    }
}
