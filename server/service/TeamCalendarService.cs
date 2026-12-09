using service.DTOs;
using service.interfaces;

namespace service;

public class TeamCalendarService : ITeamCalendarService
{
    public Task<List<TeamAbsenceDto>> GetApprovedAbsencesAsync(
        int year,
        CancellationToken ct = default)
    {
        throw new NotImplementedException();
    }
}