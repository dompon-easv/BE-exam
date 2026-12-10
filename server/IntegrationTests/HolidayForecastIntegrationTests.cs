using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.DependencyInjection;
using service;
using service.interfaces;

namespace integrationTests;

public class HolidayForecastIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task GetBalanceAsync_FutureDate_ProjectsHoursAndNewPeriodsWithoutPersistingToDb()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var balanceService = scope.ServiceProvider.GetRequiredService<IHolidayBalanceService>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contractStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-2);

        var user = await CreateTestEmployeeAsync(db);
        await CreateContractWithSchedulesAsync(db, user.Id, contractStart, null, dailyHours: 7.4m);

        // 1. Establish today's real persisted baseline first
        var baseline = await balanceService.GetBalanceAsync(user.Id);
        decimal baselineAccrued = baseline.Periods.Sum(p => p.TotalAccruedHours);

        var dbPeriodIdsBefore = await db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == user.Id)
            .Select(p => p.Id)
            .OrderBy(id => id)
            .ToListAsync();

        var dbEntryIdsBefore = await (
            from l in db.GetTable<HolidayLedgerEntry>()
            join p in db.GetTable<HolidayPeriod>() on l.HolidayPeriodId equals p.Id
            where p.UserId == user.Id
            select l.Id
        ).OrderBy(id => id).ToListAsync();

        Assert.NotEmpty(dbPeriodIdsBefore);
        Assert.NotEmpty(dbEntryIdsBefore);

        var currentHolidayAct = baseline.Periods
            .Where(p => p.AgreementTitle == "The Holiday Act")
            .MaxBy(p => p.EarningEnd)!;
        var forecastDate = currentHolidayAct.EarningEnd.AddMonths(1);var forecast = await balanceService.GetBalanceAsync(user.Id, forecastDate);

        // Assert: Projected hours increased and both persisted + virtual buckets are returned
        decimal forecastAccrued = forecast.Periods.Sum(p => p.TotalAccruedHours);
        Assert.True(forecastAccrued > baselineAccrued);
        Assert.Contains(forecast.Periods, p => !p.IsProjected);
        Assert.Contains(forecast.Periods, p => p.IsProjected);

        // 3. Assert: Zero new HolidayPeriod or HolidayLedgerEntry rows were saved to the DB
        var dbPeriodIdsAfter = await db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == user.Id)
            .Select(p => p.Id)
            .OrderBy(id => id)
            .ToListAsync();

        var dbEntryIdsAfter = await (
            from l in db.GetTable<HolidayLedgerEntry>()
            join p in db.GetTable<HolidayPeriod>() on l.HolidayPeriodId equals p.Id
            where p.UserId == user.Id
            select l.Id
        ).OrderBy(id => id).ToListAsync();

        Assert.Equal(dbPeriodIdsBefore, dbPeriodIdsAfter);
        Assert.Equal(dbEntryIdsBefore, dbEntryIdsAfter);

        // 4. Assert: Re-fetching today's balance right after forecasting returns the exact same baseline
        var afterForecastToday = await balanceService.GetBalanceAsync(user.Id);
        Assert.Equal(baselineAccrued, afterForecastToday.Periods.Sum(p => p.TotalAccruedHours));
    }

    [Fact]
    public async Task GetBalanceAsync_FutureDate_HidesExpiredBucketsAfterUsageEnd()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var balanceService = scope.ServiceProvider.GetRequiredService<IHolidayBalanceService>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var user = await CreateTestEmployeeAsync(db);
        await CreateContractWithSchedulesAsync(db, user.Id, today.AddMonths(-2), null, dailyHours: 7.4m);

        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The Holiday Act");

        // Seed a legacy bucket that expires 2 months from today
        var expiringUsageEnd = today.AddMonths(2);
        var expiringPeriodId = Guid.NewGuid();
        await db.InsertAsync(new HolidayPeriod
        {
            Id = expiringPeriodId,
            UserId = user.Id,
            AgreementId = holidayAct.Id,
            EarningStart = new DateOnly(2024, 9, 1),
            EarningEnd = new DateOnly(2025, 8, 31),
            UsageStart = new DateOnly(2024, 9, 1),
            UsageEnd = expiringUsageEnd
        });

        await db.InsertAsync(new HolidayLedgerEntry
        {
            Id = Guid.NewGuid(),
            HolidayPeriodId = expiringPeriodId,
            EntryType = HolidayLedgerEntryType.MonthlyAccrual,
            Hours = 15.39m,
            CreatedAt = DateTime.UtcNow
        });

        // Before UsageEnd: bucket is visible
        var beforeExpiry = await balanceService.GetBalanceAsync(user.Id, expiringUsageEnd);
        Assert.Contains(beforeExpiry.Periods, p => p.PeriodId == expiringPeriodId);

        // After UsageEnd: bucket is excluded from the forecast
        var afterExpiry = await balanceService.GetBalanceAsync(user.Id, expiringUsageEnd.AddDays(1));
        Assert.DoesNotContain(afterExpiry.Periods, p => p.PeriodId == expiringPeriodId);

        // Bucket still exists in the DB (only hidden from the projection)
        bool stillInDb = await db.GetTable<HolidayPeriod>()
            .AnyAsync(p => p.Id == expiringPeriodId);
        Assert.True(stillInDb);
    }
    
    [Fact]
    public async Task GetBalanceAsync_InvalidForecastDates_ThrowsInvalidOperationException()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var balanceService = scope.ServiceProvider.GetRequiredService<IHolidayBalanceService>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var user = await CreateTestEmployeeAsync(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            balanceService.GetBalanceAsync(user.Id, today.AddDays(-1)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            balanceService.GetBalanceAsync(user.Id, today.AddYears(2).AddDays(1)));
    }
    
    private static async Task<User> CreateTestEmployeeAsync(AppDataConnection db)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Forecast",
            LastName = "Tester",
            Email = $"forecast.test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = "hashed",
            Role = Role.Employee,
            IsActive = true
        };
        await db.InsertAsync(user);
        return user;
    }

    private static async Task CreateContractWithSchedulesAsync(
        AppDataConnection db,
        Guid userId,
        DateOnly start,
        DateOnly? end,
        decimal dailyHours)
    {
        var contractId = Guid.NewGuid();
        await db.InsertAsync(new Contract
        {
            Id = contractId,
            UserId = userId,
            ValidFrom = start,
            ValidTo = end
        });

        for (int day = 1; day <= 5; day++)
        {
            await db.InsertAsync(new WorkSchedule
            {
                Id = Guid.NewGuid(),
                ContractId = contractId,
                Weekday = day,
                Hours = dailyHours
            });
        }
    }
}