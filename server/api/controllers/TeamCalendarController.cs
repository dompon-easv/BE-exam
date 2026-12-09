using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service.DTOs;
using service.interfaces;

namespace api.controllers;


[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TeamCalendarController(ITeamCalendarService calendarService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<TeamAbsenceDto>>> GetApprovedAbsences(
        [FromQuery] int? year,
        CancellationToken ct)
    {
        int targetYear = year ?? DateTime.UtcNow.Year;
        var absence = await calendarService.GetApprovedAbsencesAsync(targetYear, ct);
        return Ok(absence);
    }
}