using infra.Entities;

namespace service.interfaces;

public interface IHolidayAccrualService
{
    decimal CalculateMonthlyAccrualHours(
        decimal rate,
        IReadOnlyCollection<WorkSchedule> schedules,
        int activeDaysInMonth,
        int totalDaysInMonth);
}