using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.data;
using infra.Entities;
using integrationTests;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.DependencyInjection;
using service.DTOs;
using service.interfaces;
using service.Security;
using Xunit;

namespace IntegrationTests;

public class HolidayTransferIntegrationTests(CustomWebApplicationFactory factory) 
    : IClassFixture<CustomWebApplicationFactory>
{
    
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = {new JsonStringEnumConverter()}
    };
    
    // Create an employee with 2 consecutive Holiday Act periods (Current year & Next year)
    private static async Task<(User Employee, HolidayPeriod CurrentPeriod, HolidayPeriod NextPeriod)> 
        CreateEmployeeWithConsecutivePeriodsAsync(AppDataConnection db, IPasswordHasher hasher, IHolidayAccrualProcessor processor)
    {
        var employee = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Transfer",
            LastName = "Tester",
            Email = $"transfer.test.{Guid.NewGuid():N}@businessesbjerg.dk",
            PasswordHash = hasher.HashAndSaltPassword("Test1234"),
            Role = Role.Employee,
            IsActive = true
        };
        await db.InsertAsync(employee);

        // 37h full-time contract
        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            Fte = 1.0m,
            ValidFrom = new DateOnly(2025, 9, 1),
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
                Hours = day == 5 ? 7.0m : 7.5m // 37h weekly total
            });
        }

        var holidayAct = await db.GetTable<VacationAgreement>()
            .FirstAsync(a => a.Title == "The Holiday Act");

        // Current period: 2025-09-01 to 2026-08-31
        var currentPeriod = new HolidayPeriod
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            AgreementId = holidayAct.Id,
            EarningStart = new DateOnly(2025, 9, 1),
            EarningEnd = new DateOnly(2026, 8, 31),
            UsageStart = new DateOnly(2025, 9, 1),
            UsageEnd = new DateOnly(2026, 12, 31)
        };
        await db.InsertAsync(currentPeriod);

        // Next period: 2026-09-01 to 2027-08-31
        var nextPeriod = new HolidayPeriod
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            AgreementId = holidayAct.Id,
            EarningStart = new DateOnly(2026, 9, 1),
            EarningEnd = new DateOnly(2027, 8, 31),
            UsageStart = new DateOnly(2026, 9, 1),
            UsageEnd = new DateOnly(2027, 12, 31)
        };
        await db.InsertAsync(nextPeriod);

        await processor.AccrueToDateAsync(employee.Id, new DateOnly(2026, 8, 31));
        return (employee, currentPeriod, nextPeriod);
    }

    [Fact]
    public async Task Transfer_WhenAccountantAndCriteriaMet_ReturnsCreatedAndApproved()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, currentPeriod, nextPeriod) = await CreateEmployeeWithConsecutivePeriodsAsync(db, hasher, processor);

        await db.InsertAsync(new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            BalanceId = currentPeriod.Id,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 28),
            HoursDeducted = 148.0m,
            Status = HolidayRequestStatus.Approved,
            CreatedAt = DateTime.UtcNow
        });

        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var dto = new TransferHolidayDaysDto(
            EmployeeId: employee.Id,
            FromPeriodId: currentPeriod.Id,
            ToPeriodId: nextPeriod.Id,
            Hours: 36.0m);

        // Act
        var response = await client.PostAsJsonAsync("/api/HolidayTransfer", dto);
        var responseContent = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, responseContent);

        // Assert HTTP status
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Assert response payload
        var result = await response.Content.ReadFromJsonAsync<HolidayTransferResponseDto>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(employee.Id, result.UserId);
        Assert.Equal(currentPeriod.Id, result.FromBalanceId);
        Assert.Equal(nextPeriod.Id, result.ToBalanceId);
        Assert.Equal(36.0m, result.Hours);
        Assert.Equal(TransferRequestStatus.Approved, result.Status);

        // Assert database record
        var savedTransfer = await db.GetTable<HolidayTransferRequest>()
            .FirstOrDefaultAsync(t => t.FromBalanceId == currentPeriod.Id);

        Assert.NotNull(savedTransfer);
        Assert.Equal(36.0m, savedTransfer.Hours);
        Assert.Equal(TransferRequestStatus.Approved, savedTransfer.Status);
    }

    [Fact]
    public async Task Transfer_Exceeding5Days_ReturnsBadRequest()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, currentPeriod, nextPeriod) = await CreateEmployeeWithConsecutivePeriodsAsync(db, hasher, processor);
        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Attempt to transfer 37.5h (more than 5 days / 37.0h limit)
        var dto = new TransferHolidayDaysDto(
            EmployeeId: employee.Id,
            FromPeriodId: currentPeriod.Id,
            ToPeriodId: nextPeriod.Id,
            Hours: 37.5m);

        var response = await client.PostAsJsonAsync("/api/HolidayTransfer", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Transfer_WhenLessThan4WeeksUsed_ReturnsBadRequest()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, currentPeriod, nextPeriod) = await CreateEmployeeWithConsecutivePeriodsAsync(db, hasher, processor);

        // Only 74h (2 weeks) booked instead of the required 148h (4 weeks)
        await db.InsertAsync(new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            BalanceId = currentPeriod.Id,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 14),
            HoursDeducted = 74.0m,
            Status = HolidayRequestStatus.Approved,
            CreatedAt = DateTime.UtcNow
        });

        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var dto = new TransferHolidayDaysDto(
            EmployeeId: employee.Id,
            FromPeriodId: currentPeriod.Id,
            ToPeriodId: nextPeriod.Id,
            Hours: 37.0m);

        var response = await client.PostAsJsonAsync("/api/HolidayTransfer", dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Transfer_WhenCalledByRegularEmployee_ReturnsForbidden()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();

        var (employee, currentPeriod, nextPeriod) = await CreateEmployeeWithConsecutivePeriodsAsync(db, hasher, processor);

        // Log in as EMPLOYEE, not accountant
        var token = await LoginAsAsync(client, employee.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var dto = new TransferHolidayDaysDto(
            EmployeeId: employee.Id,
            FromPeriodId: currentPeriod.Id,
            ToPeriodId: nextPeriod.Id,
            Hours: 37.0m);

        var response = await client.PostAsJsonAsync("/api/HolidayTransfer", dto);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task HolidayBalance_ChangesAfterTransfer()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var processor = scope.ServiceProvider.GetRequiredService<IHolidayAccrualProcessor>();
        
        var (employee, currentPeriod, nextPeriod) = await CreateEmployeeWithConsecutivePeriodsAsync(db, hasher, processor);
        await db.InsertAsync(new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = employee.Id,
            BalanceId = currentPeriod.Id,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 28),
            HoursDeducted = 148.0m,
            Status = HolidayRequestStatus.Approved,
            CreatedAt = DateTime.UtcNow
        });
        
        
        
        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var dto = new TransferHolidayDaysDto(
            EmployeeId: employee.Id,
            FromPeriodId: currentPeriod.Id,
            ToPeriodId: nextPeriod.Id,
            Hours: 36.0m);
        var transferResponse = await client.PostAsJsonAsync("/api/HolidayTransfer", dto);
        Assert.Equal(HttpStatusCode.Created, transferResponse.StatusCode);
        
        var balanceResponse = await client.GetAsync($"/api/Holiday/balance?userId={employee.Id}");
        Assert.Equal(HttpStatusCode.OK, balanceResponse.StatusCode);

        var balance = await balanceResponse.Content.ReadFromJsonAsync<HolidayBalanceResponseDto>(JsonOptions);
        // Guard against null deserialization and satisfy nullable static analysis
        Assert.NotNull(balance);
        var period1 = balance.Periods.First(p => p.PeriodId == currentPeriod.Id);
        var period2 = balance.Periods.First(p => p.PeriodId == nextPeriod.Id);
        
        Assert.Equal(-36.0m, period1.TransferredHours);
        Assert.Equal(36.0m, period2.TransferredHours);
        Assert.Equal(period1.TotalAccruedHours - 148.0m - 36.0m, period1.AvailableHours);
        Assert.Equal(36.0m + period2.TotalAccruedHours, period2.AvailableHours);
    }

    private static async Task<string> LoginAsAsync(HttpClient client, string email, string password = "Test1234")
    {
        var response = await client.PostAsJsonAsync("/api/Auth/login", new
        {
            Email = email,
            Password = password
        });

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        if (json.TryGetProperty("token", out var token))
            return token.GetString()!;

        if (json.TryGetProperty("accessToken", out var accessToken))
            return accessToken.GetString()!;

        return json.GetString() 
               ?? throw new InvalidOperationException("Could not extract JWT token from login response.");
    }
    
}