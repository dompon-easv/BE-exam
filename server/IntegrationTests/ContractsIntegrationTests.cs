using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.Entities;
using Microsoft.AspNetCore.Identity;
using service.DTOs;

namespace integrationTests;

public class ContractIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private HttpClient CreateClient() => factory.CreateClient();

    private async Task<string> LoginAsAsync(HttpClient client, string email, string password = "Test1234")
    {
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequestDto(email, password));
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth.Token;
    }

    private static async Task<Guid> CreateTestEmployeeAsync(HttpClient client)
    {
        var uniqueEmail = $"contract.test.{Guid.NewGuid():N}@businessesbjerg.dk";
        var userRes = await client.PostAsJsonAsync("/api/User",
            new CreateUserRequestDto(
                FirstName: "Test",
                LastName: "Employee",
                Email: uniqueEmail,
                Password: "Test1234",
                Role: Role.Employee
            ));
        userRes.EnsureSuccessStatusCode();
        var testUser = await userRes.Content.ReadFromJsonAsync<UserResponseDto>(JsonOptions);
        Assert.NotNull(testUser);
        return testUser.Id;
    }

    [Fact]
    public async Task Employee_CanReadOwnContract_ModifyingForbidden()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var annaId = Guid.Parse(jwt.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);

        var allContracts = await client.GetFromJsonAsync<List<ContractResponseDto>>(
            $"/api/Contracts/GetContracts?userId={annaId}", JsonOptions);
        Assert.NotNull(allContracts);
        Assert.All(allContracts, c => Assert.Equal(annaId, c.UserId));

        var ownContractsDefault = await client.GetFromJsonAsync<List<ContractResponseDto>>(
            "/api/Contracts/GetContracts", JsonOptions);
        Assert.NotNull(ownContractsDefault);
        Assert.All(ownContractsDefault, c => Assert.Equal(annaId, c.UserId));

        var dto = new CreateContractDto(
            UserId: annaId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(365),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
    }

    [Fact]
    public async Task Employee_CannotReadOtherEmployeesContracts_ReturnsForbidden()
    {
        using var adminClient = CreateClient();
        var adminToken = await LoginAsAsync(adminClient, "system_owner@businessesbjerg.dk");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var otherEmployeeId = await CreateTestEmployeeAsync(adminClient);

        using var employeeClient = CreateClient();
        var employeeToken = await LoginAsAsync(employeeClient, "anna.jensen@businessesbjerg.dk");
        employeeClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);

        var response = await employeeClient.GetAsync($"/api/Contracts/GetContracts?userId={otherEmployeeId}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SystemOwner_CanCreateContract_AndReadIt()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Create a fresh employee without existing contracts
        var targetUserId = await CreateTestEmployeeAsync(client);

        // 2. Create the contract
        var dto = new CreateContractDto(
            UserId: targetUserId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(365),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        var error = await createResponse.Content.ReadAsStringAsync();
        Assert.True(createResponse.IsSuccessStatusCode, error);

        var created = await createResponse.Content.ReadFromJsonAsync<ContractResponseDto>(JsonOptions);
        Assert.NotNull(created);

        // 3. Read it back
        var allContracts = await client.GetFromJsonAsync<List<ContractResponseDto>>(
            $"/api/Contracts/GetContracts?userId={targetUserId}", JsonOptions);
        Assert.NotNull(allContracts);
        Assert.NotEmpty(allContracts);
        Assert.Contains(allContracts, c => c.Id == created.Id);
    }

    [Fact]
    public async Task CreateContract_IncorrectHourBalance_ReturnsBadRequest()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var users = await client.GetFromJsonAsync<List<UserResponseDto>>("/api/User", JsonOptions);
        var annaId = users!.First(u => u.Email == "anna.jensen@businessesbjerg.dk").Id;


        var dto = new CreateContractDto(
            UserId: annaId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(365),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 1)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);
    }

    [Fact]
    public async Task CreateContract_InvalidDates_ReturnsBadRequest()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var users = await client.GetFromJsonAsync<List<UserResponseDto>>("/api/User", JsonOptions);
        var annaId = users!.First(u => u.Email == "anna.jensen@businessesbjerg.dk").Id;


        var dto = new CreateContractDto(
            UserId: annaId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(-1),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);


    }

    [Fact]
    public async Task CreateContract_OverlappingDates_ReturnsBadRequest()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var targetUserId = await CreateTestEmployeeAsync(client);

        var dto = new CreateContractDto(
            UserId: targetUserId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(100),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        var newDto = new CreateContractDto(
            UserId: targetUserId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now).AddDays(50),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(150),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createNewResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", newDto);
        Assert.Equal(HttpStatusCode.BadRequest, createNewResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteContract_FutureDate_Succeeds()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var targetUserId = await CreateTestEmployeeAsync(client);

        var dto = new CreateContractDto(
            UserId: targetUserId,
            Fte: 1.0m,
            ValidFrom: DateOnly.FromDateTime(DateTime.Now).AddDays(1),
            ValidTo: DateOnly.FromDateTime(DateTime.Now).AddDays(100),
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 8),
                new(Weekday: 2, Hours: 8),
                new(Weekday: 3, Hours: 8),
                new(Weekday: 4, Hours: 8),
                new(Weekday: 5, Hours: 5)
            });

        var createResponse = await client.PostAsJsonAsync("/api/Contracts/CreateContract", dto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<ContractResponseDto>(JsonOptions);
        Assert.NotNull(created);

        var deleteResponse = await client.DeleteAsync($"/api/Contracts/DeleteContract?id={created.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var allContracts = await client.GetFromJsonAsync<List<ContractResponseDto>>(
            $"/api/Contracts/GetContracts?userId={targetUserId}", JsonOptions);
        Assert.NotNull(allContracts);
        Assert.DoesNotContain(allContracts, c => c.Id == created.Id);
    }
    
    [Fact]
    public async Task CreateContract_WhenFteHalves_RecalculatesHolidayHoursKeepingDaysConstant()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        var employeeId = await CreateTestEmployeeAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var twoMonthsAgo = new DateOnly(today.Year, today.Month, 1).AddMonths(-2);
        
        //create full-time contract covering 2 months up to today
        var fullTimeContract = new CreateContractDto(
            UserId: employeeId,
            Fte: 1.0m,
            ValidFrom: twoMonthsAgo,
            ValidTo: today,
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 7.5m),
                new(Weekday: 2, Hours: 7.5m),
                new(Weekday: 3, Hours: 7.5m),
                new(Weekday: 4, Hours: 7.5m),
                new(Weekday: 5, Hours: 7.0m)
            });
        
        var firstRes =  await client.PostAsJsonAsync("/api/Contracts/CreateContract", fullTimeContract);
        Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);
        
        //fetch balance before schedule change 
        var beforeBalance = await client.GetFromJsonAsync<HolidayBalanceResponseDto>(
            $"/api/Holiday/balance?userId={employeeId}", JsonOptions);
        Assert.NotNull(beforeBalance);
        var holidayActBefore = beforeBalance.Periods.First(p => p.AgreementTitle == "The Holiday Act");
        Assert.True(holidayActBefore.AvailableHours > 0m);
        
        //create successor half-time contract (0.5 FTE = 18,5h/week) starting tomorrow
        //using tomorrow ensures no extra MonthlyAccrual occurs between before/after checks
        var partTimeContract = new CreateContractDto(
            UserId: employeeId,
            Fte: 0.5m,
            ValidFrom: today.AddDays(1),
            ValidTo: null,
            WorkSchedules: new List<UpsertWorkScheduleDto>
            {
                new(Weekday: 1, Hours: 4.0m),
                new(Weekday: 2, Hours: 4.0m),
                new(Weekday: 3, Hours: 4.0m),
                new(Weekday: 4, Hours: 4.0m),
                new(Weekday: 5, Hours: 2.5m)
            });
        var secondRes = await client.PostAsJsonAsync("/api/Contracts/CreateContract", partTimeContract);
        Assert.Equal(HttpStatusCode.OK, secondRes.StatusCode);
        
        //verify stores hours halved 
        var afterBalance = await client.GetFromJsonAsync<HolidayBalanceResponseDto>(
            $"/api/Holiday/balance?userId={employeeId}", JsonOptions);
        Assert.NotNull(afterBalance);
        var holidayActAfter = afterBalance.Periods.First(p => p.PeriodId == holidayActBefore.PeriodId);

        decimal expectedHours = Math.Round(holidayActBefore.AvailableHours * 0.5m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(expectedHours, holidayActAfter.AvailableHours);
    }
    
    
}
