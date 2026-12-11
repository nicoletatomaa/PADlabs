using System.Text.RegularExpressions;
using EmployeesApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EmployeesApi.Repositories;

public class EmployeeRepository
{
    private readonly IMongoCollection<Employee> _collection;

    public EmployeeRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<Employee>("employees");
    }

    // Aceiași indecși ca în mongo/seed.js. Necesari când baza e una nouă (ex. MongoDB Atlas),
    // unde scriptul de seed nu rulează: fără indexul unic pe email nu am primi 409 la duplicat.
    public Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var keys = Builders<Employee>.IndexKeys;
        return _collection.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<Employee>(keys.Ascending(e => e.Email), new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<Employee>(keys.Ascending(e => e.Department).Ascending(e => e.Salary)),
            new CreateIndexModel<Employee>(keys.Ascending(e => e.LastName)),
            new CreateIndexModel<Employee>(keys.Ascending(e => e.HireDate))
        }, ct);
    }

    public async Task<PagedResult<Employee>> SearchAsync(EmployeeFilter f, CancellationToken ct)
    {
        var b = Builders<Employee>.Filter;
        var filter = b.Empty;

        if (!string.IsNullOrWhiteSpace(f.Name))
        {
            var rx = new BsonRegularExpression(Regex.Escape(f.Name.Trim()), "i");
            filter &= b.Or(b.Regex(e => e.FirstName, rx), b.Regex(e => e.LastName, rx));
        }
        if (!string.IsNullOrWhiteSpace(f.Department)) filter &= b.Eq(e => e.Department, f.Department);
        if (!string.IsNullOrWhiteSpace(f.Position)) filter &= b.Eq(e => e.Position, f.Position);
        if (f.MinSalary.HasValue) filter &= b.Gte(e => e.Salary, f.MinSalary.Value);
        if (f.MaxSalary.HasValue) filter &= b.Lte(e => e.Salary, f.MaxSalary.Value);
        if (f.HiredAfter.HasValue)
            filter &= b.Gte(e => e.HireDate, DateTime.SpecifyKind(f.HiredAfter.Value, DateTimeKind.Utc));
        if (f.HiredBefore.HasValue)
            filter &= b.Lte(e => e.HireDate, DateTime.SpecifyKind(f.HiredBefore.Value, DateTimeKind.Utc));
        if (f.IsActive.HasValue) filter &= b.Eq(e => e.IsActive, f.IsActive.Value);

        var sortField = f.SortBy.ToLowerInvariant() switch
        {
            "firstname" => "firstName",
            "salary" => "salary",
            "hiredate" => "hireDate",
            "department" => "department",
            _ => "lastName"
        };
        var sort = f.SortDir.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? Builders<Employee>.Sort.Descending(sortField)
            : Builders<Employee>.Sort.Ascending(sortField);

        var totalTask = _collection.CountDocumentsAsync(filter, cancellationToken: ct);
        var items = await _collection.Find(filter).Sort(sort).Skip(f.Offset).Limit(f.Limit).ToListAsync(ct);

        return new PagedResult<Employee>
        {
            Total = await totalTask,
            Offset = f.Offset,
            Limit = f.Limit,
            Items = items
        };
    }

    public async Task<Employee?> GetByIdAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        return await _collection.Find(e => e.Id == id).FirstOrDefaultAsync(ct);
    }

    public async Task<Employee> CreateAsync(Employee employee, CancellationToken ct)
    {
        employee.Id = ObjectId.GenerateNewId().ToString();
        await _collection.InsertOneAsync(employee, cancellationToken: ct);
        return employee;
    }

    public async Task<bool> UpdateAsync(string id, Employee employee, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        employee.Id = id;
        var result = await _collection.ReplaceOneAsync(e => e.Id == id, employee, cancellationToken: ct);
        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var result = await _collection.DeleteOneAsync(e => e.Id == id, ct);
        return result.DeletedCount > 0;
    }
}
