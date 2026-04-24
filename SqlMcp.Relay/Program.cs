using SqlMcp.Relay.Auth;
using SqlMcp.Relay.Hubs;
using SqlMcp.Relay.McpTools;
using SqlMcp.Relay.Services;

var builder = WebApplication.CreateBuilder(args);

var apiKey = builder.Configuration["AgentAuth:ApiKey"]
    ?? throw new InvalidOperationException("AgentAuth:ApiKey must be set in configuration.");

// API key authentication — used by agents connecting via SignalR
builder.Services.AddAuthentication("ApiKey")
    .AddScheme<ApiKeyAuthOptions, ApiKeyAuthHandler>("ApiKey", opts => opts.ApiKey = apiKey);
builder.Services.AddAuthorization();

// SignalR hub for agent reverse connections — 16MB limit covers large SQL result sets
builder.Services.AddSignalR(opts => opts.MaximumReceiveMessageSize = 16 * 1024 * 1024);

// MCP server exposed over HTTP/SSE for Claude or other MCP clients
// Stateless = true: Claude Code doesn't send Mcp-Session-Id headers on GET requests
builder.Services.AddMcpServer()
    .WithHttpTransport(opts => opts.Stateless = true)
    .WithTools<SqlTools>();

// Singletons that bridge MCP calls <-> SignalR agent connections
builder.Services.AddSingleton<AgentRegistry>();
builder.Services.AddSingleton<AgentBroker>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// Agents connect here (outbound from behind firewall -> this public endpoint)
app.MapHub<SqlAgentHub>("/hubs/agent");

// Claude / MCP clients connect here
app.MapMcp("/mcp");

app.Run();
