using System.Collections.Concurrent;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace EmployeesApi.Formatting;

public class XmlFormatAdapter : IFormatAdapter
{
    // colecție thread-safe: mai multe cereri concurente pot cere același serializer
    private static readonly ConcurrentDictionary<Type, XmlSerializer> Serializers = new();

    public string Format => "xml";
    public string ContentType => "application/xml; charset=utf-8";

    public string Serialize(object value, Type type)
    {
        var serializer = Serializers.GetOrAdd(type, t => new XmlSerializer(t));
        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };

        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
        {
            serializer.Serialize(writer, value);
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
