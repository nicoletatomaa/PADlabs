using System.Text.Json;
using StackExchange.Redis;

namespace EmployeesApi.Caching;

public class RedisCache
{
    private const string ListVersionKey = "employees:list:version";

    private readonly IConnectionMultiplexer _redis;
    private readonly CircuitBreaker _breaker;
    private readonly TimeSpan _ttl;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public RedisCache(IConnectionMultiplexer redis, CircuitBreaker breaker, IConfiguration config)
    {
        _redis = redis;
        _breaker = breaker;
        _ttl = TimeSpan.FromSeconds(config.GetValue("Redis:CacheTtlSeconds", 60));
    }

    public CircuitState State => _breaker.State;

    private IDatabase Db => _redis.GetDatabase();

    public static string EmployeeKey(string id) => $"employee:{id}";

    public Task<T?> GetAsync<T>(string key) =>
        _breaker.ExecuteAsync<T?>(async () =>
        {
            var value = await Db.StringGetAsync(key);
            return value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
        }, default);

    public Task<bool> SetAsync<T>(string key, T value) =>
        _breaker.ExecuteAsync(async () =>
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            return await Db.StringSetAsync(key, json, expiry: _ttl);
        }, false);

    public Task<bool> RemoveAsync(string key) =>
        _breaker.ExecuteAsync(() => Db.KeyDeleteAsync(key), false);

    public Task<string?> GetStringAsync(string key) =>
        _breaker.ExecuteAsync<string?>(async () =>
        {
            var value = await Db.StringGetAsync(key);
            return value.IsNullOrEmpty ? null : value.ToString();
        }, null);

    public Task<bool> SetStringAsync(string key, string value) =>
        _breaker.ExecuteAsync(() => Db.StringSetAsync(key, value), false);

    // Cheia listelor conține o versiune; la orice scriere creștem versiunea,
    // iar listele vechi devin inaccesibile și expiră singure prin TTL.
    public async Task<string> ListKeyAsync(string filterKey)
    {
        var version = await GetStringAsync(ListVersionKey) ?? "0";
        return $"employees:list:v{version}:{filterKey}";
    }

    public Task<long> InvalidateListsAsync() =>
        _breaker.ExecuteAsync(() => Db.StringIncrementAsync(ListVersionKey), 0L);
}
