using System.Net.Http.Json;
using ModelContextProtocol;

namespace EmployeesMcp;

// Client HTTP subțire peste API. Întoarce corpul răspunsului (JSON) ca text,
// iar la erori aruncă McpException: Claude vede mesajul API-ului și că tool-ul a eșuat.
public class EmployeesApiClient(HttpClient http)
{
    public Task<string> GetAsync(string url, CancellationToken ct) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, url), ct);

    public Task<string> PostAsync(string url, object body, CancellationToken ct) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) }, ct);

    public Task<string> PutAsync(string url, object body, CancellationToken ct) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) }, ct);

    public Task<string> DeleteAsync(string url, CancellationToken ct) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Delete, url), ct);

    private async Task<string> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new McpException($"API-ul nu răspunde la {http.BaseAddress}: {ex.Message}");
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new McpException($"HTTP {(int)response.StatusCode} {response.StatusCode}: {body}");

        return string.IsNullOrWhiteSpace(body) ? $"HTTP {(int)response.StatusCode} {response.StatusCode}" : body;
    }
}
