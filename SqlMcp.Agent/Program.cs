using SqlMcp.Agent.Services;
using SqlMcp.Agent.Workers;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<SqlExecutor>();
builder.Services.AddHostedService<AgentWorker>();

var host = builder.Build();
host.Run();
