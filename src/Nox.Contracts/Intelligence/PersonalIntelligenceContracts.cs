namespace Nox.Contracts.Intelligence;

public enum NoxVoiceState
{
    Idle = 0,
    Listening = 1,
    Processing = 2,
    Speaking = 3,
    Executing = 4,
    ConfirmationRequired = 5,
    Error = 6,
    Offline = 7
}

public enum NoxPersonalityProfile
{
    Standard = 0,
    Professional = 1,
    Developer = 2,
    Casual = 3,
    Concise = 4,
    Research = 5,
    Custom = 6
}

public enum NoxAnswerLength
{
    Short = 0,
    Balanced = 1,
    Detailed = 2
}

public enum NoxWakeWordStatus
{
    Disabled = 0,
    UnavailableNoLocalEngine = 1,
    Listening = 2,
    Error = 3
}

public sealed record NoxPersonalityConfig(
    NoxPersonalityProfile Profile = NoxPersonalityProfile.Standard,
    NoxAnswerLength AnswerLength = NoxAnswerLength.Balanced,
    double Formality = 0.6,
    double TechnicalDepth = 0.6,
    double Humor = 0.15,
    double Proactivity = 0.35,
    string Language = "de-DE",
    string StyleNote = "Ausgewogen, ruhig, präzise und natürlich.",
    string? CustomInstructions = null);

public sealed record NoxCapabilityInfo(
    string Id,
    string DisplayName,
    string Category,
    bool IsAvailable,
    bool RequiresInternet,
    bool RequiresPaidApi,
    string Detail);

public sealed record NoxIdentitySnapshot(
    string Name,
    string Owner,
    string ProductRole,
    string PlatformBase,
    string AppVersion,
    string ActiveProviderId,
    string ActiveProviderName,
    string ActiveModel,
    bool IsLocalProvider,
    NoxPrivacyMode PrivacyMode,
    NoxNetworkMode NetworkMode,
    IReadOnlyList<string> RegisteredApps,
    IReadOnlyList<string> RegisteredTools,
    IReadOnlyList<string> ConnectedDevices,
    IReadOnlyList<NoxCapabilityInfo> Capabilities);

public sealed record NoxVoiceInfo(
    string Id,
    string DisplayName,
    string Language,
    string Gender,
    string ProviderName,
    bool IsLocal);

public sealed record NoxAudioEndpointInfo(
    string Id,
    string Name,
    bool IsInput,
    bool IsDefault);

public sealed record NoxVoiceSynthesisOptions(
    string? VoiceId = null,
    double Rate = 1.0,
    double Pitch = 1.0,
    double Volume = 0.85,
    string Language = "de-DE");

public sealed record NoxVoiceSynthesisResult(
    bool Succeeded,
    string? VoiceUsed,
    string Message);

public sealed record NoxVoiceTranscriptionResult(
    bool Succeeded,
    string Text,
    string Language,
    bool UsedLocalEngine,
    bool RequiresPrivacySetting,
    string Message);

public sealed record NoxUserProfile(
    string DisplayName = "User",
    string PreferredLanguage = "de-DE",
    NoxPersonalityProfile PreferredPersonality = NoxPersonalityProfile.Standard,
    string? PreferredVoiceId = null,
    NoxModelProfile PreferredModelProfile = NoxModelProfile.NoxBalanced,
    NoxWorkspaceKind PreferredWorkspace = NoxWorkspaceKind.Desktop,
    bool GamingAutoNotify = true,
    bool ProactiveEnabled = true,
    int QuietHoursStartHour = 22,
    int QuietHoursEndHour = 7,
    bool TemporaryChatDefault = false,
    string? ActiveProjectId = null);

public sealed record NoxProactiveHint(
    string Id,
    string Category,
    string Title,
    string Message,
    int Priority,
    DateTimeOffset CreatedAtUtc,
    string? SuggestedAction = null);

public sealed record NoxVisionRequest(
    string ImagePath,
    string Prompt,
    string SourceLabel,
    bool ExplicitlyConfirmedByUser);

public sealed record NoxVisionValidationResult(
    bool Allowed,
    string Reason,
    bool ActiveModelSupportsVision);

public interface IVoiceSynthesizer
{
    bool IsAvailable { get; }
    bool IsSpeaking { get; }
    string ProviderName { get; }
    IReadOnlyList<NoxVoiceInfo> GetVoices();
    Task<NoxVoiceSynthesisResult> SpeakAsync(string text, NoxVoiceSynthesisOptions options, CancellationToken cancellationToken = default);
    void Stop();
}

public interface IVoiceRecognizer
{
    bool IsAvailable { get; }
    bool IsListening { get; }
    string ProviderName { get; }
    IReadOnlyList<string> GetSupportedLanguages();
    Task<NoxVoiceTranscriptionResult> RecognizeOnceAsync(string language, TimeSpan timeout, CancellationToken cancellationToken = default);
    void Cancel();
}

public interface IWakeWordEngine
{
    NoxWakeWordStatus Status { get; }
    string ProviderName { get; }
    string StatusMessage { get; }
    bool SupportsContinuousLocalDetection { get; }
    Task<bool> StartAsync(CancellationToken cancellationToken = default);
    void Stop();
}
