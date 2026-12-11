namespace EmployeesApi.Formatting;

public interface IFormatAdapter
{
    string Format { get; }
    string ContentType { get; }
    string Serialize(object value, Type type);
}
