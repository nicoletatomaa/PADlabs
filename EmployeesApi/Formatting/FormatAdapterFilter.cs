using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EmployeesApi.Formatting;

// Prioritate: ?format=xml  >  header X-Format  >  header Accept  >  flag global din Redis
public class FormatAdapterFilter : IAsyncResultFilter
{
    private readonly IEnumerable<IFormatAdapter> _adapters;
    private readonly FormatSettings _settings;

    public FormatAdapterFilter(IEnumerable<IFormatAdapter> adapters, FormatSettings settings)
    {
        _adapters = adapters;
        _settings = settings;
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: not null } objectResult)
        {
            var format = await ResolveFormatAsync(context.HttpContext);
            var adapter = _adapters.First(a => a.Format == format);

            try
            {
                var body = adapter.Serialize(objectResult.Value, objectResult.Value.GetType());

                if (objectResult is CreatedResult created && created.Location is not null)
                    context.HttpContext.Response.Headers.Location = created.Location;

                context.HttpContext.Response.Headers["X-Response-Format"] = adapter.Format;
                context.Result = new ContentResult
                {
                    Content = body,
                    ContentType = adapter.ContentType,
                    StatusCode = objectResult.StatusCode ?? StatusCodes.Status200OK
                };
            }
            catch (InvalidOperationException)
            {
                // tipul nu poate fi serializat în XML (ex. ValidationProblemDetails) -> rămâne JSON
            }
        }

        await next();
    }

    private async Task<string> ResolveFormatAsync(HttpContext http)
    {
        var query = http.Request.Query["format"].ToString();
        if (FormatSettings.IsKnown(query)) return query.ToLowerInvariant();

        var header = http.Request.Headers["X-Format"].ToString();
        if (FormatSettings.IsKnown(header)) return header.ToLowerInvariant();

        var accept = http.Request.Headers.Accept.ToString();
        if (accept.Contains("application/xml", StringComparison.OrdinalIgnoreCase)) return "xml";
        if (accept.Contains("application/json", StringComparison.OrdinalIgnoreCase)) return "json";

        return await _settings.GetDefaultAsync();
    }
}
