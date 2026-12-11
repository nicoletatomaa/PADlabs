using System.ComponentModel.DataAnnotations;

namespace EmployeesApi.Models;

public class FormatSetting
{
    [Required] public string Format { get; set; } = "json";
}
