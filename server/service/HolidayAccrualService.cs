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

    public int CountActiveDaysInMonth(
        DateOnly contractStart,
        DateOnly? contractEnd,
        int year,
        int month)
    {
        throw new NotImplementedException();
    }

    public HolidayPeriod CreateHolidayPeriod(
        Guid userId,
        VacationDetail detail,
        int year,
        int month)
    {
        throw new NotImplementedException();
    }
    // TODO (Step 2A.1): Implement CountActiveDaysInMonth(DateOnly contractStart, DateOnly? contractEnd, int year, int month)
    // 1. Guard: throw ArgumentOutOfRangeException if month is not 1..12.
    // 2. Build monthStart (day 1) and monthEnd (DateTime.DaysInMonth(year, month)).
    // 3. Clamp: effectiveStart = max(contractStart, monthStart); effectiveEnd = min(contractEnd ?? monthEnd, monthEnd).
    // 4. If effectiveEnd < effectiveStart -> return 0 (no overlap).
    // 5. Return effectiveEnd.DayNumber - effectiveStart.DayNumber + 1 (+1 because both endpoints are inclusive).

    // TODO (Step 2A.2): Implement CreateHolidayPeriod(Guid userId, VacationDetail detail, int year, int month)
    // 1. Guard: validate month (1..12) and check required nullable day/month fields on detail (throw InvalidOperationException if null).
    // 2. Resolve startYear: if month < EarningStartMonth -> year - 1, else year
    //    (e.g., Holiday Act EarningStartMonth = 9: August 2026 belongs to 2025/2026; September 2026 starts 2026/2027).
    // 3. Resolve usageStartYear: if UsageStartMonth < EarningStartMonth -> startYear + 1, else startYear.
    // 4. Build concrete DateOnly boundaries using offsets (startYear + EarningEndOffset / UsageEndOffset)
    //    and clamp day to DateTime.DaysInMonth(y, m) to stay safe on Feb 28/29.
    // 5. Return new HolidayPeriod { Id = Guid.NewGuid(), UserId = userId, AgreementId = detail.AgreementId, ... }.

    // TODO (Step 2B - Database Orchestration): Create HolidayAccrualProcessor.cs (+ IHolidayAccrualProcessor)
    // Constructor: HolidayAccrualProcessor(AppDataConnection db, IHolidayAccrualService accrualService)
    // Keep AppDataConnection out of HolidayAccrualService so UnitTests can continue calling new HolidayAccrualService().
    // Steps for AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct):
    // 1. Load active Holiday Act agreement (Title = "The holiday Act" / IsMandatory) and its VacationDetail active in (year, month)
    //    where ValidFrom <= monthEnd && (ValidTo == null || ValidTo >= monthStart).
    // 2. Load active employees (User.IsActive == true) with Contracts overlapping [monthStart..monthEnd] and their WorkSchedules.
    // 3. For each active employee:
    //    a) Compute activeDaysInMonth via accrualService.CountActiveDaysInMonth(...) and totalDays = DateTime.DaysInMonth(year, month).
    //    b) Calculate hours via accrualService.CalculateMonthlyAccrualHours(rate, schedules, activeDaysInMonth, totalDays).
    //       (Skip if hours <= 0m.)
    //    c) Get or create HolidayPeriod for (user.Id, detail.AgreementId, periodDates.EarningStart) inside a transaction.
    //    d) Check idempotency: if HolidayLedgerEntries already has a row for
    //       (HolidayPeriodId == period.Id && EntryType == MonthlyAccrual && Year == year && Month == month), skip insert.
    //    e) Otherwise insert new HolidayLedgerEntry { HolidayPeriodId = period.Id, EntryType = MonthlyAccrual, Year = year, Month = month, Hours = hours }.

    // TODO (Step 2C - Automatic Trigger & DI):
    // 1. Add MonthlyHolidayAccrualWorker : BackgroundService in server/api/ that runs on startup + PeriodicTimer (daily)
    //    and calls IHolidayAccrualProcessor inside an IServiceScopeFactory scope for completed/current month(s).
    // 2. Register IHolidayAccrualService, IHolidayAccrualProcessor, and AddHostedService<MonthlyHolidayAccrualWorker>() in server/api/Program.cs.
}