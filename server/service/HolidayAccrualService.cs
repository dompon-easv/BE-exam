using infra.Entities;
using service.interfaces;

namespace service;

public class HolidayAccrualService : IHolidayAccrualService
{
    public decimal CalculateMonthlyAccrualHours(decimal rate,
        IReadOnlyCollection<WorkSchedule> schedules,
        int activeDaysInMonth,
        int totalDaysInMonth)
    {
        if (totalDaysInMonth <= 0)
            throw new ArgumentOutOfRangeException(nameof(totalDaysInMonth), "Total days in month must be positive.");
        
        if (activeDaysInMonth < 0 || activeDaysInMonth > totalDaysInMonth)
            throw new ArgumentOutOfRangeException(nameof(activeDaysInMonth),
                "Active days must be between 0 and total days in a month. ");

        if (rate <= 0 || activeDaysInMonth == 0 || schedules.Count == 0)
            return 0.00m;

        decimal weeklyHours = schedules
            .Where(s => s.Weekday is >= 1 and <= 5 && s.Hours > 0m)
            .Sum(s => s.Hours);

        if (weeklyHours <= 0m)
            return 0.00m;

        decimal earnedDays = activeDaysInMonth == totalDaysInMonth
            ? rate
            : Math.Min(rate, 0.07m * activeDaysInMonth);

        decimal averageDailyHours = weeklyHours / 5m;
        return Math.Round(earnedDays * averageDailyHours, 2, MidpointRounding.AwayFromZero);

    }
}