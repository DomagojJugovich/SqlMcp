using System.Collections.Concurrent;

namespace SqlMcp.Relay.Services;

public class AgentRegistry
{
    private readonly ConcurrentDictionary<string, string> _nameToConnectionId = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _connectionIdToName = new();

    public void Register(string agentName, string connectionId)
    {
        _nameToConnectionId[agentName] = connectionId;
        _connectionIdToName[connectionId] = agentName;
    }

    public void Unregister(string connectionId)
    {
        if (_connectionIdToName.TryRemove(connectionId, out var name))
            _nameToConnectionId.TryRemove(name, out _);
    }

    /// <summary>Returns connectionId for a named agent, or the first available agent if name is null.</summary>
    public string? GetConnectionId(string? agentName = null)
    {
        if (agentName is not null)
            return _nameToConnectionId.TryGetValue(agentName, out var id) ? id : null;

        return _nameToConnectionId.Values.FirstOrDefault();
    }

    public IReadOnlyList<string> GetAgentNames() =>
        _nameToConnectionId.Keys.ToList();
}
