using System.Runtime.InteropServices;
using Nox.Contracts.Intelligence;
using Windows.Devices.Enumeration;
using Windows.Globalization;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechRecognition;
using Windows.Media.SpeechSynthesis;

namespace Nox.Platform.Windows;

/// <summary>
/// V6.1 Reale lokale Windows-Sprachsynthese über WinRT OneCore (z. B. Hedda, Katja, Stefan).
/// Keine Cloud-Kosten, keine externen Downloads, sofort unterbrechbar.
/// </summary>
public sealed class WindowsSpeechSynthesizer : IVoiceSynthesizer, IDisposable
{
    private readonly Lock _gate = new();
    private MediaPlayer? _player;
    private TaskCompletionSource<bool>? _activeTcs;
    private bool _disposed;

    public bool IsAvailable
    {
        get
        {
            try { return SpeechSynthesizer.AllVoices.Count > 0; }
            catch { return false; }
        }
    }

    public bool IsSpeaking { get; private set; }
    public string ProviderName => "Windows OneCore SpeechSynthesis (Lokal)";

    public IReadOnlyList<NoxVoiceInfo> GetVoices()
    {
        try
        {
            return SpeechSynthesizer.AllVoices
                .Select(v => new NoxVoiceInfo(
                    Id: v.Id,
                    DisplayName: v.DisplayName,
                    Language: v.Language,
                    Gender: v.Gender.ToString(),
                    ProviderName: "Windows OneCore",
                    IsLocal: true))
                .OrderByDescending(v => v.Language.StartsWith("de", StringComparison.OrdinalIgnoreCase))
                .ThenBy(v => v.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public async Task<NoxVoiceSynthesisResult> SpeakAsync(
        string text,
        NoxVoiceSynthesisOptions options,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new NoxVoiceSynthesisResult(false, null, "Kein Text zum Vorlesen vorhanden.");

        Stop();

        try
        {
            using var synth = new SpeechSynthesizer();
            VoiceInformation? chosen = null;
            if (!string.IsNullOrWhiteSpace(options.VoiceId))
                chosen = SpeechSynthesizer.AllVoices.FirstOrDefault(v => string.Equals(v.Id, options.VoiceId, StringComparison.OrdinalIgnoreCase));
            chosen ??= SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith(options.Language[..Math.Min(2, options.Language.Length)], StringComparison.OrdinalIgnoreCase));
            chosen ??= SpeechSynthesizer.DefaultVoice;
            if (chosen is not null) synth.Voice = chosen;

            synth.Options.SpeakingRate = Math.Clamp(options.Rate, 0.5, 2.5);
            synth.Options.AudioPitch = Math.Clamp(options.Pitch, 0.5, 1.5);
            synth.Options.AudioVolume = Math.Clamp(options.Volume, 0.0, 1.0);

            string sanitized = text.Length > 2500 ? text[..2500] : text;
            SpeechSynthesisStream stream = await synth.SynthesizeTextToStreamAsync(sanitized).AsTask(cancellationToken).ConfigureAwait(false);

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            MediaPlayer player;
            lock (_gate)
            {
                if (_disposed) return new NoxVoiceSynthesisResult(false, null, "Sprachausgabe wurde bereits beendet.");
                _player ??= new MediaPlayer();
                player = _player;
                _activeTcs = tcs;
                IsSpeaking = true;
            }

            void OnEnded(MediaPlayer mp, object args) => tcs.TrySetResult(true);
            void OnFailed(MediaPlayer mp, MediaPlayerFailedEventArgs args) => tcs.TrySetResult(false);

            player.MediaEnded += OnEnded;
            player.MediaFailed += OnFailed;

            using CancellationTokenRegistration ctr = cancellationToken.Register(() =>
            {
                Stop();
                tcs.TrySetCanceled(cancellationToken);
            });

            try
            {
                player.Volume = Math.Clamp(options.Volume, 0.0, 1.0);
                player.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
                player.Play();
                await tcs.Task.ConfigureAwait(false);
                return new NoxVoiceSynthesisResult(true, chosen?.DisplayName, $"Gesprochen mit {chosen?.DisplayName ?? "Standardstimme"}.");
            }
            catch (OperationCanceledException)
            {
                return new NoxVoiceSynthesisResult(false, chosen?.DisplayName, "Sprachausgabe unterbrochen.");
            }
            finally
            {
                player.MediaEnded -= OnEnded;
                player.MediaFailed -= OnFailed;
                lock (_gate)
                {
                    if (_activeTcs == tcs) _activeTcs = null;
                    IsSpeaking = false;
                }
                stream.Dispose();
            }
        }
        catch (Exception ex)
        {
            IsSpeaking = false;
            return new NoxVoiceSynthesisResult(false, null, $"Sprachausgabe fehlgeschlagen: {ex.Message}");
        }
    }

    public void Stop()
    {
        TaskCompletionSource<bool>? pending;
        lock (_gate)
        {
            IsSpeaking = false;
            pending = _activeTcs;
            _activeTcs = null;
            try
            {
                if (_player is not null)
                {
                    _player.Pause();
                    _player.Source = null;
                }
            }
            catch { }
        }
        pending?.TrySetResult(false);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try { _player?.Dispose(); } catch { }
            _player = null;
        }
    }
}

/// <summary>
/// V6.1 Reale Push-to-Talk-Spracherkennung über Windows.Media.SpeechRecognition.
/// Meldet Windows-Datenschutzeinstellungen (z. B. 0x80045509) ehrlich statt Transkripte zu erfinden.
/// </summary>
public sealed class WindowsSpeechRecognizer : IVoiceRecognizer, IDisposable
{
    private const int HResultPrivacyNotAccepted = unchecked((int)0x80045509);
    private const int HResultNoAudioDevice = unchecked((int)0x800455BC);
    private SpeechRecognizer? _activeRecognizer;
    private bool _disposed;

