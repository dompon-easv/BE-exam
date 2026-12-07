using infra.Entities;
using service.interfaces;

namespace service;

public class HolidayAccrualService : IHolidayAccrualService
{
    public decimal CalculateMonthlyAccrualHours(
        decimal rate,
        IReadOnlyCollection<WorkSchedule> schedules,
        int activeDaysInMonth,
        int totalDaysInMonth,
        string unit = "DAYS")
    {
        if (totalDaysInMonth <= 0)
            throw new ArgumentOutOfRangeException(nameof(totalDaysInMonth), "Total days must be positive.");

        if (activeDaysInMonth < 0 || activeDaysInMonth > totalDaysInMonth)
            throw new ArgumentOutOfRangeException(nameof(activeDaysInMonth), "Active days out of range.");

        if (rate <= 0 || activeDaysInMonth == 0 || schedules.Count == 0)
            return 0.00m;

        // Sum scheduled Monday-Friday hours
        decimal weeklyHours = schedules
            .Where(s => s.Weekday is >= 1 and <= 5 && s.Hours > 0m)
            .Sum(s => s.Hours);

        if (weeklyHours <= 0m)
            return 0.00m;

        // 1. HOUR-BASED ACCRUAL (e.g., Week 6 / KL Agreement / Company Policies)
        if (string.Equals(unit, "HOURS", StringComparison.OrdinalIgnoreCase))
        {
            decimal fte = weeklyHours / 37.0m;
            decimal monthFraction = (decimal)activeDaysInMonth / totalDaysInMonth;

            decimal hoursAccrued = rate * fte * monthFraction;
            return Math.Round(hoursAccrued, 2, MidpointRounding.AwayFromZero);
        }

        // 2. DAY-BASED ACCRUAL (Statutory Danish Holiday Act - Ferieloven)
        decimal earnedDays = activeDaysInMonth == totalDaysInMonth
            ? rate
            : Math.Min(rate, 0.07m * activeDaysInMonth);

        decimal averageDailyHours = weeklyHours / 5.0m;
        return Math.Round(earnedDays * averageDailyHours, 2, MidpointRounding.AwayFromZero);
    }

    public int CountActiveDaysInMonth(
        DateOnly contractStart,
        DateOnly? contractEnd,
        int year,
        int month)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        DateOnly effectiveStart = contractStart > monthStart ? contractStart : monthStart;
        DateOnly effectiveEnd = (contractEnd.HasValue && contractEnd.Value < monthEnd)
            ? contractEnd.Value
            : monthEnd; 
        
        if (effectiveEnd < effectiveStart)
            return 0;

        return effectiveEnd.DayNumber - effectiveStart.DayNumber + 1;
    }

    public HolidayPeriod CreateHolidayPeriod(
        Guid userId,
        VacationDetail detail,
        int year,
        int month)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

        if (!detail.EarningStartDay.HasValue || !detail.EarningStartMonth.HasValue ||
            !detail.EarningEndDay.HasValue || !detail.EarningEndMonth.HasValue ||
            !detail.UsageStartDay.HasValue || !detail.UsageStartMonth.HasValue ||
            !detail.UsageEndDay.HasValue || !detail.UsageEndMonth.HasValue)
        {
            throw new InvalidOperationException("Vacation detail is missing required period configuration.");
        }
        
        int earnStartMonth = detail.EarningStartMonth.Value;
        int earnStartDay = detail.EarningStartDay.Value;
        
        int startYear = month < earnStartMonth ? year - 1 : year;
        int usageStartMonth = detail.UsageStartMonth.Value;
        int usageStartDay = detail.UsageStartDay.Value;
        int usageStartYear = usageStartMonth < earnStartMonth ? startYear + 1 : startYear;
        
        int earnEndYear = startYear + (detail.EarningEndOffset ?? 0);
        int usageEndYear = usageStartYear + (detail.UsageEndOffset ?? 0);
        
        DateOnly earnStart = BuildDate(startYear, earnStartMonth, earnStartDay);
        DateOnly earnEnd = BuildDate(earnEndYear, detail.EarningEndMonth.Value, detail.EarningEndDay.Value);
        DateOnly useStart = BuildDate(usageStartYear, usageStartMonth, usageStartDay);
        DateOnly useEnd = BuildDate(usageEndYear, detail.UsageEndMonth.Value, detail.UsageEndDay.Value);
        
        return new HolidayPeriod
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AgreementId = detail.AgreementId,
            EarningStart = earnStart,
            EarningEnd = earnEnd,
            UsageStart = useStart,
            UsageEnd = useEnd
        };
    }

    private static DateOnly BuildDate(int year, int month, int day)
    {
        var maxDays = DateTime.DaysInMonth(year, month);
        var dayOfMonth = Math.Clamp(day, 1, maxDays);
        return new DateOnly(year, month, dayOfMonth);
    }
}