using EmployeesApi.Caching;
using EmployeesApi.Models;
using EmployeesApi.Repositories;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace EmployeesApi.Controllers;

[ApiController]
[Route("api/employees")]
public class EmployeesController : ControllerBase
{
    private readonly EmployeeRepository _repository;
    private readonly RedisCache _cache;

    public EmployeesController(EmployeeRepository repository, RedisCache cache)
    {
        _repository = repository;
        _cache = cache;
    }

    // GET /api/employees?department=IT&minSalary=20000&sortBy=salary&sortDir=desc&offset=0&limit=10
    [HttpGet]
    public async Task<ActionResult<PagedResult<Employee>>> GetAll([FromQuery] EmployeeFilter filter, CancellationToken ct)
    {
        var key = await _cache.ListKeyAsync(filter.ToCacheKey());
        var cached = await _cache.GetAsync<PagedResult<Employee>>(key);
        if (cached is not null)
        {
            Response.Headers["X-Cache"] = "HIT";
            return Ok(cached);
        }

        var result = await _repository.SearchAsync(filter, ct);
        await _cache.SetAsync(key, result);
        Response.Headers["X-Cache"] = CacheStatus();
        return Ok(result);
    }

    // GET /api/employees/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<Employee>> GetById(string id, CancellationToken ct)
    {
        var key = RedisCache.EmployeeKey(id);
        var cached = await _cache.GetAsync<Employee>(key);
        if (cached is not null)
        {
            Response.Headers["X-Cache"] = "HIT";
            return Ok(cached);
        }

        var employee = await _repository.GetByIdAsync(id, ct);
        if (employee is null) return NotFound(new ApiMessage($"Angajatul {id} nu există"));

        await _cache.SetAsync(key, employee);
        Response.Headers["X-Cache"] = CacheStatus();
        return Ok(employee);
    }

    // POST /api/employees
    [HttpPost]
    public async Task<ActionResult<Employee>> Create([FromBody] EmployeeRequest request, CancellationToken ct)
    {
        try
        {
            var employee = await _repository.CreateAsync(request.ToEntity(), ct);
            await _cache.InvalidateListsAsync();
            return Created($"/api/employees/{employee.Id}", employee);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return Conflict(new ApiMessage($"Email-ul {request.Email} este deja folosit"));
        }
    }

    // PUT /api/employees/{id}
    [HttpPut("{id}")]
    public async Task<ActionResult<Employee>> Update(string id, [FromBody] EmployeeRequest request, CancellationToken ct)
    {
        var employee = request.ToEntity(id);
        try
        {
            if (!await _repository.UpdateAsync(id, employee, ct))
                return NotFound(new ApiMessage($"Angajatul {id} nu există"));
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return Conflict(new ApiMessage($"Email-ul {request.Email} este deja folosit"));
        }

        await _cache.RemoveAsync(RedisCache.EmployeeKey(id));
        await _cache.InvalidateListsAsync();
        return Ok(employee);
    }

    // DELETE /api/employees/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (!await _repository.DeleteAsync(id, ct))
            return NotFound(new ApiMessage($"Angajatul {id} nu există"));

        await _cache.RemoveAsync(RedisCache.EmployeeKey(id));
        await _cache.InvalidateListsAsync();
        return NoContent();
    }

    private string CacheStatus() => _cache.State == CircuitState.Open ? "BYPASS" : "MISS";
}
