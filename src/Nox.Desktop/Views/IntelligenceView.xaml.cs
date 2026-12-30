using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Contracts.Intelligence;
using Nox.Contracts.Memory;
using Nox.Desktop.Services;
using Nox.Security;
using Windows.System;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class IntelligenceView : UserControl, IDisposable
{
    private readonly NoxAppHost _host;
    private readonly List<ChatMessage> _history = [];
    private string _activeConversationId = Guid.NewGuid().ToString("N")[..12];
    private string _activeConversationTitle = "Neues Gespräch";
    private CancellationTokenSource? _activeCts;
    private bool _loadingUi;

    public IntelligenceView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
        _host.QuickPromptRequested += OnQuickPromptRequested;
        PopulateApiHub();
        _ = LoadConversationsListAsync();
        AddSystemBubble("Willkommen bei Nox KI. Gespräche werden lokal in SQLite gespeichert. Ohne aktiven LLM-Server nutze ich automatisch den lokalen Diagnosemodus mit 12 echten System-Tools.");
    }

    private void PopulateApiHub()
    {
        _loadingUi = true;
        SelectComboByTag(PrivacyCombo, _host.Settings.PrivacyMode.ToString());
        SelectComboByTag(NetworkCombo, _host.Settings.NetworkMode.ToString());
        SelectComboByTag(ModelProfileCombo, _host.Settings.AiModelProfile.ToString());
        SelectComboByTag(PersonalityProfileCombo, _host.Settings.PersonalityProfile.ToString());
        AutoRoutingCheck.IsChecked = _host.Settings.AiAutoRoutingEnabled;
        TempChatToggle.IsChecked = _host.Settings.TemporaryChatDefault;
        PersonalityBox.Text = _host.Settings.AssistantPersonality;

        ProviderCombo.Items.Clear();
        foreach (AiProviderConfig p in _host.Settings.Providers)
        {
            ProviderCombo.Items.Add(new ComboBoxItem { Content = p.DisplayName, Tag = p.Id });
        }

        SelectComboByTag(ProviderCombo, _host.Settings.ActiveProviderId);
        _loadingUi = false;
        _ = LoadSelectedProviderFieldsAsync();
        UpdateUsageText();
    }

    private async Task LoadConversationsListAsync()
    {
        IReadOnlyList<ConversationSummary> list = await _host.MemoryStore.GetConversationsAsync(20);
        ConversationsPanel.Children.Clear();
        foreach (ConversationSummary c in list)
        {
            bool active = string.Equals(c.Id, _activeConversationId, StringComparison.Ordinal);
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(9, 6, 9, 6),
                FontSize = 11,
                CornerRadius = new CornerRadius(10),
                Background = active
                    ? new SolidColorBrush(Color.FromArgb(65, 149, 107, 255))
                    : new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                Content = c.Title.Length > 26 ? c.Title[..26] + "…" : c.Title
            };
            btn.Click += async (_, _) => await OpenConversationAsync(c);
            ConversationsPanel.Children.Add(btn);
        }
    }

    private async Task OpenConversationAsync(ConversationSummary summary)
    {
        _activeConversationId = summary.Id;
        _activeConversationTitle = summary.Title;
        _history.Clear();
        ChatMessagesPanel.Children.Clear();

        IReadOnlyList<StoredChatMessage> stored = await _host.MemoryStore.GetMessagesAsync(summary.Id);
        foreach (StoredChatMessage m in stored)
        {
            bool isUser = string.Equals(m.Role, "user", StringComparison.OrdinalIgnoreCase);
            _history.Add(new ChatMessage(isUser ? ChatRole.User : ChatRole.Assistant, m.Content, m.TimestampUtc));
            AddMessageBubble(isUser ? "Du" : "Nox", m.Content, isUser);
        }

        await LoadConversationsListAsync();
    }

    private async Task LoadSelectedProviderFieldsAsync()
    {
        AiProviderConfig? cfg = GetSelectedProvider();
        if (cfg is null) return;

        EndpointBox.Text = cfg.BaseUrl;
        ModelBox.Text = string.Equals(cfg.Id, _host.Settings.ActiveProviderId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(_host.Settings.ActiveModel)
            ? _host.Settings.ActiveModel
            : cfg.DefaultModel;
        ProviderEnabledCheck.IsChecked = cfg.Enabled;
        ApiKeyBox.Password = string.Empty;

        bool hasKey = await _host.CredentialStore.HasSecretAsync(cfg.CredentialKeyName);
        KeyStatusText.Text = hasKey
            ? "Schlüssel sicher im Windows Credential Manager hinterlegt."
            : (cfg.RequiresApiKey ? "Kein Schlüssel gespeichert." : "Kein Schlüssel erforderlich (lokal).");

        ActiveAssistantInfoText.Text = $"Aktiv: {cfg.DisplayName} · {_host.Settings.PrivacyMode} · {_host.Settings.NetworkMode}";
    }

    private AiProviderConfig? GetSelectedProvider()
    {
        if (ProviderCombo.SelectedItem is ComboBoxItem { Tag: string id })
        {
            return _host.Settings.Providers.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
        }
        return _host.Settings.Providers.FirstOrDefault();
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (object item in combo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private void OnQuickPromptRequested(string prompt, bool isUntrusted, string sourceLabel)
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            ChatInputBox.Text = isUntrusted ? $"[Web-Zusammenfassung: {sourceLabel}]" : prompt;
            await SendMessageAsync(overridePrompt: prompt, isUntrustedOrigin: isUntrusted, untrustedSourceLabel: sourceLabel);
        });
    }

    private async Task SendMessageAsync(string? overridePrompt = null, bool isUntrustedOrigin = false, string untrustedSourceLabel = "external")
    {
        string text = (overridePrompt ?? ChatInputBox.Text).Trim();
        if (string.IsNullOrEmpty(text) || _activeCts is not null) return;

        string displayText = isUntrustedOrigin ? $"Zusammenfassung angefordert für: {untrustedSourceLabel}" : text;
        ChatInputBox.Text = string.Empty;
        AddMessageBubble("Du", displayText, isUser: true);
        TextBlock assistantTextBlock = AddStreamingAssistantBubble("Nox denkt …");

        _activeCts = new CancellationTokenSource();
        SendButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        bool firstChunk = true;

        try
        {
            bool isTemp = TempChatToggle.IsChecked == true;
            AssistantTurnResult result = await _host.Assistant.AskAsync(
                text,
                _history,
                _host.Settings,
                onStreamDelta: delta =>
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (firstChunk)
                        {
                            assistantTextBlock.Text = string.Empty;
                            firstChunk = false;
                        }
                        assistantTextBlock.Text += delta;
                        ChatScroll.ChangeView(null, ChatScroll.ScrollableHeight, null, true);
                    });
                },
                isUntrustedOrigin: isUntrustedOrigin,
                untrustedSourceLabel: untrustedSourceLabel,
                isTemporaryChat: isTemp,
                cancellationToken: _activeCts.Token);

            assistantTextBlock.Text = result.ResponseText;
            _history.Add(new ChatMessage(ChatRole.User, displayText, DateTimeOffset.UtcNow));
            _history.Add(new ChatMessage(ChatRole.Assistant, result.ResponseText, DateTimeOffset.UtcNow));

            if (_host.Settings.MemoryEnabled && !isTemp)
            {
                if (_activeConversationTitle == "Neues Gespräch")
                {
                    _activeConversationTitle = displayText.Length > 34 ? displayText[..34] + "…" : displayText;
                }

                var now = DateTimeOffset.UtcNow;
                await _host.MemoryStore.UpsertConversationAsync(new ConversationSummary(
                    _activeConversationId, _activeConversationTitle, result.ProviderId, result.Model, now, now));
                await _host.MemoryStore.AppendMessageAsync(new StoredChatMessage(Guid.NewGuid().ToString("N")[..12], _activeConversationId, "user", displayText, now));
                await _host.MemoryStore.AppendMessageAsync(new StoredChatMessage(Guid.NewGuid().ToString("N")[..12], _activeConversationId, "assistant", result.ResponseText, now.AddMilliseconds(1)));
                await LoadConversationsListAsync();
            }

            if (result.ToolResults.Count > 0)
            {
                AddSystemBubble("Werkzeug ausgeführt: " + string.Join(" | ", result.ToolResults.Select(t => $"{t.Name} ({t.PermissionUsed})")));
            }

            ActiveAssistantInfoText.Text = result.UsedOfflineFallback
                ? $"Quelle: Lokaler Diagnosemodus · {Nox.Intelligence.NoxPersonalityEngine.GetDisplayName(_host.Settings.PersonalityProfile)}{(isTemp ? " · Temp" : "")}"
                : $"Quelle: {result.ProviderId} / {result.Model} · {Nox.Intelligence.NoxPersonalityEngine.GetDisplayName(_host.Settings.PersonalityProfile)}";

            if (_host.Settings.VoiceAutoSpeakReplies && !string.IsNullOrWhiteSpace(result.ResponseText))
            {
                _ = _host.SpeakReplyAsync(result.ResponseText);
            }

            UpdateUsageText();
        }
        catch (OperationCanceledException)
        {
            assistantTextBlock.Text += "\n[Abgebrochen]";
        }
        catch (Exception ex)
        {
            assistantTextBlock.Text = $"Fehler: {SecretRedactor.Redact(ex.Message)}";
        }
        finally
        {
            _activeCts?.Dispose();
            _activeCts = null;
            SendButton.IsEnabled = true;
            StopButton.IsEnabled = false;
        }
    }

    private void AddMessageBubble(string senderName, string text, bool isUser)
    {
        var border = new Border
        {
            HorizontalAlignment = isUser ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            MaxWidth = 600,
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 10, 14, 10),
            Background = isUser
                ? new SolidColorBrush(Color.FromArgb(95, 118, 184, 255))
                : new SolidColorBrush(Color.FromArgb(170, 25, 28, 38)),
            BorderBrush = isUser
                ? (Brush)Application.Current.Resources["NoxIceBlueBrush"]
                : (Brush)Application.Current.Resources["NoxRimBorderBrush"],
            BorderThickness = new Thickness(1)
        };
        var sp = new StackPanel { Spacing = 3 };
        sp.Children.Add(new TextBlock { Text = senderName, FontSize = 10, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
        sp.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
        border.Child = sp;
        ChatMessagesPanel.Children.Add(border);
    }

    private TextBlock AddStreamingAssistantBubble(string initialText)
    {
        var border = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxWidth = 620,
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 10, 14, 10),
            Background = new SolidColorBrush(Color.FromArgb(175, 24, 27, 38)),
            BorderBrush = (Brush)Application.Current.Resources["NoxVioletEdgeBrush"],
            BorderThickness = new Thickness(1)
        };
        var sp = new StackPanel { Spacing = 3 };
        sp.Children.Add(new TextBlock { Text = "Nox", FontSize = 10, Foreground = (Brush)Application.Current.Resources["NoxIceBlueBrush"] });
        var tb = new TextBlock { Text = initialText, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] };
        sp.Children.Add(tb);
        border.Child = sp;
        ChatMessagesPanel.Children.Add(border);
        return tb;
    }

    private void AddSystemBubble(string text)
    {
        ChatMessagesPanel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"],
            Margin = new Thickness(4, 2, 4, 2)
        });
    }

    private void UpdateUsageText()
    {
        int reqs = _host.ProviderHub.Usage.TotalRequestsToday();
        int totalTok = _host.ProviderHub.Usage.TotalTokensToday();
        decimal est = _host.ProviderHub.Usage.TotalEstimatedCostToday();
        UsageText.Text = string.Create(CultureInfo.GetCultureInfo("de-DE"),
            $"Heute (geschätzt): {reqs} Anfragen · {totalTok} / {_host.Settings.AiDailyTokenLimit} Tokens · ~${est:0.000}");
    }

    private async void OnModelProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || ModelProfileCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (Enum.TryParse(tag, out NoxModelProfile profile))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { AiModelProfile = profile });
            _host.ShowToast($"Modellprofil: {profile}");
        }
    }

    private async void OnAutoRoutingChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        await _host.UpdateSettingsAsync(_host.Settings with { AiAutoRoutingEnabled = AutoRoutingCheck.IsChecked == true });
    }

    private async void OnPersonalityProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || PersonalityProfileCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (Enum.TryParse(tag, out NoxPersonalityProfile prof))
        {
            await _host.UpdateSettingsAsync(_host.Settings with
            {
                PersonalityProfile = prof,
                PersonalityConfig = Nox.Intelligence.NoxPersonalityEngine.GetPreset(prof) with { Language = _host.Settings.Language }
            });
            _host.ShowToast($"Persönlichkeit: {Nox.Intelligence.NoxPersonalityEngine.GetDisplayName(prof)}");
        }
    }

    private void OnSpeakLastReplyClick(object sender, RoutedEventArgs e)
    {
        if (_host.VoiceSynthesizer.IsSpeaking)
        {
            _host.StopSpeaking();
            return;
        }
        ChatMessage? last = _history.LastOrDefault(m => m.Role == ChatRole.Assistant);
        if (last is null) { _host.ShowToast("Noch keine Antwort zum Vorlesen vorhanden."); return; }
        _ = _host.SpeakReplyAsync(last.Content);
    }

    private void OnOpenVoiceOverlayClick(object sender, RoutedEventArgs e) => _host.RequestVoiceOverlay();
    private void OnOpenAgentsWorkspaceClick(object sender, RoutedEventArgs e) => _host.RequestNavigate(NoxViewKind.Agents);

    private async void OnMicPushToTalkClick(object sender, RoutedEventArgs e)
    {
        if (_host.VoiceRecognizer.IsListening)
        {
            _host.VoiceRecognizer.Cancel();
            return;
        }
        _host.SetVoiceState(NoxVoiceState.Listening, "Hört zu …");
        MicBtn.IsEnabled = false;
        try
        {
            NoxVoiceTranscriptionResult res = await _host.VoiceRecognizer.RecognizeOnceAsync(
                _host.Settings.VoiceLanguage, TimeSpan.FromSeconds(8));
            if (res.Succeeded && !string.IsNullOrWhiteSpace(res.Text))
            {
                ChatInputBox.Text = res.Text;
                _host.SetVoiceState(NoxVoiceState.Processing, $"Erkannt: {res.Text}");
                await SendMessageAsync();
                _host.SetVoiceState(NoxVoiceState.Idle, "Bereit");
            }
            else
            {
                _host.SetVoiceState(NoxVoiceState.Offline, res.Message);
                _host.ShowToast(res.Message);
            }
        }
        finally
        {
            MicBtn.IsEnabled = true;
        }
    }

    private async void OnSendClick(object sender, RoutedEventArgs e) => await SendMessageAsync();
    private void OnStopClick(object sender, RoutedEventArgs e) { _activeCts?.Cancel(); _host.StopSpeaking(); }

    private async void OnChatInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) await SendMessageAsync();
    }

    private async void OnChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string prompt })
        {
            ChatInputBox.Text = prompt;
            await SendMessageAsync();
        }
    }

    private void OnClearChatClick(object sender, RoutedEventArgs e)
    {
        _activeConversationId = Guid.NewGuid().ToString("N")[..12];
        _activeConversationTitle = "Neues Gespräch";
        _history.Clear();
        ChatMessagesPanel.Children.Clear();
        AddSystemBubble("Neues Gespräch gestartet.");
    }

    private async void OnPrivacyOrNetworkChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        string? pTag = (PrivacyCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        string? nTag = (NetworkCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        if (Enum.TryParse(pTag, out NoxPrivacyMode privacy) && Enum.TryParse(nTag, out NoxNetworkMode network))
        {
            await _host.UpdateSettingsAsync(_host.Settings with { PrivacyMode = privacy, NetworkMode = network });
            ActiveAssistantInfoText.Text = $"Modus aktualisiert: {privacy} · {network}";
        }
    }

    private async void OnProviderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        await LoadSelectedProviderFieldsAsync();
    }

    private async void OnSaveProviderClick(object sender, RoutedEventArgs e)
    {
        AiProviderConfig? current = GetSelectedProvider();
        if (current is null) return;

        string endpoint = EndpointBox.Text.Trim();
        if (!InputValidator.TryValidateProviderEndpoint(endpoint, current.IsLocal, out _, out string endpointErr))
        {
            ProviderStatusText.Text = endpointErr;
            return;
        }

        string model = ModelBox.Text.Trim();
        bool enabled = ProviderEnabledCheck.IsChecked == true;
        AiProviderConfig updated = current with { BaseUrl = endpoint, DefaultModel = model, Enabled = enabled };
        List<AiProviderConfig> nextList = _host.Settings.Providers
            .Select(p => string.Equals(p.Id, current.Id, StringComparison.OrdinalIgnoreCase) ? updated : p)
            .ToList();

        if (!string.IsNullOrEmpty(ApiKeyBox.Password))
        {
            await _host.CredentialStore.SaveSecretAsync(current.CredentialKeyName, ApiKeyBox.Password);
            ApiKeyBox.Password = string.Empty;
        }

        await _host.UpdateSettingsAsync(_host.Settings with
        {
            ActiveProviderId = current.Id,
            ActiveModel = model,
            AssistantPersonality = PersonalityBox.Text.Trim(),
            Providers = nextList
        });

        await LoadSelectedProviderFieldsAsync();
        ProviderStatusText.Text = $"Gespeichert: {updated.DisplayName}.";
        _host.ShowToast($"Provider „{updated.DisplayName}“ gespeichert.");
    }

    private async void OnTestProviderClick(object sender, RoutedEventArgs e)
    {
        AiProviderConfig? current = GetSelectedProvider();
        if (current is null) return;

        AiProviderConfig probe = current with { BaseUrl = EndpointBox.Text.Trim(), DefaultModel = ModelBox.Text.Trim() };
        ProviderStatusText.Text = "Prüfe Verbindung …";
        ProviderValidationResult res = await _host.ProviderHub.ValidateProviderAsync(probe);
        ProviderStatusText.Text = $"{res.Message} (Erkannt: {res.DetectedKind})";

        DiscoveredModelsCombo.Items.Clear();
        if (res.DiscoveredModels.Count > 0)
        {
            foreach (AiModelInfo m in res.DiscoveredModels)
                DiscoveredModelsCombo.Items.Add(new ComboBoxItem { Content = m.Id, Tag = m.Id });
            DiscoveredModelsCombo.Visibility = Visibility.Visible;
        }
        else
        {
            DiscoveredModelsCombo.Visibility = Visibility.Collapsed;
        }
    }

    private void OnDiscoveredModelSelected(object sender, SelectionChangedEventArgs e)
    {
        if (DiscoveredModelsCombo.SelectedItem is ComboBoxItem { Tag: string modelId }) ModelBox.Text = modelId;
    }

    private async void OnDeleteKeyClick(object sender, RoutedEventArgs e)
    {
        AiProviderConfig? current = GetSelectedProvider();
        if (current is null) return;
        await _host.CredentialStore.DeleteSecretAsync(current.CredentialKeyName);
        await LoadSelectedProviderFieldsAsync();
        ProviderStatusText.Text = "API-Schlüssel entfernt.";
    }

    public void Dispose() => _activeCts?.Dispose();
}
