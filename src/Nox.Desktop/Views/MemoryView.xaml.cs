using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts.Memory;
using Nox.Contracts.Security;
using Nox.Desktop.Services;
using Nox.Intelligence;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class MemoryView : UserControl
{
    private readonly NoxAppHost _host;
    private bool _loading;
    private string? _editingMemoryId;

    public MemoryView(NoxAppHost host)
    {
        InitializeComponent();
        _host = host;
        TaskRuntimeNoteText.Text = NoxTaskEngine.RuntimeScopeNote;
    }

    public async Task RefreshAsync()
    {
        _loading = true;
        MemoryEnabledToggle.IsOn = _host.Settings.MemoryEnabled;
        AutoSaveToggle.IsOn = _host.Settings.MemoryAutoSave;
        TempDefaultToggle.IsOn = _host.Settings.TemporaryChatDefault;
        _loading = false;

        await RenderProjectsAsync();
        await RenderMemoriesAsync();
        await RenderTasksAsync();
        RenderAuditLog();
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab }) return;
        MemoriesPane.Visibility = tab == "memories" ? Visibility.Visible : Visibility.Collapsed;
        TasksPane.Visibility = tab == "tasks" ? Visibility.Visible : Visibility.Collapsed;
        ProjectsPane.Visibility = tab == "projects" ? Visibility.Visible : Visibility.Collapsed;
        AuditPane.Visibility = tab == "audit" ? Visibility.Visible : Visibility.Collapsed;

        TabMemoriesBtn.Style = (Style)Application.Current.Resources[tab == "memories" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabTasksBtn.Style = (Style)Application.Current.Resources[tab == "tasks" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabProjectsBtn.Style = (Style)Application.Current.Resources[tab == "projects" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        TabAuditBtn.Style = (Style)Application.Current.Resources[tab == "audit" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
    }

    private async Task RenderMemoriesAsync()
    {
        string? query = string.IsNullOrWhiteSpace(FilterBox.Text) ? null : FilterBox.Text.Trim();
        IReadOnlyList<MemoryItem> items = await _host.MemoryStore.GetMemoriesAsync(query);
        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Concat(
                (await _host.MemoryStore.GetMemoriesAsync())
                .Where(m => !items.Any(i => i.Id == m.Id) &&
                            (m.Source.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                             (m.ProjectId?.Contains(query, StringComparison.OrdinalIgnoreCase) == true))))
                .ToList();
        }

        MemoryListPanel.Children.Clear();
        if (items.Count == 0)
        {
            MemoryListPanel.Children.Add(new TextBlock
            {
                Text = "Keine gespeicherten Gedächtniseinträge vorhanden.",
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            return;
        }

        foreach (MemoryItem item in items)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(145, 22, 25, 33)),
                BorderBrush = (Brush)Application.Current.Resources["NoxRimBorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };

            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { Spacing = 3 };
            sp.Children.Add(new TextBlock
            {
                Text = $"{item.Title}  [{item.Category}]  ({item.Sensitivity}){(item.IsEncrypted ? " · DPAPI" : "")}",
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            });
            sp.Children.Add(new TextBlock
            {
                Text = item.Content,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
            });
            string projLabel = string.IsNullOrWhiteSpace(item.ProjectId) ? "Global" : item.ProjectId;
            sp.Children.Add(new TextBlock
            {
                Text = $"Quelle: {item.Source} · Projekt: {projLabel} · Vertrauen: {item.Confidence} · Erstellt: {item.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm} · Aktualisiert: {item.UpdatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}",
                FontSize = 10.5,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"],
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(sp, 0);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var edit = new Button
            {
                Content = "Bearbeiten",
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
                Padding = new Thickness(9, 4, 9, 4),
                FontSize = 11
            };
            edit.Click += (_, _) =>
            {
                _editingMemoryId = item.Id;
                TitleBox.Text = item.Title;
                ContentBox.Text = item.Content;
                SaveMemoryBtn.Content = "Aktualisieren";
                CancelEditMemoryBtn.Visibility = Visibility.Visible;
            };
            var del = new Button
            {
                Content = "Löschen",
                Style = (Style)Application.Current.Resources["NoxPillButtonStyle"],
                Padding = new Thickness(9, 4, 9, 4),
                FontSize = 11
            };
            del.Click += async (_, _) =>
            {
                await _host.MemoryStore.DeleteMemoryAsync(item.Id);
                await RenderMemoriesAsync();
                ShowNotice(NoxMemoryIntelligence.BuildDeletionNotice());
            };
            btns.Children.Add(edit);
            btns.Children.Add(del);
            Grid.SetColumn(btns, 1);

            grid.Children.Add(sp);
            grid.Children.Add(btns);
            card.Child = grid;
            MemoryListPanel.Children.Add(card);
        }
    }

    private async Task RenderTasksAsync()
    {
        IReadOnlyList<NoxTaskItem> tasks = await _host.MemoryStore.GetTasksAsync(includeCompleted: true);
        TasksListPanel.Children.Clear();
        if (tasks.Count == 0)
        {
            TasksListPanel.Children.Add(new TextBlock
            {
                Text = "Noch keine Aufgaben oder Erinnerungen angelegt.",
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (NoxTaskItem t in tasks)
        {
            bool isDue = !t.IsCompleted && (t.SnoozedUntilUtc ?? t.DueAtUtc) is { } d && d <= now;
            var card = new Border
            {
                Background = new SolidColorBrush(isDue ? Color.FromArgb(80, 139, 117, 255) : Color.FromArgb(145, 22, 25, 33)),
                BorderBrush = isDue ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"] : (Brush)Application.Current.Resources["NoxRimBorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 9, 12, 9)
            };

            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { Spacing = 2 };
            string status = t.IsCompleted ? "[Erledigt] " : isDue ? "[FÄLLIG] " : "";
            sp.Children.Add(new TextBlock
            {
                Text = $"{status}{t.Title}  ·  {t.Priority}{(t.Recurrence != NoxTaskRecurrence.None ? $" · {t.Recurrence}" : "")}",
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"]
            });
            string dueTxt = t.DueAtUtc.HasValue ? $"Fällig: {t.DueAtUtc.Value.ToLocalTime():dd.MM.yyyy HH:mm}" : "Ohne Frist";
            string projTxt = string.IsNullOrWhiteSpace(t.ProjectId) ? "" : $" · Projekt: {t.ProjectId}";
            sp.Children.Add(new TextBlock
            {
                Text = $"{dueTxt}{projTxt}{(string.IsNullOrWhiteSpace(t.Notes) ? "" : $" · {t.Notes}")}",
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"]
            });
            Grid.SetColumn(sp, 0);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            if (!t.IsCompleted)
            {
                var doneBtn = new Button { Content = "Erledigt", Style = (Style)Application.Current.Resources["NoxPrimaryButtonStyle"], Padding = new Thickness(9, 4, 9, 4), FontSize = 11 };
                doneBtn.Click += async (_, _) =>
                {
                    await _host.MemoryStore.UpsertTaskAsync(NoxTaskEngine.CompleteTask(t, DateTimeOffset.UtcNow));
                    await RenderTasksAsync();
                    _host.ShowToast(t.Recurrence == NoxTaskRecurrence.None ? "Aufgabe abgeschlossen." : "Wiederkehrende Erinnerung weitergesetzt.");
                };
                var snoozeBtn = new Button { Content = "+1 Std.", Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(9, 4, 9, 4), FontSize = 11 };
                snoozeBtn.Click += async (_, _) =>
                {
                    await _host.MemoryStore.UpsertTaskAsync(NoxTaskEngine.Snooze(t, TimeSpan.FromHours(1), DateTimeOffset.UtcNow));
                    await RenderTasksAsync();
                    _host.ShowToast("Erinnerung um 1 Stunde verschoben.");
                };
                btns.Children.Add(doneBtn);
                btns.Children.Add(snoozeBtn);
            }
            var delBtn = new Button { Content = "Löschen", Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(9, 4, 9, 4), FontSize = 11 };
            delBtn.Click += async (_, _) =>
            {
                await _host.MemoryStore.DeleteTaskAsync(t.Id);
                await RenderTasksAsync();
            };
            btns.Children.Add(delBtn);
            Grid.SetColumn(btns, 1);

            grid.Children.Add(sp);
            grid.Children.Add(btns);
            card.Child = grid;
            TasksListPanel.Children.Add(card);
        }
    }

    private async Task RenderProjectsAsync()
    {
        IReadOnlyList<NoxProjectRecord> projects = await _host.MemoryStore.GetProjectsAsync();
        ActiveProjectBannerText.Text = string.IsNullOrWhiteSpace(_host.Settings.ActiveProjectId)
            ? "Aktives Projekt: Global (alle globalen Einträge; fremde Projekte werden strikt getrennt)"
            : $"Aktives Projekt: {_host.Settings.ActiveProjectId} (Memory Retrieval filtert auf dieses Projekt + globale Einträge)";

        MemoryProjectCombo.Items.Clear();
        MemoryProjectCombo.Items.Add(new ComboBoxItem { Content = "Global", Tag = "" });
        foreach (NoxProjectRecord p in projects)
        {
            var item = new ComboBoxItem { Content = p.Name, Tag = p.Id };
            MemoryProjectCombo.Items.Add(item);
            if (string.Equals(p.Id, _host.Settings.ActiveProjectId, StringComparison.OrdinalIgnoreCase))
                MemoryProjectCombo.SelectedItem = item;
        }
        if (MemoryProjectCombo.SelectedIndex < 0) MemoryProjectCombo.SelectedIndex = 0;

        ProjectsListPanel.Children.Clear();
        if (projects.Count == 0)
        {
            ProjectsListPanel.Children.Add(new TextBlock
            {
                Text = "Noch keine Projekte registriert (z. B. ‚Nox‘, ‚Roblox-Spiel‘).",
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            return;
        }

        foreach (NoxProjectRecord p in projects)
        {
            bool active = string.Equals(p.Id, _host.Settings.ActiveProjectId, StringComparison.OrdinalIgnoreCase);
            var card = new Border
            {
                Background = new SolidColorBrush(active ? Color.FromArgb(72, 67, 140, 255) : Color.FromArgb(145, 22, 25, 33)),
                BorderBrush = active ? (Brush)Application.Current.Resources["NoxIceBlueBrush"] : (Brush)Application.Current.Resources["NoxRimBorderBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };

            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock { Text = $"{p.Name}  ·  Phase: {p.CurrentPhase}{(active ? " (Aktiv)" : "")}", FontSize = 13.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["NoxTextPrimaryBrush"] });
            sp.Children.Add(new TextBlock { Text = p.Description, FontSize = 12, Foreground = (Brush)Application.Current.Resources["NoxTextSecondaryBrush"], TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrWhiteSpace(p.AuthorizedFolder))
                sp.Children.Add(new TextBlock { Text = $"Ordner: {p.AuthorizedFolder}", FontSize = 11, Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"] });
            Grid.SetColumn(sp, 0);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var actBtn = new Button { Content = active ? "Aktiv" : "Aktivieren", Style = (Style)Application.Current.Resources[active ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"], Padding = new Thickness(10, 4, 10, 4), FontSize = 11 };
            actBtn.Click += async (_, _) =>
            {
                await _host.UpdateSettingsAsync(_host.Settings with { ActiveProjectId = p.Id });
                await RenderProjectsAsync();
                _host.ShowToast($"Aktives Projekt: {p.Name}");
            };
            var delBtn = new Button { Content = "Löschen", Style = (Style)Application.Current.Resources["NoxPillButtonStyle"], Padding = new Thickness(9, 4, 9, 4), FontSize = 11 };
            delBtn.Click += async (_, _) =>
            {
                await _host.MemoryStore.DeleteProjectAsync(p.Id);
                if (active) await _host.UpdateSettingsAsync(_host.Settings with { ActiveProjectId = null });
                await RenderProjectsAsync();
            };
            btns.Children.Add(actBtn);
            btns.Children.Add(delBtn);
            Grid.SetColumn(btns, 1);

            grid.Children.Add(sp);
            grid.Children.Add(btns);
            card.Child = grid;
            ProjectsListPanel.Children.Add(card);
        }
    }

    private void RenderAuditLog()
    {
        IReadOnlyList<AuditEntry> entries = _host.PermissionBroker.GetRecentAuditEntries(60);
        AuditListPanel.Children.Clear();

        if (entries.Count == 0)
        {
            AuditListPanel.Children.Add(new TextBlock
            {
                Text = "Noch keine Berechtigungsprüfungen aufgezeichnet.",
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            return;
        }

        foreach (AuditEntry e in entries)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(120, 20, 22, 30)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 10, 8)
            };
            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock
            {
                Text = $"{(e.Allowed ? "✓" : "✕")} {e.ActionId} ({e.Level})",
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = e.Allowed
                    ? (Brush)Application.Current.Resources["NoxSuccessBrush"]
                    : (Brush)Application.Current.Resources["NoxWarningBrush"]
            });
            sp.Children.Add(new TextBlock
            {
                Text = $"{e.TimestampUtc.ToLocalTime():HH:mm:ss} · {e.Detail}",
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)Application.Current.Resources["NoxTextMutedBrush"]
            });
            card.Child = sp;
            AuditListPanel.Children.Add(card);
        }
    }

    private void ShowNotice(string text)
    {
        MemoryNoticeText.Text = text;
        MemoryNoticeText.Visibility = Visibility.Visible;
        _host.ShowToast(text.Length > 85 ? text[..85] + "…" : text);
    }

    private async void OnAddOrUpdateMemoryClick(object sender, RoutedEventArgs e)
    {
        string title = TitleBox.Text.Trim();
        string content = ContentBox.Text.Trim();

        if (!NoxMemoryIntelligence.CanStoreAsMemory(title, content, isUntrustedSource: false, out string reject))
        {
            ShowNotice(reject);
            return;
        }

        if (!Enum.TryParse((CategoryCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out MemoryCategory cat))
            cat = MemoryCategory.Note;
        if (!Enum.TryParse((SensitivityCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out MemorySensitivity sens))
            sens = MemorySensitivity.Normal;
        string? projId = (MemoryProjectCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(projId)) projId = null;

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var item = new MemoryItem(
            Id: _editingMemoryId ?? Guid.NewGuid().ToString("N")[..12],
            Category: cat,
            Title: title,
            Content: content,
            IsEncrypted: _host.Settings.EncryptSensitiveMemory || sens == MemorySensitivity.Sensitive,
            CreatedAtUtc: now,
            UpdatedAtUtc: now,
            Source: "user",
            ProjectId: projId,
            Sensitivity: sens,
            Confidence: MemoryConfidence.Confirmed);

        await _host.MemoryStore.UpsertMemoryAsync(item);
        _editingMemoryId = null;
        SaveMemoryBtn.Content = "Speichern";
        CancelEditMemoryBtn.Visibility = Visibility.Collapsed;
        TitleBox.Text = string.Empty;
        ContentBox.Text = string.Empty;
        MemoryNoticeText.Visibility = Visibility.Collapsed;
        await RenderMemoriesAsync();
        _host.ShowToast("Gedächtniseintrag lokal gespeichert.");
    }

    private void OnCancelEditMemoryClick(object sender, RoutedEventArgs e)
    {
        _editingMemoryId = null;
        SaveMemoryBtn.Content = "Speichern";
        CancelEditMemoryBtn.Visibility = Visibility.Collapsed;
        TitleBox.Text = string.Empty;
        ContentBox.Text = string.Empty;
    }

    private async void OnAddTaskClick(object sender, RoutedEventArgs e)
    {
        string title = TaskTitleBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) { _host.ShowToast("Bitte Aufgabentitel eingeben."); return; }

        if (!Enum.TryParse((TaskPriorityCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out NoxTaskPriority prio))
            prio = NoxTaskPriority.Normal;
        if (!Enum.TryParse((TaskRecurrenceCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out NoxTaskRecurrence rec))
            rec = NoxTaskRecurrence.None;

        DateTimeOffset? dueUtc = null;
        string dueRaw = TaskDueBox.Text.Trim();
        if (dueRaw.StartsWith('+') && int.TryParse(dueRaw[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mins))
            dueUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(mins, 1, 525600));
        else if (DateTimeOffset.TryParse(dueRaw, CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.AssumeLocal, out DateTimeOffset parsed))
            dueUtc = parsed.ToUniversalTime();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        await _host.MemoryStore.UpsertTaskAsync(new NoxTaskItem(
            Guid.NewGuid().ToString("N")[..12], title, TaskNotesBox.Text.Trim(),
            _host.Settings.ActiveProjectId, prio, dueUtc, rec, false, now, now, IsReminder: TaskIsReminderCheck.IsChecked == true));

        TaskTitleBox.Text = string.Empty;
        TaskNotesBox.Text = string.Empty;
        TaskDueBox.Text = string.Empty;
        await RenderTasksAsync();
        _host.ShowToast("Aufgabe/Erinnerung lokal gespeichert.");
    }

    private async void OnAddProjectClick(object sender, RoutedEventArgs e)
    {
        string name = ProjNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name)) { _host.ShowToast("Bitte Projektnamen eingeben."); return; }
        string id = name.ToLowerInvariant().Replace(' ', '-');
        string? folder = string.IsNullOrWhiteSpace(ProjFolderBox.Text) ? null : ProjFolderBox.Text.Trim();

        await _host.MemoryStore.UpsertProjectAsync(new NoxProjectRecord(
            id, name, ProjDescBox.Text.Trim(), folder, "",
            string.IsNullOrWhiteSpace(ProjPhaseBox.Text) ? "Aktiv" : ProjPhaseBox.Text.Trim(),
            "", "", "", DateTimeOffset.UtcNow));

        ProjNameBox.Text = "";
        ProjDescBox.Text = "";
        ProjPhaseBox.Text = "";
        ProjFolderBox.Text = "";
        await RenderProjectsAsync();
        _host.ShowToast($"Projekt „{name}“ gespeichert.");
    }

    private async void OnClearActiveProjectClick(object sender, RoutedEventArgs e)
    {
        await _host.UpdateSettingsAsync(_host.Settings with { ActiveProjectId = null });
        await RenderProjectsAsync();
    }

    private async void OnExportMemoryClick(object sender, RoutedEventArgs e)
    {
        string json = await _host.MemoryStore.ExportAllJsonAsync();
        _host.Paths.EnsureDirectories();
        string path = Path.Combine(_host.Paths.BackupsDirectory, $"nox-memory-export-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
        await File.WriteAllTextAsync(path, json);
        _host.ShowToast($"Export gespeichert: {Path.GetFileName(path)}");
    }

    private async void OnClearMemoriesClick(object sender, RoutedEventArgs e)
    {
        await _host.MemoryStore.ClearAllMemoriesAsync();
        await RenderMemoriesAsync();
        ShowNotice(NoxMemoryIntelligence.BuildDeletionNotice());
    }

    private async void OnMemoryToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        await _host.UpdateSettingsAsync(_host.Settings with { MemoryEnabled = MemoryEnabledToggle.IsOn });
        _host.ShowToast(MemoryEnabledToggle.IsOn ? "Lokales Gedächtnis aktiviert." : "Lokales Gedächtnis deaktiviert.");
    }

    private async void OnAutoSaveToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        await _host.UpdateSettingsAsync(_host.Settings with { MemoryAutoSave = AutoSaveToggle.IsOn });
    }

    private async void OnTempDefaultToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        await _host.UpdateSettingsAsync(_host.Settings with { TemporaryChatDefault = TempDefaultToggle.IsOn });
    }

    private async void OnFilterChanged(object sender, TextChangedEventArgs e) => await RenderMemoriesAsync();
    private void OnRefreshAuditClick(object sender, RoutedEventArgs e) => RenderAuditLog();
}
