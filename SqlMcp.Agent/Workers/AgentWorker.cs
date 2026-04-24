using Microsoft.AspNetCore.SignalR.Client;
using SqlMcp.Agent.Models;
using SqlMcp.Agent.Services;

namespace SqlMcp.Agent.Workers;

public class AgentWorker(IConfiguration config, SqlExecutor executor, ILogger<AgentWorker> logger)
    : BackgroundService
{
    private readonly string _relayUrl = config["Agent:RelayUrl"]
        ?? throw new InvalidOperationException("Agent:RelayUrl must be configured.");
    private readonly string _apiKey = config["Agent:ApiKey"]
        ?? throw new InvalidOperationException("Agent:ApiKey must be configured.");
    private readonly string _agentName = config["Agent:Name"] ?? Environment.MachineName;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var connection = BuildConnection();
            RegisterHandlers(connection);

            try
            {
                await connection.StartAsync(stoppingToken);
                logger.LogInformation("Connected to relay as '{Name}'", _agentName);

                await connection.InvokeAsync("Register", _agentName, stoppingToken);

                // Block until the connection drops or cancellation is requested
                await WaitForDisconnectAsync(connection, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Connection lost — reconnecting in 5s...");
            }
            finally
            {
                await connection.DisposeAsync();
            }

            if (!stoppingToken.IsCancellationRequested)
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
        }
    }

    private HubConnection BuildConnection()
    {
        var hubUrl = $"{_relayUrl.TrimEnd('/')}/hubs/agent?access_token={Uri.EscapeDataString(_apiKey)}";

        return new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect(new RetryPolicy())
            .AddJsonProtocol(opts => opts.PayloadSerializerOptions.MaxDepth = 64)
            .Build();
    }

    private void RegisterHandlers(HubConnection connection)
    {
        connection.On<SqlRequest>("ExecuteSql", async request =>
        {
            var result = await executor.ExecuteAsync(request, CancellationToken.None);
            await connection.InvokeAsync("SqlResult", result);
        });

        connection.Reconnecting += ex =>
        {
            logger.LogWarning("Reconnecting... ({Message})", ex?.Message);
            return Task.CompletedTask;
        };

        connection.Reconnected += id =>
        {
            logger.LogInformation("Reconnected (connection: {Id})", id);
            return connection.InvokeAsync("Register", _agentName);
        };

        connection.Closed += ex =>
        {
            if (ex is not null)
                logger.LogWarning("Connection closed: {Message}", ex.Message);
            return Task.CompletedTask;
        };
    }

    private static async Task WaitForDisconnectAsync(HubConnection connection, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource();
        connection.Closed += _ => { tcs.TrySetResult(); return Task.CompletedTask; };

        await using var reg = ct.Register(() => tcs.TrySetCanceled(ct));
        await tcs.Task;
    }

    private sealed class RetryPolicy : IRetryPolicy
    {
        private static readonly TimeSpan[] Delays =
        [
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(30)
        ];

        public TimeSpan? NextRetryDelay(RetryContext ctx) =>
            ctx.PreviousRetryCount < Delays.Length
                ? Delays[ctx.PreviousRetryCount]
                : Delays[^1];
    }
}
