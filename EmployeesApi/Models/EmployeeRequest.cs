using System.ComponentModel.DataAnnotations;

namespace EmployeesApi.Models;

public class EmployeeRequest
{
    [Required, StringLength(50)] public string FirstName { get; set; } = "";
    [Required, StringLength(50)] public string LastName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Department { get; set; } = "";
    [Required] public string Position { get; set; } = "";
    [Range(0, 1_000_000)] public decimal Salary { get; set; }
    public DateTime HireDate { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    public Employee ToEntity(string? id = null) => new()
    {
        Id = id,
        FirstName = FirstName.Trim(),
        LastName = LastName.Trim(),
        Email = Email.Trim().ToLowerInvariant(),
        Department = Department.Trim(),
        Position = Position.Trim(),
        Salary = Salary,
        HireDate = DateTime.SpecifyKind(HireDate, DateTimeKind.Utc),
        IsActive = IsActive
    };
}
