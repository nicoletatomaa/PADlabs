using System.Net;
using System.Net.Http.Json;
using EmployeesApi.Models;

namespace EmployeesApi.Tests.Integration;

// Integration tests: cereri HTTP reale prin tot API-ul (controller, filtre, middleware),
// cu MongoDB și Redis reale pornite în Docker.
public class EmployeesApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public EmployeesApiTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Format", "json");
    }

    private static EmployeeRequest NewRequest(string department = "IT") => new()
    {
        FirstName = "Ion",
        LastName = "Popescu",
        Email = $"ion.{Guid.NewGuid():N}@company.md",
        Department = department,
        Position = "Developer",
        Salary = 25000m,
        HireDate = new DateTime(2023, 3, 15, 0, 0, 0, DateTimeKind.Utc)
    };

    private async Task<Employee> CreateAsync(EmployeeRequest request)
    {
        var response = await _client.PostAsJsonAsync("/api/employees", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Employee>())!;
    }

    // 1
    [Fact]
    public async Task Post_CreeazaAngajatul_SiGetIlReturneaza()
    {
        var created = await CreateAsync(NewRequest());

        Assert.False(string.IsNullOrEmpty(created.Id));

        var fetched = await _client.GetFromJsonAsync<Employee>($"/api/employees/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Equal(created.Email, fetched.Email);
        Assert.Equal(25000m, fetched.Salary);
    }

    // 2
    [Fact]
    public async Task GetById_AngajatInexistent_Returneaza404()
    {
        var response = await _client.GetAsync("/api/employees/000000000000000000000000");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // 3
    [Fact]
    public async Task Post_EmailDuplicat_Returneaza409()
    {
        var request = NewRequest();
        await CreateAsync(request);

        var duplicate = await _client.PostAsJsonAsync("/api/employees", request);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    // 4
    [Fact]
    public async Task Put_ActualizeazaSalariul_IarDeleteStergeAngajatul()
    {
        var request = NewRequest();
        var created = await CreateAsync(request);

        request.Salary = 40000m;
        var put = await _client.PutAsJsonAsync($"/api/employees/{created.Id}", request);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await _client.GetFromJsonAsync<Employee>($"/api/employees/{created.Id}");
        Assert.Equal(40000m, updated!.Salary);

        var delete = await _client.DeleteAsync($"/api/employees/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var afterDelete = await _client.GetAsync($"/api/employees/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    // 5
    [Fact]
    public async Task GetAll_ADouaCerere_EsteServitaDinCacheRedis()
    {
        var department = $"Dep-{Guid.NewGuid():N}";
        await CreateAsync(NewRequest(department));
        var url = $"/api/employees?department={department}";

        var first = await _client.GetAsync(url);
        var second = await _client.GetAsync(url);

        Assert.Equal("MISS", first.Headers.GetValues("X-Cache").Single());
        Assert.Equal("HIT", second.Headers.GetValues("X-Cache").Single());
        var page = await second.Content.ReadFromJsonAsync<PagedResult<Employee>>();
        Assert.Equal(1, page!.Total);
    }
}
