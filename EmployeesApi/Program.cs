using EmployeesApi.Caching;
using EmployeesApi.Formatting;
using EmployeesApi.Priority;
using EmployeesApi.Repositories;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// MongoDB
ConventionRegistry.Register("conventions", new ConventionPack
{
    new CamelCaseElementNameConvention(),
    new IgnoreExtraElementsConvention(true)
}, _ => true);

var mongoSection = builder.Configuration.GetSection("Mongo");
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoSection["ConnectionString"]));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(mongoSection["Database"]));
builder.Services.AddSingleton<EmployeeRepository>();

// Redis + circuit breaker
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(builder.Configuration["Redis:ConnectionString"]!);
    options.AbortOnConnectFail = false;
    options.ConnectTimeout = 2000;
    options.SyncTimeout = 1000;
    options.AsyncTimeout = 1000;
    return ConnectionMultiplexer.Connect(options);
});
builder.Services.AddSingleton(sp => new CircuitBreaker(
    failureThreshold: 3,
    openDuration: TimeSpan.FromSeconds(15),
    sp.GetRequiredService<ILogger<CircuitBreaker>>()));
builder.Services.AddSingleton<RedisCache>();

// Adapter JSON / XML
builder.Services.AddSingleton<FormatSettings>();
builder.Services.AddSingleton<IFormatAdapter, JsonFormatAdapter>();
builder.Services.AddSingleton<IFormatAdapter, XmlFormatAdapter>();

// Prioritizare
builder.Services.AddSingleton(new PriorityGate(builder.Configuration.GetValue("Priority:MaxConcurrentRequests", 8)));

builder.Services.AddControllers(o => o.Filters.Add<FormatAdapterFilter>())
                .AddXmlSerializerFormatters();
builder.Services.AddHealthChecks();

var app = builder.Build();

var instanceName = Environment.GetEnvironmentVariable("INSTANCE_NAME") ?? Environment.MachineName;

// În Kubernetes, Service-ul împarte conexiunile, nu cererile. Gateway-ul refolosește aceeași
// conexiune, deci fără asta toate cererile ar ajunge la același pod. Activ doar în k8s.
var closeConnections = builder.Configuration.GetValue("CloseConnections", false);

// fiecare cerere e procesată pe un thread din thread pool; îl afișăm ca să se vadă concurența
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Instance"] = instanceName;
    context.Response.Headers["X-Thread-Id"] = Environment.CurrentManagedThreadId.ToString();
    if (closeConnections) context.Response.Headers.Connection = "close";
    await next();
});

app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseMiddleware<PriorityMiddleware>());

app.MapHealthChecks("/health");
app.MapControllers();

try
{
    await app.Services.GetRequiredService<EmployeeRepository>().EnsureIndexesAsync();
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Nu am putut crea indecșii MongoDB la pornire");
}

app.Run();

// face clasa Program vizibilă pentru testele de integrare (WebApplicationFactory<Program>)
public partial class Program { }
