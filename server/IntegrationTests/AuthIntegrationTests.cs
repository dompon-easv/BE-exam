using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.Entities;
using service.DTOs;

namespace integrationTests;

public class AuthIntegrationTests(CustomWebApplicationFactory factory) :IClassFixture<CustomWebApplicationFactory>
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
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        return auth.Token;
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsOkAndJwt()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/Auth/Login",
            new LoginRequestDto("system_owner@businessesbjerg.com", "Test1234"));
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(Role.SystemOwner, body.Role);
        Assert.Equal(3, body.Token.Split('.').Length);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnUnauthorized()
    {
        using var client = CreateClient();
        
        var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto("anna.jensen@businessesbjerg.com", "WrongPassword"));
        
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_WithoutToken_ReturnUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/api/User");
        
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EmployeeRole_CanReadClosedDays_ForbiddenUsersAndPreset()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var closedDaysResponse = await client.GetAsync("/api/Presets/GetClosedDays");
        var usersResponse = await client.GetAsync("/api/User");
        var createClosedDayResponse = await client.PostAsJsonAsync("/api/Presets/CreateClosedDay",
            new PresetDtos.UpsertClosedDayDto(new DateOnly(2027, 5, 1), "Test Closed Day"));
        
        Assert.Equal(HttpStatusCode.OK, closedDaysResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, usersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createClosedDayResponse.StatusCode);
    }

    [Fact]
    public async Task AccountantRole_CanReadUsers_ForbiddenFromCreatingUsers()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "accountant@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var getUsersResponse = await client.GetAsync("/api/User");
        var createUserResponse = await client.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("New Emp", "new.emp@businessesbjerg.com", "password123", Role.Employee));
        
        Assert.Equal(HttpStatusCode.OK, getUsersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createUserResponse.StatusCode);
    }

    [Fact]
    public async Task SystemOwner_CanCreateUser_AndCreatedUserCanLogin()
    {
        using var client = CreateClient();
        var ownerToken = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var newEmail = $"test.{Guid.NewGuid():N}@businessesbjerg.com";
        var createResponse = await client.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("Test Employee", newEmail, "password123", Role.Employee));
        
        Assert.Equal(HttpStatusCode.Created , createResponse.StatusCode);
        
        //verify the newly created user's password hash works on login
        using var newClient = CreateClient();
        var newUserToken = await LoginAsAsync(newClient, newEmail, "password123");
        Assert.Equal(3, newUserToken.Split('.').Length);
    }
}