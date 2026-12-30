using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Desktop.Services;
using Windows.UI;

namespace Nox.Desktop.Views;

public sealed partial class NotesView : UserControl
{
    private readonly NoxAppHost _host;
    private readonly string _notesDir;
    private string? _activeFilePath;
    private bool _suppressDirty;
    private readonly DispatcherTimer _autosaveTimer;

    public NotesView(NoxAppHost host)
    {
        _host = host;
        InitializeComponent();
        _notesDir = Path.Combine(_host.Paths.DataDirectory, "notes");
        Directory.CreateDirectory(_notesDir);

        _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _autosaveTimer.Tick += (_, _) => { _autosaveTimer.Stop(); SaveActiveNote(silent: true); };

        RefreshList();
        string? first = Directory.EnumerateFiles(_notesDir, "*.md").Concat(Directory.EnumerateFiles(_notesDir, "*.txt")).FirstOrDefault();
        if (first is not null) LoadFile(first);
        else CreateNewNote();
    }

    public void OpenExternalFile(string path)
    {
        if (File.Exists(path)) LoadFile(path);
    }

    private void RefreshList()
    {
        NotesListPanel.Children.Clear();
        List<string> files = Directory.EnumerateFiles(_notesDir)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".md" or ".txt")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();

        foreach (string f in files)
        {
            bool active = string.Equals(f, _activeFilePath, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(9, 6, 9, 6),
                CornerRadius = new CornerRadius(9),
                Background = active ? new SolidColorBrush(Color.FromArgb(62, 118, 184, 255)) : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = new TextBlock { Text = Path.GetFileNameWithoutExtension(f), FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis }
            };
            btn.Click += (_, _) => LoadFile(f);
            NotesListPanel.Children.Add(btn);
        }
    }

    private void LoadFile(string path)
    {
        try
        {
            _suppressDirty = true;
            _activeFilePath = path;
            NoteTitleBox.Text = Path.GetFileNameWithoutExtension(path);
            NoteBodyBox.Text = File.ReadAllText(path);
            NoteStatusText.Text = $"Geöffnet: {path}";
            RefreshList();
        }
        catch (Exception ex) { NoteStatusText.Text = $"Lesefehler: {ex.Message}"; }
        finally { _suppressDirty = false; }
    }

    private void CreateNewNote()
    {
        string name = $"Notiz-{DateTime.Now:yyyyMMdd-HHmmss}.md";
        string full = Path.Combine(_notesDir, name);
        File.WriteAllText(full, "# Neue Notiz\n\n");
        LoadFile(full);
    }

    private void SaveActiveNote(bool silent)
    {
        if (string.IsNullOrWhiteSpace(_activeFilePath)) return;
        try
        {
            File.WriteAllText(_activeFilePath, NoteBodyBox.Text ?? string.Empty);
            NoteStatusText.Text = $"Gespeichert um {DateTime.Now:HH:mm:ss} · {Path.GetFileName(_activeFilePath)}";
            if (!silent) _host.ShowToast("Notiz gespeichert.");
            RefreshList();
        }
        catch (Exception ex) { NoteStatusText.Text = $"Speicherfehler: {ex.Message}"; }
    }

    private void OnNewNoteClick(object sender, RoutedEventArgs e) => CreateNewNote();
    private void OnSaveClick(object sender, RoutedEventArgs e) => SaveActiveNote(silent: false);

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_activeFilePath is null || !File.Exists(_activeFilePath)) return;
        File.Delete(_activeFilePath);
        _activeFilePath = null;
        RefreshList();
        NoteTitleBox.Text = "";
        NoteBodyBox.Text = "";
        NoteStatusText.Text = "Notiz gelöscht.";
    }

    private void OnContentChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressDirty) return;
        _autosaveTimer.Stop();
        _autosaveTimer.Start();
    }

    private void OnOpenStandaloneClick(object sender, RoutedEventArgs e)
    {
        if (!NoxAppHost.TryStartNoxNotesApp(out string err)) _host.ShowToast(err);
    }
}
