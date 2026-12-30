using Nox.Contracts.Events;

namespace Nox.Core;

/// <summary>
/// Zentrale Benachrichtigungsübersicht für Nox Desktop, Gaming, KI und Wiederherstellung.
/// </summary>
public sealed class NoxNotificationCenter : INotificationCenter
{
    private readonly List<NoxNotification> _items = [];
    private readonly object _sync = new();
    private readonly INoxEventBus? _eventBus;
    private readonly int _maxItems;

    public event Action? Changed;

    public NoxNotificationCenter(INoxEventBus? eventBus = null, int maxItems = 100)
    {
        _eventBus = eventBus;
        _maxItems = Math.Max(20, maxItems);
    }

    public int UnreadCount
    {
        get
        {
            lock (_sync)
            {
                return _items.Count(n => !n.IsRead);
            }
        }
    }

    public IReadOnlyList<NoxNotification> GetAll()
    {
        lock (_sync)
        {
            return _items.ToList();
        }
    }

    public NoxNotification Push(string title, string message, NotificationSeverity severity, string source, string? actionTag = null)
    {
        var item = new NoxNotification(
            Id: Guid.NewGuid().ToString("N")[..12],
            Title: title,
            Message: message,
            Severity: severity,
            Source: source,
            TimestampUtc: DateTimeOffset.UtcNow,
            IsRead: false,
            ActionTag: actionTag);

        lock (_sync)
        {
            _items.Insert(0, item);
            if (_items.Count > _maxItems)
            {
                _items.RemoveRange(_maxItems, _items.Count - _maxItems);
            }
        }

        _eventBus?.Publish(new NoxEvent("notification.pushed", source, title));
        Changed?.Invoke();
        return item;
    }

    public void MarkAllRead()
    {
        lock (_sync)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].IsRead)
                {
                    _items[i] = _items[i] with { IsRead = true };
                }
            }
        }
        Changed?.Invoke();
    }

    public void Remove(string id)
    {
        lock (_sync)
        {
            _items.RemoveAll(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
        }
        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_sync)
        {
            _items.Clear();
        }
        Changed?.Invoke();
    }
}
