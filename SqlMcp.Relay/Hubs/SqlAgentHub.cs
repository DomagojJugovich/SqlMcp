using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SqlMcp.Relay.Models;
using SqlMcp.Relay.Services;

namespace SqlMcp.Relay.Hubs;

[Authorize]
public class SqlAgentHub(AgentRegistry registry, AgentBroker broker, ILogger<SqlAgentHub> logger) : Hub
{
    /// <summary>Agent calls this immediately after connecting to register its name.</summary>
    public Task Register(string agentName)
    {
        registry.Register(agentName, Context.ConnectionId);
        logger.LogInformation("Agent '{Name}' registered (connection: {Id})", agentName, Context.ConnectionId);
        return Task.CompletedTask;
    }

    /// <summary>Agent calls this to deliver a SQL result back to a waiting MCP tool call.</summary>
    public Task SqlResult(SqlResult result)
    {
        broker.Complete(result);
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        registry.Unregister(Context.ConnectionId);
        logger.LogInformation("Agent disconnected (connection: {Id})", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
