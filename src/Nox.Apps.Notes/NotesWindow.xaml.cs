using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nox.Contracts;
using Nox.Design;
using Nox.SDK;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace Nox.Apps.Notes;

public sealed partial class NotesWindow : Window
{
    private readonly NoxSdkClient _sdk;
    private readonly NoxNotesStore _store;
    private readonly NoxGlassController _glass;
    private string _activeNoteId = string.Empty;
    private bool _activePinned;

    public NotesWindow(NoxSdkClient sdk)
    {
        InitializeComponent();
        _sdk = sdk;
        _store = new NoxNotesStore(sdk);

        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        Microsoft.UI.WindowId winId = Win32Interop.GetWindowIdFromWindow(hwnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(winId);
        appWindow.Resize(new SizeInt32(1040, 680));

        _glass = new NoxGlassController(this);
        _glass.Apply(NoxVisualMode.Premium, reducedMotion: false);
        StorageHintText.Text = _sdk.AppDataDirectory;
        Closed += (_, _) => _glass.Dispose();

        RenderList();
        NoxNoteDocument? first = _store.GetAll().FirstOrDefault();
        if (first is not null)
        {
            LoadNote(first);
        }
    }

    private void RenderList()
    {
        NotesListPanel.Children.Clear();
        IReadOnlyList<NoxNoteDocument> notes = _store.GetAll(SearchBox.Text.Trim());

        foreach (NoxNoteDocument note in notes)
        {
            bool selected = string.Equals(note.Id, _activeNoteId, StringComparison.Ordinal);
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 10, 8),
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(65, 149, 107, 255))
                    : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = selected
                    ? (Brush)Application.Current.Resources["NoxVioletEdgeBrush"]
                    : new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(1),
                Content = $"{(note.IsPinned ? "★ " : "")}{note.Title}"
            };
            btn.Click += (_, _) => LoadNote(note);
            NotesListPanel.Children.Add(btn);
        }
    }

    private void LoadNote(NoxNoteDocument note)
    {
        _activeNoteId = note.Id;
        _activePinned = note.IsPinned;
        TitleBox.Text = note.Title;
        TagBox.Text = note.Tag;
        BodyBox.Text = note.Body;
        PinButton.Content = _activePinned ? "Lösen" : "Anheften";
        UpdateWordStats(note.Body);
        RenderList();
    }

    private void UpdateWordStats(string text)
    {
        int words = string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;
        StatusText.Text = $"Lokal gespeichert über Nox SDK · {words} Wörter · {text.Length} Zeichen";
    }

    private void OnNewNoteClick(object sender, RoutedEventArgs e)
    {
        var fresh = new NoxNoteDocument(Guid.NewGuid().ToString("N")[..10], "Neue Notiz", string.Empty, "Allgemein", false, DateTimeOffset.UtcNow);
        _store.Upsert(fresh);
        LoadNote(fresh);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_activeNoteId)) _activeNoteId = Guid.NewGuid().ToString("N")[..10];
        string title = string.IsNullOrWhiteSpace(TitleBox.Text) ? "Ohne Titel" : TitleBox.Text.Trim();
        var updated = new NoxNoteDocument(_activeNoteId, title, BodyBox.Text, TagBox.Text.Trim(), _activePinned, DateTimeOffset.UtcNow);
        _store.Upsert(updated);
        UpdateWordStats(BodyBox.Text);
        RenderList();
    }

    private void OnPinClick(object sender, RoutedEventArgs e)
    {
        _activePinned = !_activePinned;
        PinButton.Content = _activePinned ? "Lösen" : "Anheften";
        OnSaveClick(sender, e);
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_activeNoteId)) return;
        _store.Delete(_activeNoteId);
        NoxNoteDocument? next = _store.GetAll().FirstOrDefault();
        if (next is not null) LoadNote(next);
        else
        {
            _activeNoteId = string.Empty;
            TitleBox.Text = string.Empty;
            BodyBox.Text = string.Empty;
            TagBox.Text = string.Empty;
            RenderList();
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => RenderList();
}
