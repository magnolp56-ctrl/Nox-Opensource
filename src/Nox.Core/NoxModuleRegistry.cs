using System.Collections.Concurrent;
using Nox.Contracts;
using Nox.Contracts.Events;

namespace Nox.Core;

/// <summary>
/// Versionierte Modulregistrierung und Laufzeit-Gesundheitsüberwachung.
/// </summary>
public sealed class NoxModuleRegistry : IModuleRegistry
{
    private readonly ConcurrentDictionary<string, NoxModuleDescriptor> _modules = new(StringComparer.OrdinalIgnoreCase);

    public void Register(NoxModuleDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        _modules[descriptor.ModuleId] = descriptor;
    }

    public void UpdateHealth(string moduleId, FeatureStatus status, string message)
    {
        if (_modules.TryGetValue(moduleId, out NoxModuleDescriptor? existing))
        {
            _modules[moduleId] = existing with { Status = status, HealthMessage = message };
        }
    }

    public IReadOnlyList<NoxModuleDescriptor> GetModules() =>
        _modules.Values.OrderByDescending(m => m.IsCore).ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
}
