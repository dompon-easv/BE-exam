using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.Configuration;
using service.Security;

  

namespace service.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(AppDataConnection db, IPasswordHasher hasher, IConfiguration configuration, bool seedDemoData)
        //we use a task to avoid bottlenecks while populating the database

    {
        await db.CreateTableAsync<User>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<VacationAgreement>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<VacationDetail>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<ClosedDay>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<Contract>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<WorkSchedule>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<HolidayPeriod>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<HolidayRequest>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<HolidayTransferRequest>(tableOptions: TableOptions.CreateIfNotExists);
        await db.CreateTableAsync<HolidayLedgerEntry>(tableOptions: TableOptions.CreateIfNotExists);
        await SeedUsersAsync(db, hasher, configuration,seedDemoData);
        await SeedAgreementsAsync(db);
        await SeedClosedDaysAsync(db);
        await SeedContractsAndSchedulesAsync(db);
    }

    private static async Task SeedUsersAsync(
        AppDataConnection db,
        IPasswordHasher hasher,
        IConfiguration configuration,
        bool seedDemoData)
    {
        //skip seeding once any user exists so Production can remove boostrap env vars after init setup
        if (await db.GetTable<User>().AnyAsync())
            return;

        //production requires an explicit SystemOwner secret /Development/Tests fall back to Test1234
        string? configureOwnerPassword = configuration["Seed:SystemOwnerPassword"];
        string ownerPassword = ResolveSeedPassword(
            configureOwnerPassword,
            seedDemoData,
            requiredInProduction: true,
            "Seed:SystemOwnerPassword")!;

        //production seeds demo accounts (Accountant/Employees) only when Seed:DemoUserPassword is configured                                                                
        string? configuredDemoPassword = configuration["Seed:DemoUserPassword"];
        string? demoPassword = ResolveSeedPassword(
            configuredDemoPassword,
            seedDemoData,
            requiredInProduction: false,
            "Seed:DemoUserPassword");
        //all baseline users commit together or roll back on failure   
        await using var transaction = await db.BeginTransactionAsync();

        // Compute Argon2id hashes with fresh cryptographically random salts                                                                                                  
        string ownerPasswordHash = hasher.HashAndSaltPassword(ownerPassword);


        //baseline SystemOwner
        await db.InsertAsync(new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Michael",
            LastName = "Brown",
            Email = "system_owner@businessesbjerg.dk",
            PasswordHash = ownerPasswordHash,
            Role = Role.SystemOwner,
            IsActive = true,
            MustChangePassword = !seedDemoData
        });

        if (demoPassword != null)
        {
            string demoPasswordHash = hasher.HashAndSaltPassword(demoPassword);
            await db.InsertAsync(new User
            {
                Id = Guid.NewGuid(),
                FirstName = "Sarah",
                LastName = "Black",
                Email = "accountant@businessesbjerg.dk",
                PasswordHash = demoPasswordHash,
                Role = Role.Accountant,
                IsActive = true,
                MustChangePassword = false
            });

            // Sample Employees                                                                                                                                     
            await db.InsertAsync(new User
            {
                Id = Guid.NewGuid(),
                FirstName = "Anna",
                LastName = "Jensen",
                Email = "anna.jensen@businessesbjerg.dk",
                PasswordHash = demoPasswordHash,
                Role = Role.Employee,
                IsActive = true,
                MustChangePassword = false
            });

            await db.InsertAsync(new User
            {
                Id = Guid.NewGuid(),
                FirstName = "Mikkel",
                LastName = "Hansen",
                Email = "mikkel.hansen@businessesbjerg.dk",
                PasswordHash = demoPasswordHash,
                Role = Role.Employee,
                IsActive = true,
                MustChangePassword = false
            });
        }

        await transaction.CommitAsync();
    }

    private static string? ResolveSeedPassword(
        string? configuredPassword,
        bool seedDemoData,
        bool requiredInProduction,
        string configKey)
    {
        if (string.IsNullOrWhiteSpace(configuredPassword))                                                                                                                    
        {
                // Dev/IntegrationTests use Test1234; Production either requires the key or returns null to skip optional demo seeds                                              
                if (seedDemoData)
                    return "Test1234";

                if (requiredInProduction)
                    throw new InvalidOperationException($"{configKey} (minimum 8 characters) is required in Production.");

                return null;
        }

        if (configuredPassword.Length < 8)
            throw new InvalidOperationException($"{configKey} must be at least 8 characters long.");

        return configuredPassword;      
    }


    private static async Task SeedAgreementsAsync(AppDataConnection db)
    {
        if (await db.GetTable<VacationAgreement>().AnyAsync())
            return;

        // Atomic boundary: Agreement and its Details must commit together
        await using var transaction = await db.BeginTransactionAsync();

        // Statutory
        var holidayActId = Guid.NewGuid();
        await db.InsertAsync(new VacationAgreement
        {
            Id = holidayActId,
            Title = "The Holiday Act",
            IsMandatory = true,
            IsOffered = true
        });

        await db.InsertAsync(new VacationDetail
        {
            Id = Guid.NewGuid(),
            AgreementId = holidayActId,
            ValidFrom = new DateOnly(2025, 1, 1),
            ValidTo = null,
            Unit = "DAYS",
            Rate = 2.08m,
            EarningStartDay = 1,
            EarningStartMonth = 9,
            EarningEndDay = 31,
            EarningEndMonth = 8,
            EarningEndOffset = 1,
            UsageStartDay = 1,
            UsageStartMonth = 9,
            UsageEndDay = 31,
            UsageEndMonth = 12,
            UsageEndOffset = 1
        });

        // 6th Week
        var klAgreementId = Guid.NewGuid();
        await db.InsertAsync(new VacationAgreement
        {
            Id = klAgreementId,
            Title = "6th Week (Feriefridage)",
            IsMandatory = false,
            IsOffered = true
        });

        await db.InsertAsync(new VacationDetail
        {
            Id = Guid.NewGuid(),
            AgreementId = klAgreementId,
            ValidFrom = new DateOnly(2025, 1, 1),
            ValidTo = null,
            Unit = "HOURS",
            Rate = 3.083m,
            EarningStartDay = 1,
            EarningStartMonth = 1,
            EarningEndDay = 31,
            EarningEndMonth = 12,
            EarningEndOffset = 0,
            UsageStartDay = 1,
            UsageStartMonth = 5,
            UsageEndDay = 30,
            UsageEndMonth = 4,
            UsageEndOffset = 1
        });
        

        await transaction.CommitAsync(); // we're using transaction here to ensure the data is whole
        //we dont want to have vacation policy inserted without details
    }

    private static async Task SeedClosedDaysAsync(AppDataConnection db)
    {
        if (await db.GetTable<ClosedDay>().AnyAsync())
            return;

        await db.InsertAsync(new ClosedDay
        {
            Id = Guid.NewGuid(),
            Date = new DateOnly(2026, 12, 24),
            Name = "Christmas Eve",
            IsManual = true
        });

        await db.InsertAsync(new ClosedDay
        {
            Id = Guid.NewGuid(),
            Date = new DateOnly(2026, 12, 31),
            Name = "New Year's Eve",
            IsManual = true
        }); //no transaction here - days do not depend on each other in anyy way
    }
    
    private static async Task SeedContractsAndSchedulesAsync(AppDataConnection db)
    {
        if (await db.GetTable<Contract>().AnyAsync())
            return;

        await using var transaction = await db.BeginTransactionAsync();

        // Grab the seeded employees
        var employees = await db.GetTable<User>()
            .Where(u => u.Role == Role.Employee)
            .ToListAsync();

        foreach (var employee in employees)
        {
            var contractId = Guid.NewGuid();
        
            // Active full-time contract starting Jan 1, 2026
            await db.InsertAsync(new Contract
            {
                Id = contractId,
                UserId = employee.Id,
                Fte = 1.0m,
                ValidFrom = new DateOnly(2026, 1, 1),
                ValidTo = null
            });

            // Standard Danish full-time week (Monday-Friday, 7.4 hours/day = 37h)
            for (int day = 1; day <= 5; day++)
            {
                await db.InsertAsync(new WorkSchedule
                {
                    Id = Guid.NewGuid(),
                    ContractId = contractId,
                    Weekday = day,
                    Hours = 7.4m
                });
            }
        }

        await transaction.CommitAsync();
    }
}
