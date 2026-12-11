using System.Diagnostics;

namespace EmployeesApi.Priority;

public class PriorityMiddleware
{
    private readonly RequestDelegate _next;
    private readonly PriorityGate _gate;

    public PriorityMiddleware(RequestDelegate next, PriorityGate gate)
    {
        _next = next;
        _gate = gate;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var priority = Parse(context.Request.Headers["X-Priority"].ToString());
        var waited = Stopwatch.StartNew();

        await _gate.WaitAsync(priority, context.RequestAborted);

        context.Response.Headers["X-Priority"] = priority.ToString();
        context.Response.Headers["X-Queue-Wait-Ms"] = waited.ElapsedMilliseconds.ToString();

        try
        {
            await _next(context);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static RequestPriority Parse(string value) =>
        Enum.TryParse<RequestPriority>(value, ignoreCase: true, out var p) && Enum.IsDefined(p)
            ? p
            : RequestPriority.Normal;
}
