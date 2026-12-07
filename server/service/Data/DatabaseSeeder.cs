using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.Security;
using LinqToDB.Data;

namespace service.Data;

public static class DatabaseSeeder
{
    // TODO (#64 Step 2): Add IHostEnvironment env and IConfiguration configuration parameters and forward them to SeedUsersAsync.
    public static async Task SeedAsync(AppDataConnection db, IPasswordHasher hasher)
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
        await SeedUsersAsync(db, hasher);
        await SeedAgreementsAsync(db);
        await SeedClosedDaysAsync(db);
        await SeedContractsAndSchedulesAsync(db);
    }

    private static async Task SeedUsersAsync(AppDataConnection db, IPasswordHasher hasher)
    {
        if (await db.GetTable<User>().AnyAsync())
            return;

        //all baseline users commit together or roll back on failure   
        await using var transaction = await db.BeginTransactionAsync();

        // TODO (#64 Step 2): Accept IHostEnvironment + IConfiguration, and branch on IsDevelopment() / IsEnvironment("IntegrationTests"):
        // - Dev/IntegrationTests: seed the 4 demo accounts with "Test1234" and MustChangePassword = false.
        // - Production: require configuration["Seed:SystemOwnerPassword"] (throw InvalidOperationException if missing/whitespace),
        //   seed only SystemOwner with MustChangePassword = true, and skip demo accounts.
        // Compute Argon2id hash with a fresh cryptographically random salt  
        string defaultPasswordHash = hasher.HashAndSaltPassword("Test1234");

        //baseline SystemOwner
        await db.InsertAsync(new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Michael",
            LastName = "Brown",
            Email = "system_owner@businessesbjerg.dk",
            PasswordHash = defaultPasswordHash,
            Role = Role.SystemOwner,
            IsActive = true
        });
        
        await db.InsertAsync(new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Sarah",
            LastName = "Black",
            Email = "accountant@businessesbjerg.dk",
            PasswordHash = defaultPasswordHash,
            Role = Role.Accountant,
            IsActive = true
        });
        
        // Sample Employees                                                                                                                                     
            await db.InsertAsync(new User                                                                                                                           
            {                                                                                                                                                       
                Id = Guid.NewGuid(),                                                                                                                                
                FirstName = "Anna",      
                LastName = "Jensen",
                Email = "anna.jensen@businessesbjerg.dk",                                                                                                          
                PasswordHash = defaultPasswordHash,                                                                                                                 
                Role = Role.Employee,  
                IsActive = true
            });                                                                                                                                                     
                                                                                                                                                                    
            await db.InsertAsync(new User                                                                                                                           
            {                                                                                                                                                       
                Id = Guid.NewGuid(),                                                                                                                                
                FirstName = "Mikkel", 
                LastName = "Hansen",
                Email = "mikkel.hansen@businessesbjerg.dk",                                                                                                        
                PasswordHash = defaultPasswordHash,                                                                                                                 
                Role = Role.Employee,
                IsActive = true
            });                                                                                                                                                     
                                                                                                                                                                    
            await transaction.CommitAsync();                                                                                                                        
        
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
