using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.DependencyInjection;
using service.DTOs;
using service.interfaces;
using service.Security;

namespace integrationTests;

public class HolidayControllerIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>

{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        //JSON string enums from Program.cs matches (Role)
        Converters = { new JsonStringEnumConverter() }
    };
    
    private async Task<HttpClient> CreateClientAsAsync(string email, string password = "Test1234")                                                                            
    {                                                                                                                                                                         
        var client = factory.CreateClient();                                                                                                                                  
        var token = await LoginAsAsync(client, email, password);                                                                                                              
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);                                                                          
        return client;                                                                                                                                                        
    } 

    private async Task<string> LoginAsAsync(HttpClient client, string email, string password = "Test1234")
    {
        //call the real login endpoint inside the in-memory test web server
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequestDto(email, password));
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth.Token;
    }

    [Fact]
    public async Task GetBalance_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("api/Holiday/balance");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetBalance_EmployeeOwnAndColleague_ReturnsOkForSelfAndForbiddenForOthers()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();

        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var colleague = await db.GetTable<User>()
            .FirstAsync(u => u.Email == "mikkel.hansen@businessesbjerg.dk");

        //read own balance
        var ownResponse = await client.GetAsync("/api/Holiday/balance");
        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);

        var ownBalance = await ownResponse.Content.ReadFromJsonAsync<HolidayBalanceResponseDto>(JsonOptions);
        Assert.NotNull(ownBalance);

        //reading another colleague balance
        var colleagueResponse = await client.GetAsync($"/api/Holiday/balance?userId={colleague.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, colleagueResponse.StatusCode);
    }

    [Fact]
    public async Task GetBalance_AccountantForEmployee_ReturnsOkWithAccruedPeriods()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();

        //arrange - create an employee with 37h/w contract started 2 months ago
        var employee = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Balance",
            LastName = "Tester",
            Email = $"balance.test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = "hashed",
            Role = Role.Employee,
            IsActive = true
        };
        await db.InsertAsync(employee);

        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            Fte = 1.0m,
            ValidFrom = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-2),
            ValidTo = null
        };
        await db.InsertAsync(contract);

        for (int day = 1; day <= 5; day++)
        {
            await db.InsertAsync(new WorkSchedule
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                Weekday = day,
                Hours = 7.4m
            });
        }

        //login as an accountant
        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        //act - triggers AccrueDataAsync via HolidayBalanceService and returns period balances
        var response = await client.GetAsync($"api/Holiday/balance?userId={employee.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<HolidayBalanceResponseDto>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(employee.Id, body.UserId);
        Assert.NotEmpty(body.Periods);
        Assert.Contains(body.Periods, p => p.TotalAccruedHours > 0m);
    }

    private static async Task<(User Employee, HolidayPeriod HolidayActPeriod, HolidayPeriod Week6Period)>
        CreateEmployeeWithAccruedPeriodsAsync(
            AppDataConnection db,
            IPasswordHasher hasher,
            IHolidayAccrualProcessor processor)
    {
        //create and insolated employee with a real Argo2 password hash 
        var employee = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Request",
            LastName = "Tester",
            Email = $"request.test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = hasher.HashAndSaltPassword("Test1234"),
            Role = Role.Employee,
            IsActive = true
        };
        await db.InsertAsync(employee);

        //give the employee a full-time contract starting Jan 1, 2026( to cover both Holiday Act and Week 6)
        var contract = new Contract()
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            Fte = 1.0m,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = null
        };
        await db.InsertAsync(contract);

        //standard full-time schedule : 7.5h Mon-Thu , 7.0h Fri = 37h total
        for (int day = 1; day <= 5; day++)
        {
            await db.InsertAsync(new WorkSchedule
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                Weekday = day,
                Hours = day == 5 ? 7.0m : 7.5m
            });
        }

        //accrue to Oct 31, 2026 to check both Holiday Act and Week 6 periods with exact balance
        await processor.AccrueToDateAsync(employee.Id, new DateOnly(2026, 10, 31));

        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The Holiday Act");
        var week6 = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "6th Week (Feriefridage)");

        //load both concrete HolidayPeriod buckets so test can target Week 1-5 vs Week 6 explicitly
        var holidayActPeriod = await db.GetTable<HolidayPeriod>()
            .FirstAsync(p => p.UserId == employee.Id
                             && p.AgreementId == holidayAct.Id
                             && p.EarningStart == new DateOnly(2026, 9, 1));
        var week6Period = await db.GetTable<HolidayPeriod>()
            .FirstAsync(p => p.UserId == employee.Id
                             && p.AgreementId == week6.Id
                             && p.EarningStart == new DateOnly(2026, 1, 1));

        return (employee, holidayActPeriod, week6Period);
    }

    [Fact]
    public async Task CreateRequest_Week1To5_ReturnsCreatedWithExactWeekdayHours()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, holidayActPeriod, _) =
            await CreateEmployeeWithAccruedPeriodsAsync(db, hasher, processor);

        //auth as the employee so callerId come from JWT NameIdentifier claim
        var token = await LoginAsAsync(client, employee.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        //thu Oct 8 (7.5h) + fri oct 9 (7.0j) = 14.50h against Week 1-5 account
        var dto = new CreateHolidayRequestDto(
            BalanceId: holidayActPeriod.Id,
            StartDate: new DateOnly(2026, 10, 8),
            EndDate: new DateOnly(2026, 10, 9));

        var response = await client.PostAsJsonAsync("/api/Holiday/requests", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<HolidayRequestResponseDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(employee.Id, created.UserId);
        Assert.Equal(holidayActPeriod.Id, created.BalanceId);
        Assert.Equal(14.50m, created.HoursDeducted);
        Assert.Equal(HolidayRequestStatus.Pending, created.Status);

    }

    [Fact]
    public async Task CreateRequest_Week6_DeductsFromWeek6PeriodSeparately()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, _, week6Period) =
            await CreateEmployeeWithAccruedPeriodsAsync(db, hasher, processor);

        var token = await LoginAsAsync(client, employee.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Book Thu Oct 15 (7.5h) + Fri Oct 16 (7.0h) = 14.50h explicitly from the Week 6 account.                                                                            
        var dto = new CreateHolidayRequestDto(
            BalanceId: week6Period.Id,
            StartDate: new DateOnly(2026, 10, 15),
            EndDate: new DateOnly(2026, 10, 16));

        var response = await client.PostAsJsonAsync("/api/Holiday/requests", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<HolidayRequestResponseDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(week6Period.Id, created.BalanceId);
        Assert.Equal(14.50m, created.HoursDeducted);
        Assert.Equal(HolidayRequestStatus.Pending, created.Status);
    }

    [Fact]
    public async Task CreateRequest_InsufficientBalance_ReturnsBadRequest()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, holidayActPeriod, _) =
            await CreateEmployeeWithAccruedPeriodsAsync(db, hasher, processor);

        var token = await LoginAsAsync(client, employee.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Request 2 full weeks (74.00h) when only ~30.78h has been accrued; MyExceptionHandler maps this to 400.                                                             
        var dto = new CreateHolidayRequestDto(
            BalanceId: holidayActPeriod.Id,
            StartDate: new DateOnly(2026, 10, 5),
            EndDate: new DateOnly(2026, 11, 13));

        var response = await client.PostAsJsonAsync("/api/Holiday/requests", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_OverlappingDates_ReturnsBadRequest()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, holidayActPeriod, _) =
            await CreateEmployeeWithAccruedPeriodsAsync(db, hasher, processor);

        var token = await LoginAsAsync(client, employee.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // First request succeeds (Thu Oct 8 .. Fri Oct 9).                                                                                                                   
        var first = new CreateHolidayRequestDto(
            holidayActPeriod.Id,
            new DateOnly(2026, 10, 8),
            new DateOnly(2026, 10, 9));
        var firstResponse = await client.PostAsJsonAsync("/api/Holiday/requests", first);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        // Second request overlaps Fri Oct 9 -> must be rejected with 400 Bad Request.                                                                                        
        var overlapping = new CreateHolidayRequestDto(
            holidayActPeriod.Id,
            new DateOnly(2026, 10, 9),
            new DateOnly(2026, 10, 12));
        var secondResponse = await client.PostAsJsonAsync("/api/Holiday/requests", overlapping);

        Assert.Equal(HttpStatusCode.BadRequest, secondResponse.StatusCode);
    }

    [Fact]
    public async Task ApproveRequest_AsAccountant_SetsStatusToApproved()
    {
        using var client = factory.CreateClient();
        var request = await SeedPendingRequestAsync();

        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PatchAsync($"/api/Holiday/requests/{request.Id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HolidayRequestResponseDto>(JsonOptions);
        Assert.Equal(HolidayRequestStatus.Approved, result!.Status);
    }

    [Fact]
    public async Task RejectRequest_AsAccountant_SetsStatusToRejected()
    {
        using var client = factory.CreateClient();
        var request = await SeedPendingRequestAsync();

        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PatchAsync($"/api/Holiday/requests/{request.Id}/reject", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HolidayRequestResponseDto>(JsonOptions);
        Assert.Equal(HolidayRequestStatus.Rejected, result!.Status);

    }

    [Fact]
    public async Task ApproveRequest_AsEmployee_ReturnsForbidden()
    {
        using var client = factory.CreateClient();
        var request = await SeedPendingRequestAsync();

        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PatchAsync($"/api/Holiday/requests/{request.Id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HolidayRequest> SeedPendingRequestAsync(
        HolidayRequestStatus status = HolidayRequestStatus.Pending,
        DateOnly? startDate = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var employee = await db.GetTable<User>()
            .FirstAsync(u => u.Email == "anna.jensen@businessesbjerg.dk");
        
        var start = startDate ?? new DateOnly(2026, 10, 8);
        var request = new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            BalanceId = Guid.NewGuid(),
            StartDate = start,
            EndDate = start.AddDays(1),
            HoursDeducted = 14.50m,
            Status = status,
            CreatedAt = DateTime.UtcNow
        };

        await db.InsertAsync(request);
        return request;
    }

    [Fact]
    public async Task CancelRequest_ApprovedFutureHoliday_SetsCancellationRequested()
    {
        using var client = factory.CreateClient();
        var futureStart = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        var request = await SeedPendingRequestAsync(HolidayRequestStatus.Approved, futureStart);

        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        var response = await client.PatchAsync($"/api/Holiday/requests/{request.Id}/cancel", null);
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<HolidayRequestResponseDto>(JsonOptions);
        Assert.Equal(HolidayRequestStatus.CancellationRequested, result!.Status);

    }
    //helper - finds the next Monday strictly after the given date
    //not to accidentally land on weekend
    private static DateOnly NextMondayAfter(DateOnly date)
    {
        int daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
           return date.AddDays(daysUntilMonday == 0 ? 7 : daysUntilMonday);
    }

    private async Task<(User Employee, HolidayPeriod Period)> SeedZeroBalanceEmployeeWithPeriodAsync(
        DateOnly earningStart,
        DateOnly earningEnd,
        DateOnly usageEnd)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var employee = new User
        {


            Id = Guid.NewGuid(),
            FirstName = "Debt",
            LastName = "Tester",
            Email = $"debt.$test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = hasher.HashAndSaltPassword("Test1234"),
            Role = Role.Employee,
            IsActive = true
        };

        await db.InsertAsync(employee);

        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            Fte = 1.0m,
            ValidFrom = today.AddDays(1),
            ValidTo = null
        };
        await db.InsertAsync(contract);

        //standard 37h schedule
        for (int day = 1; day <= 5; day++)
        {
            await db.InsertAsync(new WorkSchedule
            {
                Id = Guid.NewGuid(),
                ContractId = contract.Id,
                Weekday = day,
                Hours = day == 5 ? 7.0m : 7.5m
            });
        }

        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The Holiday Act");

        var period = new HolidayPeriod
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            AgreementId = holidayAct.Id,
            EarningStart = earningStart,
            EarningEnd = earningEnd,
            UsageStart = earningStart, //?
            UsageEnd = usageEnd
        };
        await db.InsertAsync(period);

        return (employee, period);
    }

    [Fact]
    public async Task CreateRequest_WithinOneWeekDebtPositiveOnEarningEnd_ReturnsCreated()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        
        //0h accrues , but 6 months remaining before EarningEnd - future accruals repay the 15h debt
        var (employee, period) = await SeedZeroBalanceEmployeeWithPeriodAsync(
            earningStart: today,
            earningEnd: today.AddMonths(6),
            usageEnd: today.AddMonths(10));

        using var client = await CreateClientAsAsync(employee.Email);

        var requestStart = NextMondayAfter(today.AddDays(30));
        var response = await client.PostAsJsonAsync("/api/Holiday/requests", new CreateHolidayRequestDto(
            period.Id,
            requestStart,
            requestStart.AddDays(1)));
        
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_WithinOneWeekDebtButNegativeOnEarningEnd_ReturnsBadRequest()
    {
        
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        //EarningEnd already passed = 0.00h left to accrue - borrowing violates August 31 
        var (employee, period) = await SeedZeroBalanceEmployeeWithPeriodAsync(
            earningStart: today.AddYears(-1),
            earningEnd: today.AddDays(-1),
            usageEnd: today.AddMonths(4));
        
        using var client = await CreateClientAsAsync(employee.Email);

        var requestStart = NextMondayAfter(today.AddDays(30));
        var response = await client.PostAsJsonAsync("/api/Holiday/requests", new CreateHolidayRequestDto(
            period.Id,
            requestStart,
            requestStart.AddDays(1)));
        
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

    }
}