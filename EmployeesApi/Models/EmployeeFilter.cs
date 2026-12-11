using System.ComponentModel.DataAnnotations;

namespace EmployeesApi.Models;

public class EmployeeFilter
{
    public string? Name { get; set; }
    public string? Department { get; set; }
    public string? Position { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
    public DateTime? HiredAfter { get; set; }
    public DateTime? HiredBefore { get; set; }
    public bool? IsActive { get; set; }

    public string SortBy { get; set; } = "lastName";
    public string SortDir { get; set; } = "asc";

    [Range(0, int.MaxValue)] public int Offset { get; set; } = 0;
    [Range(1, 100)] public int Limit { get; set; } = 10;

    public string ToCacheKey() => string.Join("|",
        Name?.ToLowerInvariant(), Department?.ToLowerInvariant(), Position?.ToLowerInvariant(),
        MinSalary, MaxSalary,
        HiredAfter?.ToString("yyyy-MM-dd"), HiredBefore?.ToString("yyyy-MM-dd"),
        IsActive, SortBy.ToLowerInvariant(), SortDir.ToLowerInvariant(), Offset, Limit);
}
