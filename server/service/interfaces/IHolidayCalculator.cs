using infra.Entities;
using service.DTOs;

namespace service;

public interface IHolidayCalculator
{
    HolidayDeductionResult CalculateDeduction(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<Contract> contracts,
        IReadOnlySet<DateOnly> closedDays);
    
    //calculates the hour delta to append as a ScheduleAdjustment ledger entry
    //to accumulated holiday days remain constant after a weekly-hours change
    decimal CalculateScheduleConversionDelta(
        decimal currentAvailableHours,
        decimal oldWeeklyHours,
        decimal newWeeklyHours);

    bool CanCoverWithDebt(
        decimal availableHours,
        decimal hoursDeducted,
        decimal maxDebtHours,
        decimal remainingAccrualUntilPeriodEnd);
    
}
