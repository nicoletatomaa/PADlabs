using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MongoDb;
using Testcontainers.Redis;

namespace EmployeesApi.Tests.Integration;

// Pornește MongoDB și Redis reale în containere Docker (Testcontainers)
// și API-ul în memorie, conectat la ele. Containerele sunt șterse la final.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MongoDbContainer _mongo = new MongoDbBuilder().WithImage("mongo:7").Build();
    private readonly RedisContainer _redis = new RedisBuilder().WithImage("redis:7-alpine").Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_mongo.StartAsync(), _redis.StartAsync());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Mongo:ConnectionString", _mongo.GetConnectionString());
        builder.UseSetting("Mongo:Database", "warehouse_tests");
        builder.UseSetting("Redis:ConnectionString", _redis.GetConnectionString());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _mongo.DisposeAsync();
        await _redis.DisposeAsync();
        await base.DisposeAsync();
    }
}
