using service.DTOs;

namespace service.interfaces;

public interface ITeamCalendarService
{
    //returns all Approved holiday requests overlapping the specified calendar year
    Task<List<TeamAbsenceDto>> GetApprovedAbsencesAsync(
        int year,
        CancellationToken ct = default);
}