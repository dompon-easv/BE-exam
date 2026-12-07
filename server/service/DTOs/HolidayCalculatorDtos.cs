namespace service.DTOs;

public readonly record struct HolidayDeductionResult(
    int WorkingDays,
    decimal HoursDeducted);