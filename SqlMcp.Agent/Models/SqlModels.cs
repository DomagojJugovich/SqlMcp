namespace SqlMcp.Agent.Models;

public record SqlRequest(string CorrelationId, string Query, int TimeoutSeconds = 30);

public record SqlResult(string CorrelationId, bool Success, string? Data, string? Error);
