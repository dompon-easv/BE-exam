namespace service.DTOs;

public record TeamAbsenceDto(
    Guid UserId,
    string EmployeeName,
    DateOnly StartDate,
    DateOnly EndDate
    );