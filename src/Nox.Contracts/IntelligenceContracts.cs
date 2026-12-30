namespace Nox.Contracts.Intelligence;

public enum AiProviderKind
{
    Unknown = 0,
    OpenAi = 1,
    GoogleGemini = 2,
    Anthropic = 3,
    DeepSeek = 4,
    Mistral = 5,
    Ollama = 6,
    LmStudio = 7,
    OpenAiCompatible = 8,
    Custom = 9,
    OfflineDiagnostic = 10
}

public enum ChatRole
{
    System,
    User,
    Assistant,
    Tool
}

public sealed record ProviderCapabilities(
    bool SupportsStreaming,
    bool SupportsToolCalling,
    bool SupportsStructuredOutputs,
    bool SupportsModelDiscovery,
    bool IsLocalOnly);

public sealed record AiProviderConfig(
    string Id,
    string DisplayName,
    AiProviderKind Kind,
    string BaseUrl,
    string DefaultModel,
    bool IsLocal,
    bool RequiresApiKey,
    string CredentialKeyName,
    int TimeoutSeconds = 60,
    int MaxTokens = 2048,
    double MaxCostUsdPerDay = 0.0,
    bool Enabled = true,
    string? ApiVersionHeader = null);

public sealed record AiModelInfo(
    string Id,
    string DisplayName,
    string ProviderId,
    bool SupportsTools = false,
    bool SupportsStreaming = true,
    int? ContextWindow = null);

public sealed record AiToolDefinition(
    string Name,
    string Description,
    PermissionLevel RequiredPermission,
    string JsonSchemaParameters);

public sealed record AiToolCall(
    string CallId,
    string Name,
    string ArgumentsJson);

public sealed record AiToolResult(
    string CallId,
    string Name,
    bool Succeeded,
    string Output,
    PermissionLevel PermissionUsed,
    string? ErrorCode = null);

public sealed record ChatMessage(
    ChatRole Role,
    string Content,
    DateTimeOffset TimestampUtc,
    string? ToolName = null,
    string? ToolCallId = null,
    IReadOnlyList<AiToolCall>? ToolCalls = null);

public sealed record ChatRequest(
    string Model,
    IReadOnlyList<ChatMessage> Messages,
    IReadOnlyList<AiToolDefinition>? Tools = null,
    double Temperature = 0.4,
    int MaxTokens = 1024,
    string? SystemPrompt = null,
    bool Stream = true);

public sealed record ChatChunk(
    string DeltaText,
    bool IsCompleted,
    AiToolCall? ToolCall = null,
    int? PromptTokens = null,
    int? CompletionTokens = null,
    string? FinishReason = null,
    string? ErrorMessage = null);

public sealed record ProviderValidationResult(
    bool IsValid,
    AiProviderKind DetectedKind,
    string Message,
    bool EndpointReachable,
    IReadOnlyList<AiModelInfo> DiscoveredModels,
    ProviderCapabilities Capabilities);

public sealed record UsageRecord(
    string ProviderId,
    string Model,
    int PromptTokens,
    int CompletionTokens,
    decimal EstimatedCostUsd,
    DateTimeOffset TimestampUtc);

public sealed record AssistantTurnResult(
    string ResponseText,
    string ProviderId,
    string Model,
    bool UsedOfflineFallback,
    IReadOnlyList<AiToolResult> ToolResults,
    int PromptTokens,
    int CompletionTokens,
    string? Notice = null);

public interface IAiProviderAdapter
{
    AiProviderConfig Config { get; }
    ProviderCapabilities Capabilities { get; }
    Task<ProviderValidationResult> ValidateAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiModelInfo>> DiscoverModelsAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<ChatChunk> StreamChatAsync(ChatRequest request, CancellationToken cancellationToken = default);
}

public interface INoxTool
{
    AiToolDefinition Definition { get; }
    Task<AiToolResult> ExecuteAsync(
        AiToolCall toolCall,
        bool userConfirmed,
        CancellationToken cancellationToken = default);
}
