using System.Xml.Serialization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace EmployeesApi.Models;

[XmlRoot("employee")]
public class Employee
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Department { get; set; } = "";
    public string Position { get; set; } = "";

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Salary { get; set; }

    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; } = true;
}
