using infra.Entities;

namespace service.interfaces;

public interface IHolidayAccrualService
{
    decimal CalculateMonthlyAccrualHours(
        decimal rate,
        IReadOnlyCollection<WorkSchedule> schedules,
        int activeDaysInMonth,
        int totalDaysInMonth,
        string unit = "DAYS"); // "DAYS" or "HOURS"

    // TODO (Step 2A.1): int CountActiveDaysInMonth(DateOnly contractStart, DateOnly? contractEnd, int year, int month)
    // Purpose: Compute how many calendar days a contract overlaps with (year, month) so CalculateMonthlyAccrualHours
    // gets the exact activeDaysInMonth (including mid-month hires/exits and 0 when out of range).

    int CountActiveDaysInMonth(
        DateOnly contractStart,
        DateOnly? contractEnd,
        int year,
        int month);

    HolidayPeriod CreateHolidayPeriod(
        Guid userId,
        VacationDetail detail,
        int year,
        int month);
    // TODO (Step 2A.2): HolidayPeriod CreateHolidayPeriod(Guid userId, VacationDetail detail, int year, int month)
    // Purpose: Convert abstract VacationDetail day/month/offset rules into a concrete HolidayPeriod entity
    // (EarningStart..UsageEnd) for (userId, year, month) so DB orchestration can insert missing period rows.
}