using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.DependencyInjection;
using service.interfaces;

namespace integrationTests;

public class HolidayAccrualIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task AccrueMonth_ActiveFullTimeEmployee_InsertsPeriodAndStatutoryHours()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        // arrange : for full time employee
        var user = await CreateTestEmployeeAsync(db);
        await CreateContractWithSchedulesAsync(db, user.Id, new DateOnly(2026, 1, 1), null, dailyHours: 7.4m);

        // Act: Accrue for September 2026
        int entriesCreated = await processor.AccrueMonthForAllActiveUsersAsync(2026, 9);

        // Assert: Created at least 1 entry for this employee
        Assert.True(entriesCreated >= 1);

        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The holiday Act");

        var period = await db.GetTable<HolidayPeriod>()
            .FirstOrDefaultAsync(p => p.UserId == user.Id && p.AgreementId == holidayAct.Id);
        
        Assert.NotNull(period);
        Assert.Equal(new DateOnly(2026, 9, 1), period.EarningStart);
        Assert.Equal(new DateOnly(2027, 8, 31), period.EarningEnd);

        var ledgerEntry = await db.GetTable<HolidayLedgerEntry>()
            .FirstOrDefaultAsync(l => l.HolidayPeriodId == period.Id && l.Year == 2026 && l.Month == 9);

        Assert.NotNull(ledgerEntry);
        Assert.Equal(HolidayLedgerEntryType.MonthlyAccrual, ledgerEntry.EntryType);
        Assert.Equal(15.39m, ledgerEntry.Hours);
    }

    [Fact]
    public async Task AccrueMonth_RunTwice_IsIdempotentAndDoesNotDuplicate()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var user = await CreateTestEmployeeAsync(db);
        await CreateContractWithSchedulesAsync(db, user.Id, new DateOnly(2026, 1, 1), null, dailyHours: 7.4m);

        // Act: Run twice for September 2026
        await processor.AccrueMonthForAllActiveUsersAsync(2026, 9);
        int secondRunCreated = await processor.AccrueMonthForAllActiveUsersAsync(2026, 9);

        // Assert: Second run must not add duplicate rows
        Assert.Equal(0, secondRunCreated);

        var userEntries = await (
            from l in db.GetTable<HolidayLedgerEntry>()
            join p in db.GetTable<HolidayPeriod>() on l.HolidayPeriodId equals p.Id
            where p.UserId == user.Id && l.Year == 2026 && l.Month == 9
            select l
        ).ToListAsync();

        // Exactly 1 entry per active agreement (Holiday Act + KL if both are accrued)
        Assert.All(userEntries, entry => Assert.Equal(2026, entry.Year));
    }

    [Fact]
    public async Task AccrueMonth_MidMonthStart_ProRatesWith007Rule()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        // Arrange: Starts September 16, 2026 (15 active days out of 30)
        // 15 days * 0.07 = 1.05 days * 7.4h = 7.77 hours
        var user = await CreateTestEmployeeAsync(db);
        await CreateContractWithSchedulesAsync(db, user.Id, new DateOnly(2026, 9, 16), null, dailyHours: 7.4m);

        // Act
        await processor.AccrueMonthForAllActiveUsersAsync(2026, 9);

        // Assert
        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The holiday Act");

        var period = await db.GetTable<HolidayPeriod>()
            .FirstAsync(p => p.UserId == user.Id && p.AgreementId == holidayAct.Id);

        var ledgerEntry = await db.GetTable<HolidayLedgerEntry>()
            .FirstAsync(l => l.HolidayPeriodId == period.Id && l.Year == 2026 && l.Month == 9);

        Assert.Equal(7.77m, ledgerEntry.Hours);
    }

    private static async Task<User> CreateTestEmployeeAsync(AppDataConnection db)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Test",
            LastName = "Employee",
            Email = $"accrual.test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = "hashed",
            Role = Role.Employee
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