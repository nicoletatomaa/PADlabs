using EmployeesMcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Server MCP local (transport stdio): Claude Desktop îl pornește ca proces și comunică prin stdin/stdout.
// Fiecare tool apelează un endpoint al API-ului, prin gateway.
var builder = Host.CreateApplicationBuilder(args);

// stdout e rezervat protocolului MCP, deci toate log-urile merg pe stderr
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// adresa gateway-ului: local (docker-compose, nginx) sau cea din cloud (MonsterASP)
var baseUrl = Environment.GetEnvironmentVariable("EMPLOYEES_API_URL") ?? "http://localhost:8081";

builder.Services.AddHttpClient<EmployeesApiClient>(client =>
{
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("X-Format", "json");
});

builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "employees-api", Version = "1.0.0" })
    .WithStdioServerTransport()
    .WithTools<EmployeesTools>();

await builder.Build().RunAsync();
