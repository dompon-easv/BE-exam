using infra.Entities;

namespace service.DTOs;

public record TeamCalendarEntryDto(
    Guid Id,
    Guid UserId,
    string EmployeeName,
    DateOnly StartDate,
    DateOnly EndDate,
    HolidayRequestStatus Status // only Approved
);