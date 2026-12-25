using Tracewarden.Core.Sources;

namespace Tracewarden.Fixtures;

public sealed class InMemoryRegistry : IRegistrySource
{
    private readonly Dictionary<string, Dictionary<string, object>> _keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HKLM"] = [],
        ["HKU"] = [],
    };

    private readonly HashSet<string> _denied = new(StringComparer.OrdinalIgnoreCase);

    public InMemoryRegistry Set(string key, string name, object value)
    {
        Create(key)[name] = value;
        return this;
    }

    public InMemoryRegistry Remove(string key, string name)
    {
        Create(key).Remove(name);
        return this;
    }

    public InMemoryRegistry AddKey(string key)
    {
        Create(key);
        return this;
    }

    public InMemoryRegistry Deny(string key)
    {
        Create(key);
        _denied.Add(key);
        return this;
    }

    public ReadOutcome<RegistryKeyData> Read(RegistryPath path)
    {
        var key = path.ToString();
        if (_denied.Contains(key))
        {
            return ReadOutcome.Denied<RegistryKeyData>("Access to the registry key is denied.");
        }

        return _keys.TryGetValue(key, out var values)
            ? ReadOutcome.Found(new RegistryKeyData(new Dictionary<string, object>(values, StringComparer.OrdinalIgnoreCase), ChildrenOf(key)))
            : ReadOutcome.Missing<RegistryKeyData>();
    }

    private Dictionary<string, object> Create(string key)
    {
        for (var separator = key.IndexOf('\\', StringComparison.Ordinal); separator > 0; separator = key.IndexOf('\\', separator + 1))
        {
            _keys.TryAdd(key[..separator], new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase));
        }

        _keys.TryAdd(key, new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase));
        return _keys[key];
    }

    private List<string> ChildrenOf(string key)
    {
        var prefix = key + @"\";
        return _keys.Keys
            .Where(candidate => candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(candidate => candidate[prefix.Length..])
            .Where(name => !name.Contains('\\', StringComparison.Ordinal))
            .ToList();
    }
}
