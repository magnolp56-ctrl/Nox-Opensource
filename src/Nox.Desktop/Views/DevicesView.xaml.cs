using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Nox.Connect;
using Nox.Contracts.Platform;
using Nox.Contracts.Sdk;
using Nox.Desktop.Services;
using Windows.Graphics.Imaging;
using Windows.Storage.Pickers;

namespace Nox.Desktop.Views;

public sealed partial class DevicesView : UserControl, IDisposable
{
    private readonly NoxAppHost _host;
    private readonly Window _window;
    private readonly DispatcherQueue _dispatcher;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private NoxConnectChannel Channel => _host.Connect;
    private string? _senderId;
    private bool _visible;
    private bool _busy;

    public DevicesView(NoxAppHost host, Window window)
    {
        _host = host;
        _window = window;
        InitializeComponent();
        _dispatcher = DispatcherQueue;
        _timer.Tick += (_, _) => UpdateCode();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 760;
            PairColumn.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            Grid.SetRow(JoinCard, narrow ? 1 : 0);
            Grid.SetColumn(JoinCard, narrow ? 0 : 1);
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_visible) return;
        _visible = true;
        Channel.Changed += OnStateChanged;
        Channel.Received += OnReceived;
        _host.SettingsChanged += OnSettingsChanged;
        _host.EmergencyStopChanged += OnStateChanged;
        ReloadInterfaces();
        Refresh();
    }

    private void OnSettingsChanged(NoxSettingsModel settings) => OnStateChanged();
    private void OnStateChanged() => _dispatcher.TryEnqueue(() => Refresh());
    private void OnReceived(TextHandoff handoff) => _dispatcher.TryEnqueue(() => Refresh(handoff));

    private void ReloadInterfaces()
    {
        try
        {
            var addresses = ConnectAddress.LocalInterfaces().Select(a => a.ToString()).ToArray();
            InterfaceBox.ItemsSource = addresses;
            InterfaceBox.SelectedIndex = addresses.Length == 1 ? 0 : -1;
            Feedback.Text = addresses.Length switch
            {
                0 => "Keine private IPv4-Adresse gefunden. Netzwerk prüfen und Adressen neu laden.",
                1 => "Der Empfang endet beim Schließen dieses Fensters.",
                _ => "Mehrere Adressen gefunden. Wähle die Adresse deines privaten Netzes."
            };
        }
        catch (NetworkInformationException)
        {
            InterfaceBox.ItemsSource = null;
            Feedback.Text = "Die Netzwerkadressen konnten nicht gelesen werden.";
        }
    }

    private static bool CanReceive(NoxPairedDeviceDescriptor peer) =>
        peer.AllowedCapabilities.Contains("handoff.text.receive");

    private async void Refresh(TextHandoff? handoff = null)
    {
        if (!_visible) return;
        var local = Channel.LocalAddress;
        bool active = local is not null;
        HostStatus.Text = !_host.CanConnect ? "Gesperrt durch Notfall-Stopp, Datenschutz oder Netzwerkmodus. Prüfe die Einstellungen."
            : active ? $"Dieser PC · {local!.PublicKeyId[..8]} · {local.Address}:{local.Port}"
            : "Kopple einen Windows-PC und übergib einzelne Texte im privaten Netz.";
        StateLabel.Text = active ? "Aktiv" : "Aus";
        StatusDot.Fill = (Brush)Application.Current.Resources[active ? "NoxSuccessBrush" : "NoxTitaniumBrush"];
        PowerButton.Content = active ? "Empfang stoppen" : "Empfang starten";
        PowerButton.Style = (Style)Application.Current.Resources[active ? "NoxSafetyExitButtonStyle" : "NoxPrimaryButtonStyle"];
        PowerButton.IsEnabled = active || (_host.CanConnect && !_busy && InterfaceBox.Items.Count > 0);
        InterfaceBox.IsEnabled = ReloadButton.IsEnabled = !active;
        PairGrid.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        InviteBox.Text = local?.ToString() ?? "";
        if (!active) ClearSession();
        UpdateCode();
        IReadOnlyList<NoxPairedDeviceDescriptor> peers;
        try { peers = await Channel.ListPairedDevicesAsync(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or CryptographicException or JsonException or UnauthorizedAccessException)
        {
            PowerButton.IsEnabled = active;
            Feedback.Text = "Die geschützte Geräteliste konnte nicht gelesen werden. Sie bleibt unverändert.";
            peers = [];
        }
        if (!_visible) return;
        DeviceCount.Text = $"Gekoppelte Geräte · {peers.Count}";
        DeviceRows.Children.Clear();
        if (peers.Count == 0) DeviceRows.Children.Add(Muted("Noch keine Kopplung. Starte den Empfang auf beiden PCs."));
        foreach (var peer in peers) DeviceRows.Children.Add(DeviceRow(peer, active));
        var selected = (Recipient.SelectedItem as NoxPairedDeviceDescriptor)?.DeviceId;
        Recipient.ItemsSource = peers;
        Recipient.SelectedItem = peers.FirstOrDefault(p => p.DeviceId == selected);
        SendPanel.Visibility = active && peers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_senderId is not null && !peers.Any(p => p.DeviceId == _senderId && CanReceive(p))) ClearInbox();
        if (active && handoff is not null && peers.FirstOrDefault(p => p.DeviceId == handoff.DeviceId && CanReceive(p)) is { } source)
        {
            _senderId = source.DeviceId;
            FromText.Text = $"Von {source.DisplayName} · {handoff.ReceivedUtc.ToLocalTime():t}";
            IncomingText.Text = handoff.Text;
            Inbox.Visibility = Visibility.Visible;
            Feedback.Text = "Neuer Text eingegangen. Du findest ihn unten im Fenster.";
        }
    }

    private static TextBlock Muted(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12,
        Foreground = (Brush)Application.Current.Resources["NoxSilverBrush"]
    };

    private StackPanel DeviceRow(NoxPairedDeviceDescriptor peer, bool active)
    {
        var row = new StackPanel { Spacing = 6, Padding = new Thickness(0, 6, 0, 6) };
        row.Children.Add(new TextBlock { Text = $"{peer.DisplayName} · {peer.Platform} · Zuletzt {peer.LastSeenUtc?.ToLocalTime():g}", TextWrapping = TextWrapping.Wrap });
        var fingerprint = Muted(peer.DeviceId);
        fingerprint.IsTextSelectionEnabled = true;
        row.Children.Add(fingerprint);
        var allow = new ToggleSwitch
        {
            IsOn = CanReceive(peer), OnContent = "Textempfang erlaubt", OffContent = "Textempfang gesperrt"
        };
        bool reverting = false;
        allow.Toggled += (_, _) =>
        {
            if (reverting) return;
            if (_busy)
            {
                reverting = true;
                allow.IsOn = CanReceive(peer);
                reverting = false;
                return;
            }
            bool desired = allow.IsOn;
            RunAction(() =>
            {
                Channel.AllowIncomingText(peer.DeviceId, desired, confirmed: true);
                return Task.CompletedTask;
            }, desired ? "Textempfang für dieses Gerät erlaubt." : "Textempfang für dieses Gerät gesperrt.");
        };
        row.Children.Add(allow);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var test = new Button { Content = "Verbindung testen", IsEnabled = active, Style = (Style)Application.Current.Resources["NoxPillButtonStyle"] };
        test.Click += (_, _) => RunAction(() => Channel.TestAsync(peer.DeviceId, true), $"{peer.DisplayName} ist erreichbar.");
        var revoke = new Button { Content = "Kopplung widerrufen", Style = (Style)Application.Current.Resources["NoxSafetyExitButtonStyle"] };
        revoke.Click += (_, _) => RunAction(() => Channel.RevokeDeviceAsync(peer.DeviceId), "Die Kopplung wurde auf diesem PC entfernt.");
        actions.Children.Add(test);
        actions.Children.Add(revoke);
        row.Children.Add(actions);
        return row;
    }

    private void OnRefresh(object sender, RoutedEventArgs e)
    {
        ReloadInterfaces();
        Refresh();
    }

    private void OnPower(object sender, RoutedEventArgs e)
    {
        if (Channel.LocalAddress is not null)
        {
            Channel.Stop();
            ClearSession();
            Feedback.Text = "Empfang gestoppt.";
            return;
        }
        if (InterfaceBox.SelectedItem is not string ip)
        {
            Feedback.Text = "Wähle zuerst eine lokale Adresse aus.";
            return;
        }
        RunAction(() =>
        {
            Channel.Start(IPAddress.Parse(ip), confirmed: true);
            return Task.CompletedTask;
        }, "Empfang aktiv. Für eine neue Kopplung erstellt einer der beiden PCs einen Code.");
    }

    private void OnShowQr(object sender, RoutedEventArgs e)
    {
        if (Channel.LocalAddress is not { } address) return;
        if (InvitationQr.Visibility == Visibility.Visible)
        {
            InvitationQr.Visibility = Visibility.Collapsed;
            ShowQrButton.Content = "QR-Code anzeigen";
            return;
        }
        RunAction(() =>
        {
            var bitmap = new WriteableBitmap(ConnectQr.Size, ConnectQr.Size);
            using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(ConnectQr.Render(address));
            bitmap.Invalidate();
            InvitationQr.Source = bitmap;
            InvitationQr.Visibility = Visibility.Visible;
            ShowQrButton.Content = "QR-Code ausblenden";
            return Task.CompletedTask;
        }, "Nur den QR-Code als Bild übertragen. Gib den Einmalcode getrennt weiter.");
    }

    private async void OnReadQr(object sender, RoutedEventArgs e)
    {
        if (Channel.LocalAddress is not { } session) return;
        ReadQrButton.IsEnabled = false;
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(_window));
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            var file = await picker.PickSingleFileAsync();
            if (file is null || !ReferenceEquals(session, Channel.LocalAddress)) return;
            using var stream = await file.OpenReadAsync();
            if (stream.Size is 0 or > 8388608)
                throw new FormatException("Bitte ein QR-Bild bis 8 MiB wählen.");
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var type = decoder.DecoderInformation.CodecId;
            if ((type != BitmapDecoder.PngDecoderId && type != BitmapDecoder.JpegDecoderId) ||
                (long)decoder.PixelWidth * decoder.PixelHeight > ConnectQr.MaximumPixels)
                throw new FormatException("Bitte ein PNG- oder JPEG-Bild mit maximal 12 Megapixeln wählen.");
            int width = (int)decoder.PixelWidth;
            int height = (int)decoder.PixelHeight;
            var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            byte[] data = pixels.DetachPixelData();
            var address = await Task.Run(() => ConnectQr.Read(data, width, height));
            if (!ReferenceEquals(session, Channel.LocalAddress) || !_visible) return;
            RemoteCode.Password = "";
            RemoteBox.Text = address.ToString();
            Feedback.Text = "Einladung erkannt. Vergleiche den Fingerabdruck und gib den Einmalcode ein.";
        }
        catch (Exception ex)
        {
            Feedback.Text = ex is FormatException ? ex.Message : "Das Bild konnte nicht eingelesen werden.";
        }
        finally { ReadQrButton.IsEnabled = !_busy; }
    }

    private void OnCode(object sender, RoutedEventArgs e)
    {
        if (Channel.PairingRemaining > TimeSpan.Zero)
        {
            Channel.CancelPairing();
            UpdateCode();
            Feedback.Text = "Einmalcode verworfen.";
            return;
        }
        RunAction(() =>
        {
            CodeText.Text = Channel.BeginPairing(confirmed: true);
            _timer.Start();
            return Task.CompletedTask;
        }, "Gib den Code nur am gewünschten zweiten PC ein.");
    }

    private void UpdateCode()
    {
        int seconds = (int)Math.Ceiling(Channel.PairingRemaining.TotalSeconds);
        if (seconds == 0)
        {
            _timer.Stop();
            CodeText.Text = "";
        }
        CodeButton.Content = seconds == 0 ? "Code erstellen" : "Code abbrechen";
        ExpiryText.Text = seconds == 0 ? "Einmalig · 2 Minuten · maximal 3 Versuche"
            : $"Noch {seconds / 60}:{seconds % 60:00} Minuten gültig";
    }

    private void OnPair(object sender, RoutedEventArgs e)
    {
        string code = RemoteCode.Password;
        RemoteCode.Password = "";
        RunAction(async () =>
        {
            await Channel.PairAsync(RemoteBox.Text, code, true);
            RemoteBox.Text = "";
        }, "Geräte gekoppelt. Prüfe beide Fingerabdrücke vor einer Freigabe.");
    }

    private void OnSend(object sender, RoutedEventArgs e)
    {
        if (Recipient.SelectedItem is not NoxPairedDeviceDescriptor peer)
        {
            Feedback.Text = "Wähle zuerst einen Empfänger aus.";
            return;
        }
        RunAction(async () =>
        {
            await Channel.SendTextAsync(peer.DeviceId, Draft.Text, true);
            Draft.Text = "";
        }, $"Text an {peer.DisplayName} übergeben.");
    }

    private async void RunAction(Func<Task> action, string success)
    {
        if (_busy) return;
        _busy = true;
        CodeButton.IsEnabled = PairButton.IsEnabled = SendButton.IsEnabled = DeviceRows.IsHitTestVisible = false;
        ReadQrButton.IsEnabled = RemoteBox.IsEnabled = RemoteCode.IsEnabled = Draft.IsEnabled = Recipient.IsEnabled = false;
        Feedback.Text = "Anfrage läuft …";
        try
        {
            await action();
            Feedback.Text = success;
        }
        catch (Exception ex)
        {
            Feedback.Text = ex switch
            {
                OperationCanceledException => "Anfrage abgebrochen oder Zeitlimit erreicht.",
                FormatException or ArgumentException => ex.Message,
                UnauthorizedAccessException => "Anfrage abgelehnt. Bitte Code, Freigabe und lokale Zugriffsrechte prüfen.",
                AuthenticationException => "Geräteidentität nicht bestätigt. Bitte die Einladung prüfen.",
                SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } => "Diese Adresse ist bereits belegt.",
                SocketException or IOException => "Verbindung oder Speicherung fehlgeschlagen. Prüfe Empfang und Adresse.",
                CryptographicException or JsonException or InvalidDataException => "Geräteschlüssel oder Geräteliste nicht verfügbar.",
                _ => "Die Aktion konnte nicht abgeschlossen werden. Bitte prüfe den Gerätestatus."
            };
        }
        finally
        {
            _busy = false;
            CodeButton.IsEnabled = PairButton.IsEnabled = SendButton.IsEnabled = DeviceRows.IsHitTestVisible = true;
            ReadQrButton.IsEnabled = RemoteBox.IsEnabled = RemoteCode.IsEnabled = Draft.IsEnabled = Recipient.IsEnabled = true;
            Refresh();
        }
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => ClearInbox();

    private void ClearInbox()
    {
        _senderId = null;
        Inbox.Visibility = Visibility.Collapsed;
        IncomingText.Text = FromText.Text = "";
    }

    private void ClearSession()
    {
        _timer.Stop();
        InvitationQr.Source = null;
        ShowQrButton.Content = "QR-Code anzeigen";
        InvitationQr.Visibility = Visibility.Collapsed;
        CodeText.Text = RemoteBox.Text = RemoteCode.Password = Draft.Text = InviteBox.Text = "";
        Recipient.SelectedIndex = -1;
        ClearInbox();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Disconnect();

    private void Disconnect()
    {
        _visible = false;
        Channel.Changed -= OnStateChanged;
        Channel.Received -= OnReceived;
        _host.SettingsChanged -= OnSettingsChanged;
        _host.EmergencyStopChanged -= OnStateChanged;
        Channel.Stop();
        ClearSession();
    }

    public void Dispose()
    {
        if (_visible) Disconnect();
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
    }
}
