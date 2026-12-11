namespace EmployeesApi.Models;

public class PagedResult<T>
{
    public long Total { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; }
    public List<T> Items { get; set; } = new();
}
