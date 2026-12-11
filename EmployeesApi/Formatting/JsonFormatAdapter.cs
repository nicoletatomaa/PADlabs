using System.Text.Json;

namespace EmployeesApi.Formatting;

public class JsonFormatAdapter : IFormatAdapter
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Format => "json";
    public string ContentType => "application/json; charset=utf-8";

    public string Serialize(object value, Type type) => JsonSerializer.Serialize(value, type, Options);
}
