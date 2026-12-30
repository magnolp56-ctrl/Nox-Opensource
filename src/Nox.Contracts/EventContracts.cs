namespace Nox.Contracts.Events;

public enum NotificationSeverity
{
    Info = 0,
    Success = 1,
    Warning = 2,
    Error = 3,
    Gaming = 4
}

public sealed record NoxEvent(
    string Topic,
    string Source,
    string? Payload = null,
    DateTimeOffset? TimestampUtc = null)
{
    public DateTimeOffset OccurredAtUtc { get; init; } = TimestampUtc ?? DateTimeOffset.UtcNow;
}

public sealed record NoxNotification(
    string Id,
    string Title,
    string Message,
    NotificationSeverity Severity,
    string Source,
    DateTimeOffset TimestampUtc,
    bool IsRead = false,
    string? ActionTag = null);

public sealed record NoxModuleDescriptor(
    string ModuleId,
    string DisplayName,
    string Version,
    string ContractVersion,
    FeatureStatus Status,
    string HealthMessage,
    bool IsCore = false);

public interface INoxEventBus
{
    IDisposable Subscribe(string topicPrefix, Action<NoxEvent> handler);
    void Publish(NoxEvent evt);
}

public interface INotificationCenter
{
    event Action? Changed;
    int UnreadCount { get; }
    IReadOnlyList<NoxNotification> GetAll();
    NoxNotification Push(string title, string message, NotificationSeverity severity, string source, string? actionTag = null);
    void MarkAllRead();
    void Remove(string id);
    void Clear();
}

public interface IModuleRegistry
{
    void Register(NoxModuleDescriptor descriptor);
    void UpdateHealth(string moduleId, FeatureStatus status, string message);
    IReadOnlyList<NoxModuleDescriptor> GetModules();
}
