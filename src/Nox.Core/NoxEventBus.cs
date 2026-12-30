using System.Collections.Concurrent;
using Nox.Contracts.Events;

namespace Nox.Core;

/// <summary>
/// Leichtgewichtiger, threadsicherer In-Process-Event-Bus mit Fehlerisolation pro Abonnent.
/// </summary>
public sealed class NoxEventBus : INoxEventBus
{
    private sealed record Subscription(string Id, string TopicPrefix, Action<NoxEvent> Handler);

    private readonly ConcurrentDictionary<string, Subscription> _subscriptions = new();

    public IDisposable Subscribe(string topicPrefix, Action<NoxEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        string id = Guid.NewGuid().ToString("N");
        string prefix = topicPrefix ?? string.Empty;
        _subscriptions[id] = new Subscription(id, prefix, handler);
        return new Unsubscriber(() => _subscriptions.TryRemove(id, out _));
    }

    public void Publish(NoxEvent evt)
    {
        ArgumentNullException.ThrowIfNull(evt);
        foreach (Subscription sub in _subscriptions.Values)
        {
            if (string.IsNullOrEmpty(sub.TopicPrefix) ||
                evt.Topic.StartsWith(sub.TopicPrefix, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    sub.Handler(evt);
                }
                catch
                {
                    // Ein fehlerhafter Abonnent darf niemals andere Module oder die UI stoppen.
                }
            }
        }
    }

    private sealed class Unsubscriber(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
