using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.Extensions.DependencyInjection;
using service.DTOs;

namespace integrationTests;

public class HolidayControllerIntegrationTests(CustomWebApplicationFactory factory) :IClassFixture<CustomWebApplicationFactory>

{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        //JSON string enums from Program.cs matches (Role)
        Converters = { new JsonStringEnumConverter() }
    };
    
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
}