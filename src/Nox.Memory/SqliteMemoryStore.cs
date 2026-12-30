using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Nox.Contracts;
using Nox.Contracts.Memory;
using Nox.Contracts.Security;
using Nox.Security;

namespace Nox.Memory;

/// <summary>
/// Lokaler SQLite-Gedächtnisspeicher mit optionaler Verschlüsselung sensibler Einträge.
/// Keine Cloud-Synchronisierung; vollständiger Export und vollständige Löschung unterstützt.
/// </summary>
public sealed class SqliteMemoryStore : IMemoryStore, IAuditSink, IDisposable
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new() { WriteIndented = true };
    private readonly string _connectionString;
    private readonly ISecretProtector? _protector;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public SqliteMemoryStore(string databasePath, ISecretProtector? protector = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Datenbankpfad darf nicht leer sein.", nameof(databasePath));
        }

        string? dir = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Default
        }.ToString();
        _protector = protector;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return;
            }

            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

            const string schema = """
                PRAGMA journal_mode = WAL;
                PRAGMA foreign_keys = ON;

                CREATE TABLE IF NOT EXISTS memories (
                    id TEXT PRIMARY KEY,
                    category TEXT NOT NULL,
                    title TEXT NOT NULL,
                    content TEXT NOT NULL,
                    is_encrypted INTEGER NOT NULL DEFAULT 0,
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS conversations (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    provider_id TEXT NOT NULL,
                    model TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS messages (
                    id TEXT PRIMARY KEY,
                    conversation_id TEXT NOT NULL,
                    role TEXT NOT NULL,
                    content TEXT NOT NULL,
                    timestamp_utc TEXT NOT NULL,
                    FOREIGN KEY (conversation_id) REFERENCES conversations(id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS favorites (
                    app_id TEXT PRIMARY KEY,
                    display_name TEXT NOT NULL,
                    launch_target TEXT NOT NULL,
                    sort_order INTEGER NOT NULL DEFAULT 0,
                    pinned_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS recents (
                    app_id TEXT PRIMARY KEY,
                    display_name TEXT NOT NULL,
                    launch_target TEXT NOT NULL,
                    last_launched TEXT NOT NULL,
                    launch_count INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS audit_log (
                    id TEXT PRIMARY KEY,
                    timestamp_utc TEXT NOT NULL,
                    category TEXT NOT NULL,
                    action_id TEXT NOT NULL,
                    initiator TEXT NOT NULL,
                    level INTEGER NOT NULL,
                    allowed INTEGER NOT NULL,
                    detail TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS tasks (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    notes TEXT,
                    project_id TEXT,
                    priority INTEGER NOT NULL DEFAULT 1,
                    due_at_utc TEXT,
                    recurrence INTEGER NOT NULL DEFAULT 0,
                    is_completed INTEGER NOT NULL DEFAULT 0,
                    created_at_utc TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL,
                    snoozed_until_utc TEXT,
                    is_reminder INTEGER NOT NULL DEFAULT 0
                );

                CREATE TABLE IF NOT EXISTS projects (
                    id TEXT PRIMARY KEY,
                    name TEXT NOT NULL,
                    description TEXT NOT NULL,
                    authorized_folder TEXT,
                    architecture_note TEXT NOT NULL,
                    current_phase TEXT NOT NULL,
                    open_tasks_summary TEXT NOT NULL,
                    known_issues_summary TEXT NOT NULL,
                    preferred_tools TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS agent_tasks (
                    task_id TEXT PRIMARY KEY,
                    payload_json TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS knowledge_entries (
                    id TEXT PRIMARY KEY,
                    project_id TEXT,
                    title TEXT NOT NULL,
                    content TEXT NOT NULL,
                    source_label TEXT NOT NULL,
                    version INTEGER NOT NULL DEFAULT 1,
                    is_trusted INTEGER NOT NULL DEFAULT 1,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS learning_notes (
                    id TEXT PRIMARY KEY,
                    category TEXT NOT NULL,
                    summary TEXT NOT NULL,
                    project_id TEXT,
                    user_confirmed INTEGER NOT NULL DEFAULT 0,
                    created_at_utc TEXT NOT NULL
                );
                """;

            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = schema;
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            // V6.1 Rückwärtskompatible Migration für bestehende Datenbanken
            await EnsureMemoryMetadataColumnsAsync(conn, cancellationToken).ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<MemoryItem>> GetMemoriesAsync(string? query = null, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, category, title, content, is_encrypted, created_at, updated_at, source, project_id, sensitivity, confidence, expires_at_utc FROM memories ORDER BY updated_at DESC;";

            List<MemoryItem> items = [];
            await using SqliteDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                bool isEnc = reader.GetInt32(4) == 1;
                string rawContent = reader.GetString(3);
                string content = isEnc ? DecryptContent(rawContent) : rawContent;
                string title = reader.GetString(2);

                if (!string.IsNullOrWhiteSpace(query) &&
                    !title.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !content.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Enum.TryParse(reader.GetString(1), ignoreCase: true, out MemoryCategory cat);
                string source = reader.IsDBNull(7) ? "user" : reader.GetString(7);
                string? projectId = reader.IsDBNull(8) ? null : reader.GetString(8);
                var sensitivity = reader.IsDBNull(9) ? MemorySensitivity.Normal : (MemorySensitivity)reader.GetInt32(9);
                var confidence = reader.IsDBNull(10) ? MemoryConfidence.Confirmed : (MemoryConfidence)reader.GetInt32(10);
                DateTimeOffset? expires = reader.IsDBNull(11) || string.IsNullOrWhiteSpace(reader.GetString(11))
                    ? null
                    : DateTimeOffset.Parse(reader.GetString(11), CultureInfo.InvariantCulture);

                items.Add(new MemoryItem(
                    Id: reader.GetString(0),
                    Category: cat,
                    Title: title,
                    Content: content,
                    IsEncrypted: isEnc,
                    CreatedAtUtc: DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture),
                    UpdatedAtUtc: DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture),
                    Source: source,
                    ProjectId: projectId,
                    Sensitivity: sensitivity,
                    Confidence: confidence,
                    ExpiresAtUtc: expires));
            }

            return items;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertMemoryAsync(MemoryItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool storeEncrypted = item.IsEncrypted && _protector is { IsAvailable: true };
            string payload = storeEncrypted ? EncryptContent(item.Content) : item.Content;

            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO memories (id, category, title, content, is_encrypted, created_at, updated_at, source, project_id, sensitivity, confidence, expires_at_utc)
                VALUES ($id, $cat, $title, $content, $enc, $created, $updated, $source, $project, $sens, $conf, $exp)
                ON CONFLICT(id) DO UPDATE SET
                    category = excluded.category,
                    title = excluded.title,
                    content = excluded.content,
                    is_encrypted = excluded.is_encrypted,
                    updated_at = excluded.updated_at,
                    source = excluded.source,
                    project_id = excluded.project_id,
                    sensitivity = excluded.sensitivity,
                    confidence = excluded.confidence,
                    expires_at_utc = excluded.expires_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", item.Id);
            cmd.Parameters.AddWithValue("$cat", item.Category.ToString());
            cmd.Parameters.AddWithValue("$title", item.Title);
            cmd.Parameters.AddWithValue("$content", payload);
            cmd.Parameters.AddWithValue("$enc", storeEncrypted ? 1 : 0);
            cmd.Parameters.AddWithValue("$created", item.CreatedAtUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$updated", item.UpdatedAtUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$source", string.IsNullOrWhiteSpace(item.Source) ? "user" : item.Source);
            cmd.Parameters.AddWithValue("$project", (object?)item.ProjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$sens", (int)item.Sensitivity);
            cmd.Parameters.AddWithValue("$conf", (int)item.Confidence);
            cmd.Parameters.AddWithValue("$exp", item.ExpiresAtUtc.HasValue ? item.ExpiresAtUtc.Value.ToString("O") : DBNull.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteMemoryAsync(string id, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM memories WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ExportAllJsonAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MemoryItem> memories = await GetMemoriesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        IReadOnlyList<NoxTaskItem> tasks = await GetTasksAsync(includeCompleted: true, cancellationToken: cancellationToken).ConfigureAwait(false);
        IReadOnlyList<NoxProjectRecord> projects = await GetProjectsAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AppFavoriteEntry> favorites = await GetFavoritesAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(new
        {
            exportedAtUtc = DateTimeOffset.UtcNow,
            product = NoxConstants.ProductName,
            schemaVersion = 2,
            memories,
            tasks,
            projects,
            favorites
        }, ExportJsonOptions);
    }

    public async Task<IReadOnlyList<NoxTaskItem>> GetTasksAsync(bool includeCompleted = true, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = includeCompleted
                ? "SELECT id, title, notes, project_id, priority, due_at_utc, recurrence, is_completed, created_at_utc, updated_at_utc, snoozed_until_utc, is_reminder FROM tasks ORDER BY is_completed ASC, due_at_utc ASC, updated_at_utc DESC;"
                : "SELECT id, title, notes, project_id, priority, due_at_utc, recurrence, is_completed, created_at_utc, updated_at_utc, snoozed_until_utc, is_reminder FROM tasks WHERE is_completed = 0 ORDER BY due_at_utc ASC, updated_at_utc DESC;";

            List<NoxTaskItem> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new NoxTaskItem(
                    r.GetString(0),
                    r.GetString(1),
                    r.IsDBNull(2) ? null : r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetString(3),
                    (NoxTaskPriority)r.GetInt32(4),
                    r.IsDBNull(5) || string.IsNullOrWhiteSpace(r.GetString(5)) ? null : DateTimeOffset.Parse(r.GetString(5), CultureInfo.InvariantCulture),
                    (NoxTaskRecurrence)r.GetInt32(6),
                    r.GetInt32(7) == 1,
                    DateTimeOffset.Parse(r.GetString(8), CultureInfo.InvariantCulture),
                    DateTimeOffset.Parse(r.GetString(9), CultureInfo.InvariantCulture),
                    r.IsDBNull(10) || string.IsNullOrWhiteSpace(r.GetString(10)) ? null : DateTimeOffset.Parse(r.GetString(10), CultureInfo.InvariantCulture),
                    r.GetInt32(11) == 1));
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task UpsertTaskAsync(NoxTaskItem task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO tasks (id, title, notes, project_id, priority, due_at_utc, recurrence, is_completed, created_at_utc, updated_at_utc, snoozed_until_utc, is_reminder)
                VALUES ($id, $title, $notes, $proj, $prio, $due, $rec, $done, $created, $updated, $snooze, $rem)
                ON CONFLICT(id) DO UPDATE SET
                    title = excluded.title,
                    notes = excluded.notes,
                    project_id = excluded.project_id,
                    priority = excluded.priority,
                    due_at_utc = excluded.due_at_utc,
                    recurrence = excluded.recurrence,
                    is_completed = excluded.is_completed,
                    updated_at_utc = excluded.updated_at_utc,
                    snoozed_until_utc = excluded.snoozed_until_utc,
                    is_reminder = excluded.is_reminder;
                """;
            cmd.Parameters.AddWithValue("$id", task.Id);
            cmd.Parameters.AddWithValue("$title", task.Title);
            cmd.Parameters.AddWithValue("$notes", (object?)task.Notes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$proj", (object?)task.ProjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$prio", (int)task.Priority);
            cmd.Parameters.AddWithValue("$due", task.DueAtUtc.HasValue ? task.DueAtUtc.Value.ToString("O") : DBNull.Value);
            cmd.Parameters.AddWithValue("$rec", (int)task.Recurrence);
            cmd.Parameters.AddWithValue("$done", task.IsCompleted ? 1 : 0);
            cmd.Parameters.AddWithValue("$created", task.CreatedAtUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$updated", task.UpdatedAtUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$snooze", task.SnoozedUntilUtc.HasValue ? task.SnoozedUntilUtc.Value.ToString("O") : DBNull.Value);
            cmd.Parameters.AddWithValue("$rem", task.IsReminder ? 1 : 0);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteTaskAsync(string id, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM tasks WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<NoxProjectRecord>> GetProjectsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, name, description, authorized_folder, architecture_note, current_phase, open_tasks_summary, known_issues_summary, preferred_tools, updated_at_utc FROM projects ORDER BY name ASC;";
            List<NoxProjectRecord> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new NoxProjectRecord(
                    r.GetString(0), r.GetString(1), r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetString(3),
                    r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8),
                    DateTimeOffset.Parse(r.GetString(9), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task UpsertProjectAsync(NoxProjectRecord project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO projects (id, name, description, authorized_folder, architecture_note, current_phase, open_tasks_summary, known_issues_summary, preferred_tools, updated_at_utc)
                VALUES ($id, $name, $desc, $folder, $arch, $phase, $tasks, $issues, $tools, $updated)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name,
                    description = excluded.description,
                    authorized_folder = excluded.authorized_folder,
                    architecture_note = excluded.architecture_note,
                    current_phase = excluded.current_phase,
                    open_tasks_summary = excluded.open_tasks_summary,
                    known_issues_summary = excluded.known_issues_summary,
                    preferred_tools = excluded.preferred_tools,
                    updated_at_utc = excluded.updated_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", project.Id);
            cmd.Parameters.AddWithValue("$name", project.Name);
            cmd.Parameters.AddWithValue("$desc", project.Description);
            cmd.Parameters.AddWithValue("$folder", (object?)project.AuthorizedFolder ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$arch", project.ArchitectureNote);
            cmd.Parameters.AddWithValue("$phase", project.CurrentPhase);
            cmd.Parameters.AddWithValue("$tasks", project.OpenTasksSummary);
            cmd.Parameters.AddWithValue("$issues", project.KnownIssuesSummary);
            cmd.Parameters.AddWithValue("$tools", project.PreferredTools);
            cmd.Parameters.AddWithValue("$updated", project.UpdatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteProjectAsync(string id, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM projects WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<Nox.Contracts.Agents.NoxAgentTaskState>> GetAgentTasksAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM agent_tasks ORDER BY updated_at_utc DESC LIMIT 50;";
            List<Nox.Contracts.Agents.NoxAgentTaskState> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var parsed = JsonSerializer.Deserialize<Nox.Contracts.Agents.NoxAgentTaskState>(r.GetString(0));
                if (parsed is not null) list.Add(parsed);
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task UpsertAgentTaskAsync(Nox.Contracts.Agents.NoxAgentTaskState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string json = JsonSerializer.Serialize(state);
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO agent_tasks (task_id, payload_json, updated_at_utc)
                VALUES ($id, $json, $ts)
                ON CONFLICT(task_id) DO UPDATE SET payload_json = excluded.payload_json, updated_at_utc = excluded.updated_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", state.TaskId);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.Parameters.AddWithValue("$ts", state.UpdatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<Nox.Contracts.Agents.NoxKnowledgeEntry>> GetKnowledgeEntriesAsync(string? projectId = null, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, project_id, title, content, source_label, version, is_trusted, updated_at_utc FROM knowledge_entries ORDER BY updated_at_utc DESC;";
            List<Nox.Contracts.Agents.NoxKnowledgeEntry> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                string? pid = r.IsDBNull(1) ? null : r.GetString(1);
                if (!string.IsNullOrWhiteSpace(projectId) && !string.Equals(pid, projectId, StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new Nox.Contracts.Agents.NoxKnowledgeEntry(
                    r.GetString(0), pid, r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetInt32(6) == 1,
                    DateTimeOffset.Parse(r.GetString(7), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task UpsertKnowledgeEntryAsync(Nox.Contracts.Agents.NoxKnowledgeEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO knowledge_entries (id, project_id, title, content, source_label, version, is_trusted, updated_at_utc)
                VALUES ($id, $pid, $title, $content, $src, $ver, $trusted, $ts)
                ON CONFLICT(id) DO UPDATE SET
                    project_id = excluded.project_id,
                    title = excluded.title,
                    content = excluded.content,
                    source_label = excluded.source_label,
                    version = excluded.version,
                    is_trusted = excluded.is_trusted,
                    updated_at_utc = excluded.updated_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", entry.Id);
            cmd.Parameters.AddWithValue("$pid", (object?)entry.ProjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$title", entry.Title);
            cmd.Parameters.AddWithValue("$content", SecretRedactor.Redact(entry.Content));
            cmd.Parameters.AddWithValue("$src", entry.SourceLabel);
            cmd.Parameters.AddWithValue("$ver", entry.Version);
            cmd.Parameters.AddWithValue("$trusted", entry.IsTrustedUserProvided ? 1 : 0);
            cmd.Parameters.AddWithValue("$ts", entry.UpdatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteKnowledgeEntryAsync(string id, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM knowledge_entries WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<Nox.Contracts.Agents.NoxLearningObservation>> GetLearningObservationsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, category, summary, project_id, user_confirmed, created_at_utc FROM learning_notes ORDER BY created_at_utc DESC LIMIT 100;";
            List<Nox.Contracts.Agents.NoxLearningObservation> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new Nox.Contracts.Agents.NoxLearningObservation(
                    r.GetString(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetInt32(4) == 1,
                    DateTimeOffset.Parse(r.GetString(5), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task AddLearningObservationAsync(Nox.Contracts.Agents.NoxLearningObservation obs, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(obs);
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO learning_notes (id, category, summary, project_id, user_confirmed, created_at_utc) VALUES ($id, $cat, $sum, $pid, $conf, $ts);";
            cmd.Parameters.AddWithValue("$id", obs.Id);
            cmd.Parameters.AddWithValue("$cat", obs.Category);
            cmd.Parameters.AddWithValue("$sum", SecretRedactor.Redact(obs.Summary));
            cmd.Parameters.AddWithValue("$pid", (object?)obs.ProjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$conf", obs.UserConfirmed ? 1 : 0);
            cmd.Parameters.AddWithValue("$ts", obs.CreatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private static async Task EnsureMemoryMetadataColumnsAsync(SqliteConnection conn, CancellationToken ct)
    {
        HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase);
        await using (SqliteCommand pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(memories);";
            await using SqliteDataReader r = await pragma.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false)) existing.Add(r.GetString(1));
        }

        (string Column, string Sql)[] migrations =
        [
            ("source", "ALTER TABLE memories ADD COLUMN source TEXT NOT NULL DEFAULT 'user';"),
            ("project_id", "ALTER TABLE memories ADD COLUMN project_id TEXT;"),
            ("sensitivity", "ALTER TABLE memories ADD COLUMN sensitivity INTEGER NOT NULL DEFAULT 0;"),
            ("confidence", "ALTER TABLE memories ADD COLUMN confidence INTEGER NOT NULL DEFAULT 0;"),
            ("expires_at_utc", "ALTER TABLE memories ADD COLUMN expires_at_utc TEXT;")
        ];

        foreach ((string col, string sql) in migrations)
        {
            if (existing.Contains(col)) continue;
            await using SqliteCommand alter = conn.CreateCommand();
            alter.CommandText = sql;
            await alter.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task ClearAllMemoriesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM memories;";
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ConversationSummary>> GetConversationsAsync(int limit = 25, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, title, provider_id, model, created_at, updated_at FROM conversations ORDER BY updated_at DESC LIMIT $lim;";
            cmd.Parameters.AddWithValue("$lim", Math.Clamp(limit, 1, 200));

            List<ConversationSummary> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new ConversationSummary(
                    r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
                    DateTimeOffset.Parse(r.GetString(4), CultureInfo.InvariantCulture), DateTimeOffset.Parse(r.GetString(5), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertConversationAsync(ConversationSummary summary, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO conversations (id, title, provider_id, model, created_at, updated_at)
                VALUES ($id, $title, $pid, $model, $created, $updated)
                ON CONFLICT(id) DO UPDATE SET
                    title = excluded.title,
                    provider_id = excluded.provider_id,
                    model = excluded.model,
                    updated_at = excluded.updated_at;
                """;
            cmd.Parameters.AddWithValue("$id", summary.Id);
            cmd.Parameters.AddWithValue("$title", summary.Title);
            cmd.Parameters.AddWithValue("$pid", summary.ProviderId);
            cmd.Parameters.AddWithValue("$model", summary.Model);
            cmd.Parameters.AddWithValue("$created", summary.CreatedAtUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$updated", summary.UpdatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AppendMessageAsync(StoredChatMessage message, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO messages (id, conversation_id, role, content, timestamp_utc)
                VALUES ($id, $cid, $role, $content, $ts);
                """;
            cmd.Parameters.AddWithValue("$id", message.Id);
            cmd.Parameters.AddWithValue("$cid", message.ConversationId);
            cmd.Parameters.AddWithValue("$role", message.Role);
            cmd.Parameters.AddWithValue("$content", SecretRedactor.Redact(message.Content));
            cmd.Parameters.AddWithValue("$ts", message.TimestampUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<StoredChatMessage>> GetMessagesAsync(string conversationId, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, conversation_id, role, content, timestamp_utc FROM messages WHERE conversation_id = $cid ORDER BY timestamp_utc ASC;";
            cmd.Parameters.AddWithValue("$cid", conversationId);

            List<StoredChatMessage> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new StoredChatMessage(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), DateTimeOffset.Parse(r.GetString(4), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<AppFavoriteEntry>> GetFavoritesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT app_id, display_name, launch_target, sort_order, pinned_at FROM favorites ORDER BY sort_order ASC, display_name ASC;";
            List<AppFavoriteEntry> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new AppFavoriteEntry(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), DateTimeOffset.Parse(r.GetString(4), CultureInfo.InvariantCulture)));
            }
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetFavoriteAsync(AppFavoriteEntry entry, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO favorites (app_id, display_name, launch_target, sort_order, pinned_at)
                VALUES ($id, $name, $target, $order, $pinned)
                ON CONFLICT(app_id) DO UPDATE SET
                    display_name = excluded.display_name,
                    launch_target = excluded.launch_target,
                    sort_order = excluded.sort_order;
                """;
            cmd.Parameters.AddWithValue("$id", entry.AppId);
            cmd.Parameters.AddWithValue("$name", entry.DisplayName);
            cmd.Parameters.AddWithValue("$target", entry.LaunchTarget);
            cmd.Parameters.AddWithValue("$order", entry.SortOrder);
            cmd.Parameters.AddWithValue("$pinned", entry.PinnedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemoveFavoriteAsync(string appId, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM favorites WHERE app_id = $id;";
            cmd.Parameters.AddWithValue("$id", appId);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RecordLaunchAsync(AppRecentEntry entry, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO recents (app_id, display_name, launch_target, last_launched, launch_count)
                VALUES ($id, $name, $target, $ts, 1)
                ON CONFLICT(app_id) DO UPDATE SET
                    display_name = excluded.display_name,
                    launch_target = excluded.launch_target,
                    last_launched = excluded.last_launched,
                    launch_count = recents.launch_count + 1;
                """;
            cmd.Parameters.AddWithValue("$id", entry.AppId);
            cmd.Parameters.AddWithValue("$name", entry.DisplayName);
            cmd.Parameters.AddWithValue("$target", entry.LaunchTarget);
            cmd.Parameters.AddWithValue("$ts", entry.LastLaunchedUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<AppRecentEntry>> GetRecentsAsync(int limit = 12, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using SqliteConnection conn = new(_connectionString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT app_id, display_name, launch_target, last_launched, launch_count FROM recents ORDER BY last_launched DESC LIMIT $lim;";
            cmd.Parameters.AddWithValue("$lim", Math.Clamp(limit, 1, 50));
            List<AppRecentEntry> list = [];
            await using SqliteDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new AppRecentEntry(r.GetString(0), r.GetString(1), r.GetString(2), DateTimeOffset.Parse(r.GetString(3), CultureInfo.InvariantCulture), r.GetInt32(4)));
            }
            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Record(AuditEntry entry)
    {
        try
        {
            EnsureReadyAsync(CancellationToken.None).GetAwaiter().GetResult();
            _gate.Wait();
            try
            {
                using SqliteConnection conn = new(_connectionString);
                conn.Open();
                using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT OR REPLACE INTO audit_log (id, timestamp_utc, category, action_id, initiator, level, allowed, detail)
                    VALUES ($id, $ts, $cat, $act, $init, $lvl, $ok, $detail);
                    DELETE FROM audit_log WHERE id NOT IN (SELECT id FROM audit_log ORDER BY timestamp_utc DESC LIMIT 1000);
                    """;
                cmd.Parameters.AddWithValue("$id", entry.Id);
                cmd.Parameters.AddWithValue("$ts", entry.TimestampUtc.ToString("O"));
                cmd.Parameters.AddWithValue("$cat", entry.Category);
                cmd.Parameters.AddWithValue("$act", entry.ActionId);
                cmd.Parameters.AddWithValue("$init", entry.Initiator);
                cmd.Parameters.AddWithValue("$lvl", (int)entry.Level);
                cmd.Parameters.AddWithValue("$ok", entry.Allowed ? 1 : 0);
                cmd.Parameters.AddWithValue("$detail", SecretRedactor.Redact(entry.Detail));
                cmd.ExecuteNonQuery();
            }
            finally
            {
                _gate.Release();
            }
        }
        catch
        {
            // Audit persistence darf keinen Absturz erzwingen.
        }
    }

    public IReadOnlyList<AuditEntry> GetRecent(int maxCount = 100)
    {
        try
        {
            EnsureReadyAsync(CancellationToken.None).GetAwaiter().GetResult();
            _gate.Wait();
            try
            {
                using SqliteConnection conn = new(_connectionString);
                conn.Open();
                using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT id, timestamp_utc, category, action_id, initiator, level, allowed, detail FROM audit_log ORDER BY timestamp_utc DESC LIMIT $lim;";
                cmd.Parameters.AddWithValue("$lim", Math.Clamp(maxCount, 1, 500));
                List<AuditEntry> list = [];
                using SqliteDataReader r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add(new AuditEntry(
                        r.GetString(0),
                        DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture),
                        r.GetString(2),
                        r.GetString(3),
                        r.GetString(4),
                        (PermissionLevel)r.GetInt32(5),
                        r.GetInt32(6) == 1,
                        r.GetString(7)));
                }
                return list;
            }
            finally
            {
                _gate.Release();
            }
        }
        catch
        {
            return [];
        }
    }

    private Task EnsureReadyAsync(CancellationToken ct) => _initialized ? Task.CompletedTask : InitializeAsync(ct);

    private string EncryptContent(string plaintext)
    {
        byte[] encrypted = _protector!.Protect(Encoding.UTF8.GetBytes(plaintext));
        return Convert.ToBase64String(encrypted);
    }

    private string DecryptContent(string base64Cipher)
    {
        if (_protector is not { IsAvailable: true })
        {
            return "[Verschlüsselter Eintrag — Entschlüsselung nicht verfügbar]";
        }

        try
        {
            byte[] decrypted = _protector.Unprotect(Convert.FromBase64String(base64Cipher));
            return Encoding.UTF8.GetString(decrypted);
        }
        catch
        {
            return "[Entschlüsselung fehlgeschlagen]";
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _gate.Dispose();
    }
}
