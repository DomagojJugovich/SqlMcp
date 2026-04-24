using System.ComponentModel;
using Microsoft.AspNetCore.SignalR;
using ModelContextProtocol.Server;
using SqlMcp.Relay.Hubs;
using SqlMcp.Relay.Models;
using SqlMcp.Relay.Services;

namespace SqlMcp.Relay.McpTools;

[McpServerToolType]
public class SqlTools(AgentBroker broker, AgentRegistry registry, IHubContext<SqlAgentHub> hubContext)
{
    [McpServerTool(Name = "execute_sql")]
    [Description("Execute a SQL query on a remote MS SQL Server via the connected agent. Returns results as JSON rows for SELECT queries, or rows-affected count for DML.")]
    public async Task<string> ExecuteSql(
        [Description("SQL query or statement to execute")] string query,
        [Description("Target agent name. Omit to use the first available agent.")] string? agentName = null,
        [Description("Query execution timeout in seconds (default: 30)")] int timeoutSeconds = 30,
        CancellationToken cancellationToken = default)
    {
        var connectionId = registry.GetConnectionId(agentName)
            ?? throw new InvalidOperationException(
                agentName is null
                    ? "No SQL agents are currently connected to the relay."
                    : $"Agent '{agentName}' is not connected. Use list_agents to see connected agents.");

        var correlationId = Guid.NewGuid().ToString();
        var request = new SqlRequest(correlationId, query, timeoutSeconds);

        broker.RegisterPending(correlationId);
        await hubContext.Clients.Client(connectionId).SendAsync("ExecuteSql", request, cancellationToken);

        var result = await broker.WaitAsync(
            correlationId,
            TimeSpan.FromSeconds(timeoutSeconds + 10),
            cancellationToken);

        if (!result.Success)
            return $"ERROR: {result.Error}";

        return result.Data ?? "Query executed successfully (no rows returned).";
    }

    [McpServerTool(Name = "list_agents")]
    [Description("List the names of all SQL agents currently connected to the relay.")]
    public Task<string> ListAgents()
    {
        var agents = registry.GetAgentNames();
        return Task.FromResult(
            agents.Count == 0
                ? "No agents are currently connected."
                : $"Connected agents ({agents.Count}): {string.Join(", ", agents)}");
    }
}
