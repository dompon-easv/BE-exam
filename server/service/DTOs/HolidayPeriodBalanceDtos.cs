namespace service.DTOs;

public record HolidayPeriodBalanceDto(
    Guid PeriodId,
    string AgreementTitle,
    DateOnly EarningStart,
    DateOnly EarningEnd,
    DateOnly UsageStart,
    DateOnly UsageEnd,
    decimal TotalAccruedHours
);

public record HolidayBalanceResponseDto(
    Guid UserId,
    List<HolidayPeriodBalanceDto> Periods
);