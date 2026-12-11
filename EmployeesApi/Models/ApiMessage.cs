namespace EmployeesApi.Models;

public class ApiMessage
{
    public string Message { get; set; } = "";
    public ApiMessage() { }
    public ApiMessage(string message) => Message = message;
}
