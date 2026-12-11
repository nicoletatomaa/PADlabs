using System.Text.Json.Nodes;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Ocelot.Provider.Polly;

var builder = WebApplication.CreateBuilder(args);

// Render (cloud) dă portul pe care trebuie să asculte aplicația în variabila PORT.
// Local / docker-compose variabila nu există și rămâne portul implicit (8080).
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Configuration.AddJsonFile(OcelotConfigFile(), optional: false, reloadOnChange: true);
builder.Services.AddOcelot(builder.Configuration).AddPolly();

var app = builder.Build();
await app.UseOcelot();
app.Run();

// În docker-compose gateway-ul trimite cererile la api1/api2/api3 (ocelot.json).
// În cloud, variabila OCELOT_API_URL (ex. http://employees-api-lab4.runasp.net) înlocuiește
// destinația tuturor rutelor cu API-ul din cloud.
static string OcelotConfigFile()
{
    var apiUrl = Environment.GetEnvironmentVariable("OCELOT_API_URL");
    if (string.IsNullOrWhiteSpace(apiUrl)) return "ocelot.json";

    var api = new Uri(apiUrl);
    var config = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ocelot.json")))!;
    foreach (var route in config["Routes"]!.AsArray())
    {
        route!["DownstreamScheme"] = api.Scheme;
        route["DownstreamHostAndPorts"] = new JsonArray(new JsonObject { ["Host"] = api.Host, ["Port"] = api.Port });

        // site-ul gratuit al API-ului se oprește când nu are trafic; prima cerere (pornire la rece)
        // poate dura peste 5 s, deci în cloud permitem până la 30 s înainte de 503
        if (route["QoSOptions"] is JsonObject qos)
            qos["TimeoutValue"] = 30000;
    }

    var file = Path.Combine(Path.GetTempPath(), "ocelot.cloud.json");
    File.WriteAllText(file, config.ToJsonString(new() { WriteIndented = true }));
    return file;
}
