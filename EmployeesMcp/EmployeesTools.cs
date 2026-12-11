using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace EmployeesMcp;

// Câte un tool pentru fiecare endpoint al API-ului (7 endpoint-uri -> 7 tool-uri).
[McpServerToolType]
public class EmployeesTools(EmployeesApiClient api)
{
    // GET /api/employees
    [McpServerTool(Name = "list_employees", ReadOnly = true, Idempotent = true)]
    [Description("Caută angajați cu filtre, sortare și paginare. Întoarce { total, offset, limit, items }.")]
    public Task<string> ListEmployees(
        [Description("Caută în prenume sau nume (fără diferență între litere mari/mici)")] string? name = null,
        [Description("Departamentul exact, ex. IT, HR, Finance, Marketing, Sales, Logistics")] string? department = null,
        [Description("Funcția exactă, ex. Developer")] string? position = null,
        [Description("Salariul minim")] decimal? minSalary = null,
        [Description("Salariul maxim")] decimal? maxSalary = null,
        [Description("Angajați după data (yyyy-MM-dd)")] string? hiredAfter = null,
        [Description("Angajați înainte de data (yyyy-MM-dd)")] string? hiredBefore = null,
        [Description("true = doar activi, false = doar inactivi")] bool? isActive = null,
        [Description("Câmpul de sortare: lastName, firstName, salary, hireDate, department")] string? sortBy = null,
        [Description("asc sau desc")] string? sortDir = null,
        [Description("Câte rezultate să sară (paginare)")] int? offset = null,
        [Description("Câte rezultate să întoarcă, între 1 și 100 (implicit 10)")] int? limit = null,
        CancellationToken ct = default)
    {
        var query = new Dictionary<string, string?>
        {
            ["name"] = name,
            ["department"] = department,
            ["position"] = position,
            ["minSalary"] = minSalary?.ToString(CultureInfo.InvariantCulture),
            ["maxSalary"] = maxSalary?.ToString(CultureInfo.InvariantCulture),
            ["hiredAfter"] = hiredAfter,
            ["hiredBefore"] = hiredBefore,
            ["isActive"] = isActive?.ToString().ToLowerInvariant(),
            ["sortBy"] = sortBy,
            ["sortDir"] = sortDir,
            ["offset"] = offset?.ToString(CultureInfo.InvariantCulture),
            ["limit"] = limit?.ToString(CultureInfo.InvariantCulture)
        };
        var qs = string.Join("&", query.Where(p => !string.IsNullOrWhiteSpace(p.Value))
                                       .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));
        return api.GetAsync(qs.Length == 0 ? "api/employees" : $"api/employees?{qs}", ct);
    }

    // GET /api/employees/{id}
    [McpServerTool(Name = "get_employee", ReadOnly = true, Idempotent = true)]
    [Description("Întoarce un angajat după id (ObjectId MongoDB, 24 de caractere hex).")]
    public Task<string> GetEmployee(
        [Description("Id-ul angajatului")] string id,
        CancellationToken ct = default) =>
        api.GetAsync($"api/employees/{Uri.EscapeDataString(id)}", ct);

    // POST /api/employees
    [McpServerTool(Name = "create_employee", Destructive = false)]
    [Description("Creează un angajat nou. Email-ul trebuie să fie unic. Întoarce angajatul creat, cu id.")]
    public Task<string> CreateEmployee(
        [Description("Prenumele (max 50 caractere)")] string firstName,
        [Description("Numele de familie (max 50 caractere)")] string lastName,
        [Description("Email unic")] string email,
        [Description("Departamentul, ex. IT")] string department,
        [Description("Funcția, ex. Developer")] string position,
        [Description("Salariul, între 0 și 1000000")] decimal salary,
        [Description("Data angajării (yyyy-MM-dd); implicit azi")] string? hireDate = null,
        [Description("Dacă angajatul e activ (implicit true)")] bool isActive = true,
        CancellationToken ct = default) =>
        api.PostAsync("api/employees",
            Body(firstName, lastName, email, department, position, salary, hireDate, isActive), ct);

    // PUT /api/employees/{id}
    [McpServerTool(Name = "update_employee", Idempotent = true)]
    [Description("Modifică un angajat existent. Numele, email-ul, departamentul, funcția și salariul se trimit mereu (folosește get_employee întâi); data angajării și statusul se păstrează dacă nu le trimiți.")]
    public async Task<string> UpdateEmployee(
        [Description("Id-ul angajatului")] string id,
        [Description("Prenumele")] string firstName,
        [Description("Numele de familie")] string lastName,
        [Description("Email unic")] string email,
        [Description("Departamentul")] string department,
        [Description("Funcția")] string position,
        [Description("Salariul")] decimal salary,
        [Description("Data angajării (yyyy-MM-dd); dacă lipsește, rămâne cea existentă")] string? hireDate = null,
        [Description("Dacă angajatul e activ; dacă lipsește, rămâne valoarea existentă")] bool? isActive = null,
        CancellationToken ct = default)
    {
        // PUT înlocuiește tot documentul: câmpurile netrimise le păstrăm din angajatul existent,
        // altfel o simplă mărire de salariu ar reseta data angajării la azi și statusul la activ
        if (hireDate is null || isActive is null)
        {
            using var current = JsonDocument.Parse(await api.GetAsync($"api/employees/{Uri.EscapeDataString(id)}", ct));
            hireDate ??= current.RootElement.GetProperty("hireDate").GetString();
            isActive ??= current.RootElement.GetProperty("isActive").GetBoolean();
        }

        return await api.PutAsync($"api/employees/{Uri.EscapeDataString(id)}",
            Body(firstName, lastName, email, department, position, salary, hireDate, isActive.Value), ct);
    }

    // DELETE /api/employees/{id}
    [McpServerTool(Name = "delete_employee", Destructive = true, Idempotent = true)]
    [Description("Șterge definitiv un angajat după id.")]
    public async Task<string> DeleteEmployee(
        [Description("Id-ul angajatului")] string id,
        CancellationToken ct = default)
    {
        await api.DeleteAsync($"api/employees/{Uri.EscapeDataString(id)}", ct);
        return $"Angajatul {id} a fost șters.";
    }

    // GET /api/settings/format
    [McpServerTool(Name = "get_response_format", ReadOnly = true, Idempotent = true)]
    [Description("Întoarce formatul implicit al răspunsurilor API-ului (json sau xml).")]
    public Task<string> GetResponseFormat(CancellationToken ct = default) =>
        api.GetAsync("api/settings/format", ct);

    // PUT /api/settings/format
    [McpServerTool(Name = "set_response_format", Idempotent = true)]
    [Description("Schimbă formatul implicit al răspunsurilor API-ului pentru toți clienții: json sau xml.")]
    public Task<string> SetResponseFormat(
        [Description("json sau xml")] string format,
        CancellationToken ct = default) =>
        api.PutAsync("api/settings/format", new { format }, ct);

    private static object Body(string firstName, string lastName, string email, string department,
        string position, decimal salary, string? hireDate, bool isActive) => new
    {
        firstName,
        lastName,
        email,
        department,
        position,
        salary,
        hireDate = string.IsNullOrWhiteSpace(hireDate)
            ? DateTime.UtcNow.Date
            : DateTime.Parse(hireDate, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
        isActive
    };
}
