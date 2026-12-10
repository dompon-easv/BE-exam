namespace service.DTOs;

public record HolidayPeriodBalanceDto(
    Guid PeriodId,
    string AgreementTitle,
    DateOnly EarningStart,
    DateOnly EarningEnd,
    DateOnly UsageStart,
    DateOnly UsageEnd,
    decimal TotalAccruedHours,
    decimal TransferredHours, // positive or negative
    decimal UsedHours, // approved and pending together
    decimal AvailableHours, // accrued + transferred - used
bool IsProjected = false
    );

public record HolidayBalanceResponseDto(
    Guid UserId,
    List<HolidayPeriodBalanceDto> Periods
);