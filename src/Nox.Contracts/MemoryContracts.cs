namespace Nox.Contracts.Memory;

public enum MemoryCategory
{
    Preference,
    Project,
    Task,
    Reminder,
    Knowledge,
    Note,
    Working,
    Conversation,
    Device,
    Procedural
}

public enum MemorySensitivity
{
    Normal = 0,
    Personal = 1,
    Sensitive = 2
}

public enum MemoryConfidence
{
    Confirmed = 0,
    Inferred = 1,
    Unverified = 2
}

public sealed record MemoryItem(
    string Id,
    MemoryCategory Category,
    string Title,
    string Content,
    bool IsEncrypted,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string Source = "user",
    string? ProjectId = null,
    MemorySensitivity Sensitivity = MemorySensitivity.Normal,
    MemoryConfidence Confidence = MemoryConfidence.Confirmed,
    DateTimeOffset? ExpiresAtUtc = null);

public enum NoxTaskPriority
{
    Low = 0,
    Normal = 1,
    High = 2
}

public enum NoxTaskRecurrence
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public sealed record NoxTaskItem(
    string Id,
    string Title,
    string? Notes,
    string? ProjectId,
    NoxTaskPriority Priority,
    DateTimeOffset? DueAtUtc,
    NoxTaskRecurrence Recurrence,
    bool IsCompleted,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? SnoozedUntilUtc = null,
    bool IsReminder = false);

public sealed record NoxProjectRecord(
    string Id,
    string Name,
    string Description,
    string? AuthorizedFolder,
    string ArchitectureNote,
    string CurrentPhase,
    string OpenTasksSummary,
    string KnownIssuesSummary,
    string PreferredTools,
    DateTimeOffset UpdatedAtUtc);

public sealed record ConversationSummary(
    string Id,
    string Title,
    string ProviderId,
    string Model,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record StoredChatMessage(
    string Id,
    string ConversationId,
    string Role,
    string Content,
    DateTimeOffset TimestampUtc);

public sealed record AppFavoriteEntry(
    string AppId,
    string DisplayName,
    string LaunchTarget,
    int SortOrder,
    DateTimeOffset PinnedAtUtc);

public sealed record AppRecentEntry(
    string AppId,
    string DisplayName,
    string LaunchTarget,
    DateTimeOffset LastLaunchedUtc,
    int LaunchCount);

public interface IMemoryStore
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MemoryItem>> GetMemoriesAsync(string? query = null, CancellationToken cancellationToken = default);
    Task UpsertMemoryAsync(MemoryItem item, CancellationToken cancellationToken = default);
    Task DeleteMemoryAsync(string id, CancellationToken cancellationToken = default);
    Task<string> ExportAllJsonAsync(CancellationToken cancellationToken = default);
    Task ClearAllMemoriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NoxTaskItem>> GetTasksAsync(bool includeCompleted = true, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NoxTaskItem>>([]);
    Task UpsertTaskAsync(NoxTaskItem task, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task DeleteTaskAsync(string id, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<NoxProjectRecord>> GetProjectsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NoxProjectRecord>>([]);
    Task UpsertProjectAsync(NoxProjectRecord project, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task DeleteProjectAsync(string id, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<Nox.Contracts.Agents.NoxAgentTaskState>> GetAgentTasksAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Nox.Contracts.Agents.NoxAgentTaskState>>([]);
    Task UpsertAgentTaskAsync(Nox.Contracts.Agents.NoxAgentTaskState state, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<Nox.Contracts.Agents.NoxKnowledgeEntry>> GetKnowledgeEntriesAsync(string? projectId = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Nox.Contracts.Agents.NoxKnowledgeEntry>>([]);
    Task UpsertKnowledgeEntryAsync(Nox.Contracts.Agents.NoxKnowledgeEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task DeleteKnowledgeEntryAsync(string id, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<Nox.Contracts.Agents.NoxLearningObservation>> GetLearningObservationsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Nox.Contracts.Agents.NoxLearningObservation>>([]);
    Task AddLearningObservationAsync(Nox.Contracts.Agents.NoxLearningObservation obs, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<ConversationSummary>> GetConversationsAsync(int limit = 25, CancellationToken cancellationToken = default);
    Task UpsertConversationAsync(ConversationSummary summary, CancellationToken cancellationToken = default);
    Task AppendMessageAsync(StoredChatMessage message, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StoredChatMessage>> GetMessagesAsync(string conversationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppFavoriteEntry>> GetFavoritesAsync(CancellationToken cancellationToken = default);
    Task SetFavoriteAsync(AppFavoriteEntry entry, CancellationToken cancellationToken = default);
    Task RemoveFavoriteAsync(string appId, CancellationToken cancellationToken = default);

    Task RecordLaunchAsync(AppRecentEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppRecentEntry>> GetRecentsAsync(int limit = 12, CancellationToken cancellationToken = default);
}
