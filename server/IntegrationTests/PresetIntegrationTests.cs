using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;
using Namotion.Reflection;
using service.DTOs;

namespace integrationTests;

public class PresetsIntegrationTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async Task SystemOwner_CanCreateAgreement_AndRetrieveIt()
    {
        // Arrange
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today
        );

        // Act
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);

        // Assert
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode); //did the server accept post request

        var created = await createResponse.Content.ReadFromJsonAsync<VacationAgreementResponseDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Test Vacation Policy", created.Title);
        Assert.True(created.IsOffered);

        var allAgreements = await client.GetFromJsonAsync<List<VacationAgreementResponseDto>>(
            "/api/Presets/GetAgreements", JsonOptions);
        Assert.NotNull(allAgreements);
        Assert.Contains(allAgreements, a => a.Id == created.Id);
    }
    
    [Fact]
    public async Task CreateAgreement_WithPastValidFrom_ReturnsBadRequest() 
    {
        //arrange
        using var client = CreateClient();
        
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today.AddDays(-1)
        );
        
        //act
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);
        
        //assert
        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);
    }

    [Fact]
    public async Task Accountant_CanReadAgreements_CannotModify()
    {
        //arrange
        using var client = CreateClient();

        var token = await LoginAsAsync(client, "accountant@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today
        );

        //act
        var readResponse = await client.GetAsync("/api/Presets/GetAgreements");
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);

        //assert
        Assert.Equal(HttpStatusCode.Forbidden, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);

        var allAgreements = await readResponse.Content.ReadFromJsonAsync<List<VacationAgreementResponseDto>>(JsonOptions);
        Assert.NotNull(allAgreements);
    }
    
    [Fact]
    public async Task UpdateAgreement_WithFutureValidFrom_ClosesCurrentAgreement()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today
        );
        
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<VacationAgreementResponseDto>(JsonOptions);
        Assert.NotNull(created);
        
        var updateDto = new UpdateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsOffered: true,
            IsMandatory: false,
            Unit: "Days",
            Rate: 3.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today.AddDays(30)
            );
        var updateResponse = await client.PutAsJsonAsync($"/api/Presets/UpdateAgreement?id={created.Id}", updateDto);

        var future = today.AddDays(30);
        var allAgreements = await client.GetFromJsonAsync<List<VacationAgreementResponseDto>>(
            "/api/Presets/GetAgreements", JsonOptions);
        var updated = allAgreements!.FirstOrDefault(a => a.Id == created.Id);
        Assert.NotNull(updated);
        Assert.Equal(2, updated.Details.Count);

        var currentVersion = updated.Details.First(d => d.ValidFrom == today);
        var futureVersion = updated.Details.First(d => d.ValidFrom == future);
        Assert.Equal(future.AddDays(-1), currentVersion.ValidTo);
        Assert.Equal(2.08m, currentVersion.Rate);

        Assert.Null(futureVersion.ValidTo);
        Assert.Equal(3.08m, futureVersion.Rate);

    }

    [Fact]
    public async Task DeleteAgreement_Optional_ChangesIsOfferedToFalse()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today
        );
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<VacationAgreementResponseDto>(JsonOptions);
        Assert.NotNull(created);
        
        var deleteResponse = await client.DeleteAsync($"/api/Presets/DeleteAgreement?id={created.Id}");

        var allAgreements = await client.GetFromJsonAsync<List<VacationAgreementResponseDto>>(
            "/api/Presets/GetAgreements", JsonOptions);
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        var deleted = allAgreements!.FirstOrDefault(a => a.Id == created.Id);
        Assert.NotNull(deleted);
        Assert.False(deleted.IsOffered);
        Assert.Equal(today, deleted.Details.Single().ValidTo);
    }

    [Fact]
    public async Task DeleteAgreement_FutureValidFrom_Deletes()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: false,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today.AddDays(1)
        );
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<VacationAgreementResponseDto>(JsonOptions);
        Assert.NotNull(created);

        var deleteResponse = await client.DeleteAsync($"/api/Presets/DeleteAgreement?id={created.Id}");

        var allAgreements = await client.GetFromJsonAsync<List<VacationAgreementResponseDto>>(
            "/api/Presets/GetAgreements", JsonOptions);
        Assert.NotNull(allAgreements);
        Assert.DoesNotContain(allAgreements, a => a.Id == created.Id);
    }
    
    [Fact]
    public async Task DeleteAgreement_IsMandatory_ReturnsBadRequest()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new CreateVacationAgreementDto(
            Title: "Test Vacation Policy",
            IsMandatory: true,
            Unit: "Days",
            Rate: 2.08m,
            EarningStartDay: 1,
            EarningStartMonth: 9,
            EarningEndDay: 31,
            EarningEndMonth: 8,
            EarningEndOffset: 1,
            UsageStartDay: 1,
            UsageStartMonth: 9,
            UsageEndDay: 31,
            UsageEndMonth: 12,
            UsageEndOffset: 1,
            ValidFrom: today.AddDays(1)
        );
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateAgreement", dto);
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<VacationAgreementResponseDto>(JsonOptions);
        Assert.NotNull(created);

        var deleteResponse = await client.DeleteAsync($"/api/Presets/DeleteAgreement?id={created.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task CanCreateReadAndDeleteClosedDay()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = new UpsertClosedDayDto(
            Date: today.AddDays(1),
            Name: "Test Closed Day"
            );
        var createResponse = await client.PostAsJsonAsync("/api/Presets/CreateClosedDay", dto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ClosedDayDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Test Closed Day", created.Name);

        var allDays = await client.GetFromJsonAsync<List<ClosedDayDto>>(
            "/api/Presets/GetClosedDays", JsonOptions);
        Assert.NotNull(allDays);
        Assert.Contains(allDays, d => d.Id == created.Id);
        
        var deleteResponse = await client.DeleteAsync($"/api/Presets/DeleteClosedDay?id={created.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var allDaysNow = await client.GetFromJsonAsync<List<ClosedDayDto>>(
            "/api/Presets/GetClosedDays", JsonOptions);
        Assert.NotNull(allDaysNow);
        Assert.DoesNotContain(allDaysNow, d => d.Id == created.Id);
        
    }

}