    public bool IsAvailable
    {
        get
        {
            try { return SpeechRecognizer.SupportedTopicLanguages.Count > 0; }
            catch { return false; }
        }
    }

    public bool IsListening { get; private set; }
    public string ProviderName => "Windows SpeechRecognizer (Push-to-Talk)";

    public IReadOnlyList<string> GetSupportedLanguages()
    {
        try
        {
            return SpeechRecognizer.SupportedTopicLanguages
                .Select(l => l.LanguageTag)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(l => l.StartsWith("de", StringComparison.OrdinalIgnoreCase))
                .ThenBy(l => l, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public async Task<NoxVoiceTranscriptionResult> RecognizeOnceAsync(
        string language,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (IsListening)
            return new NoxVoiceTranscriptionResult(false, "", language, true, false, "Spracherkennung läuft bereits.");

        try
        {
            string tag = string.IsNullOrWhiteSpace(language) ? "de-DE" : language;
            Language lang = SpeechRecognizer.SupportedTopicLanguages
                .FirstOrDefault(l => string.Equals(l.LanguageTag, tag, StringComparison.OrdinalIgnoreCase))
                ?? SpeechRecognizer.SupportedTopicLanguages.FirstOrDefault()
                ?? new Language("de-DE");

            using var recognizer = new SpeechRecognizer(lang);
            _activeRecognizer = recognizer;
            IsListening = true;

            recognizer.Timeouts.InitialSilenceTimeout = timeout > TimeSpan.Zero ? timeout : TimeSpan.FromSeconds(8);
            recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.8);
            recognizer.Timeouts.BabbleTimeout = TimeSpan.FromSeconds(15);

            SpeechRecognitionCompilationResult compile = await recognizer.CompileConstraintsAsync().AsTask(cancellationToken).ConfigureAwait(false);
            if (compile.Status != SpeechRecognitionResultStatus.Success)
            {
                return new NoxVoiceTranscriptionResult(false, "", lang.LanguageTag, true, false, $"Sprachmodell nicht bereit ({compile.Status}).");
            }

            SpeechRecognitionResult result = await recognizer.RecognizeAsync().AsTask(cancellationToken).ConfigureAwait(false);
            if (result.Status == SpeechRecognitionResultStatus.Success && !string.IsNullOrWhiteSpace(result.Text))
            {
                return new NoxVoiceTranscriptionResult(true, result.Text.Trim(), lang.LanguageTag, true, false, "Erkennung abgeschlossen.");
            }

            return new NoxVoiceTranscriptionResult(false, "", lang.LanguageTag, true, false,
                result.Status == SpeechRecognitionResultStatus.TimeoutExceeded
                    ? "Keine Sprache erkannt (Zeitüberschreitung)."
                    : $"Erkennung beendet ({result.Status}).");
        }
        catch (COMException ex) when (ex.HResult == HResultPrivacyNotAccepted)
        {
            return new NoxVoiceTranscriptionResult(
                false, "", language, false, RequiresPrivacySetting: true,
                "Windows-Datenschutzschalter ‚Online-Spracherkennung‘ ist deaktiviert (ms-settings:privacy-speech).");
        }
        catch (COMException ex) when (ex.HResult == HResultNoAudioDevice)
        {
            return new NoxVoiceTranscriptionResult(
                false, "", language, true, false,
                "Kein nutzbares Mikrofon gefunden.");
        }
        catch (OperationCanceledException)
        {
            return new NoxVoiceTranscriptionResult(false, "", language, true, false, "Spracheingabe abgebrochen.");
        }
        catch (Exception ex)
        {
            return new NoxVoiceTranscriptionResult(false, "", language, true, false, $"Spracherkennung nicht verfügbar: {ex.Message}");
        }
        finally
        {
            IsListening = false;
            _activeRecognizer = null;
        }
    }

    public void Cancel()
    {
        try
        {
            _ = _activeRecognizer?.StopRecognitionAsync();
        }
        catch { }
        IsListening = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Cancel();
    }
}

/// <summary>
/// Ehrlicher Wake-Word-Engine-Status für V6.1: ohne installierte lokale Wake-Word-Engine
/// (z. B. Porcupine/OpenWakeWord) erfolgt KEINE dauerhafte Audioaufzeichnung.
/// </summary>
public sealed class LocalWakeWordEngine : IWakeWordEngine
{
    public NoxWakeWordStatus Status { get; private set; } = NoxWakeWordStatus.UnavailableNoLocalEngine;
    public string ProviderName => "Keine lokale Wake-Word-Engine installiert";
    public string StatusMessage => "Push-to-Talk über Mikrofon-Button in Nox KI / Nox Voice. Keine dauerhafte Hintergrund-Aufnahme.";
    public bool SupportsContinuousLocalDetection => false;

    public Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        Status = NoxWakeWordStatus.UnavailableNoLocalEngine;
        return Task.FromResult(false);
    }

    public void Stop()
    {
        Status = NoxWakeWordStatus.Disabled;
    }
}

/// <summary>
/// Enumeriert reale Windows-Audioeingabe- und -ausgabegeräte (keine simulierten Einträge).
/// </summary>
public static class WindowsAudioEndpointCatalog
{
    public static async Task<IReadOnlyList<NoxAudioEndpointInfo>> GetEndpointsAsync()
    {
        List<NoxAudioEndpointInfo> list = [];
        try
        {
            DeviceInformationCollection inputs = await DeviceInformation.FindAllAsync(DeviceClass.AudioCapture);
            foreach (DeviceInformation d in inputs)
                list.Add(new NoxAudioEndpointInfo(d.Id, d.Name, IsInput: true, IsDefault: d.IsDefault));

            DeviceInformationCollection outputs = await DeviceInformation.FindAllAsync(DeviceClass.AudioRender);
            foreach (DeviceInformation d in outputs)
                list.Add(new NoxAudioEndpointInfo(d.Id, d.Name, IsInput: false, IsDefault: d.IsDefault));
        }
        catch { }
        return list;
    }
}
