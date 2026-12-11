using EmployeesApi.Caching;

namespace EmployeesApi.Formatting;

public class FormatSettings
{
    private const string Key = "settings:response-format";
    private readonly RedisCache _cache;
    private volatile string _localDefault = "json";

    public FormatSettings(RedisCache cache) => _cache = cache;

    public static bool IsKnown(string? format) =>
        format is not null && (format.Equals("json", StringComparison.OrdinalIgnoreCase)
                            || format.Equals("xml", StringComparison.OrdinalIgnoreCase));

    public async Task<string> GetDefaultAsync() =>
        (await _cache.GetStringAsync(Key)) ?? _localDefault;

    public async Task SetDefaultAsync(string format)
    {
        _localDefault = format.ToLowerInvariant();
        await _cache.SetStringAsync(Key, _localDefault);
    }
}
