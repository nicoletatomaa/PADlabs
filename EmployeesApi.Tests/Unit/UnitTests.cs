using EmployeesApi.Caching;
using EmployeesApi.Formatting;
using EmployeesApi.Models;
using EmployeesApi.Priority;
using Microsoft.Extensions.Logging.Abstractions;

namespace EmployeesApi.Tests.Unit;

// Unit tests: verifică o singură clasă, fără MongoDB, Redis sau HTTP.
public class UnitTests
{
    private static CircuitBreaker NewBreaker(TimeSpan openDuration) =>
        new(failureThreshold: 3, openDuration, NullLogger<CircuitBreaker>.Instance);

    // 1
    [Fact]
    public async Task CircuitBreaker_DupaTreiEsecuri_SeDeschideSiNuMaiApeleazaActiunea()
    {
        var breaker = NewBreaker(TimeSpan.FromMinutes(1));
        var calls = 0;
        Task<int> Failing() { calls++; throw new InvalidOperationException("Redis căzut"); }

        for (var i = 0; i < 3; i++)
            Assert.Equal(-1, await breaker.ExecuteAsync(Failing, fallback: -1));

        Assert.Equal(CircuitState.Open, breaker.State);

        // circuitul e deschis: întoarce direct fallback, fără să mai încerce Redis
        Assert.Equal(-1, await breaker.ExecuteAsync(Failing, fallback: -1));
        Assert.Equal(3, calls);
    }

    // 2
    [Fact]
    public async Task CircuitBreaker_DupaExpirareaTimpului_CerereaReusitaIlInchide()
    {
        var breaker = NewBreaker(TimeSpan.FromMilliseconds(50));
        for (var i = 0; i < 3; i++)
            await breaker.ExecuteAsync<int>(() => throw new InvalidOperationException(), 0);
        Assert.Equal(CircuitState.Open, breaker.State);

        await Task.Delay(100);
        var result = await breaker.ExecuteAsync(() => Task.FromResult(42), 0);

        Assert.Equal(42, result);
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    // 3
    [Fact]
    public async Task PriorityGate_CandEstePlin_ElibereazaIntaiCerereaHigh()
    {
        var gate = new PriorityGate(maxConcurrent: 1);
        await gate.WaitAsync(RequestPriority.Normal, CancellationToken.None); // ocupă singurul loc

        var low = gate.WaitAsync(RequestPriority.Low, CancellationToken.None);   // sosește prima
        var high = gate.WaitAsync(RequestPriority.High, CancellationToken.None); // sosește a doua

        gate.Release();
        await high.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.True(high.IsCompletedSuccessfully);
        Assert.False(low.IsCompleted);

        gate.Release();
        await low.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.True(low.IsCompletedSuccessfully);
    }

    // 4
    [Fact]
    public void XmlFormatAdapter_SerializeazaAngajatulCuRadacinaEmployee()
    {
        var adapter = new XmlFormatAdapter();
        var employee = new Employee { Id = "1", FirstName = "Ion", LastName = "Popescu", Salary = 15000m };

        var xml = adapter.Serialize(employee, typeof(Employee));

        Assert.Equal("xml", adapter.Format);
        Assert.Contains("<employee", xml);
        Assert.Contains("<FirstName>Ion</FirstName>", xml);
        Assert.Contains("<Salary>15000</Salary>", xml);
    }

    // 5
    [Fact]
    public void EmployeeRequest_ToEntity_CurataDateleSiNormalizeazaEmailul()
    {
        var request = new EmployeeRequest
        {
            FirstName = "  Maria ",
            LastName = " Rusu",
            Email = "  Maria.Rusu@Company.MD ",
            Department = "IT ",
            Position = " Developer",
            Salary = 20000m,
            HireDate = new DateTime(2024, 5, 1)
        };

        var entity = request.ToEntity("abc");

        Assert.Equal("abc", entity.Id);
        Assert.Equal("Maria", entity.FirstName);
        Assert.Equal("Rusu", entity.LastName);
        Assert.Equal("maria.rusu@company.md", entity.Email);
        Assert.Equal("IT", entity.Department);
        Assert.Equal(DateTimeKind.Utc, entity.HireDate.Kind);
    }
}
