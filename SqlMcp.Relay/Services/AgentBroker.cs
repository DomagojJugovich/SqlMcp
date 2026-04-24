using System.Collections.Concurrent;
using SqlMcp.Relay.Models;

namespace SqlMcp.Relay.Services;

public class AgentBroker
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<SqlResult>> _pending = new();

    public void RegisterPending(string correlationId)
    {
        _pending[correlationId] = new TaskCompletionSource<SqlResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public async Task<SqlResult> WaitAsync(string correlationId, TimeSpan timeout, CancellationToken ct)
    {
        if (!_pending.TryGetValue(correlationId, out var tcs))
            throw new InvalidOperationException($"No pending request for correlation ID: {correlationId}");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);

        await using var reg = linked.Token.Register(
            () => tcs.TrySetCanceled(linked.Token));

        try
        {
            return await tcs.Task;
        }
        finally
        {
            _pending.TryRemove(correlationId, out _);
        }
    }

    public void Complete(SqlResult result)
    {
        if (_pending.TryGetValue(result.CorrelationId, out var tcs))
            tcs.TrySetResult(result);
    }
}
