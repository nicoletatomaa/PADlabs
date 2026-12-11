using EmployeesApi.Formatting;
using EmployeesApi.Models;
using Microsoft.AspNetCore.Mvc;

namespace EmployeesApi.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController : ControllerBase
{
    private readonly FormatSettings _settings;

    public SettingsController(FormatSettings settings) => _settings = settings;

    // GET /api/settings/format
    [HttpGet("format")]
    public async Task<ActionResult<FormatSetting>> GetFormat() =>
        Ok(new FormatSetting { Format = await _settings.GetDefaultAsync() });

    // PUT /api/settings/format   { "format": "xml" }
    [HttpPut("format")]
    public async Task<ActionResult<FormatSetting>> SetFormat([FromBody] FormatSetting body)
    {
        if (!FormatSettings.IsKnown(body.Format))
            return BadRequest(new ApiMessage("Formatul trebuie să fie 'json' sau 'xml'"));

        await _settings.SetDefaultAsync(body.Format);
        return Ok(new FormatSetting { Format = body.Format.ToLowerInvariant() });
    }
}
