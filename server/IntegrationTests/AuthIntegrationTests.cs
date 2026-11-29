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
            new UpsertClosedDayDto(new DateOnly(2027, 5, 1), "Test Closed Day"));
        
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
            new CreateUserRequestDto("New","Emp", "new.emp@businessesbjerg.com", "password123", Role.Employee));
        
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
            new CreateUserRequestDto("Test","Employee", newEmail, "password123", Role.Employee));
        
        Assert.Equal(HttpStatusCode.Created , createResponse.StatusCode);
        
        //verify the newly created user's password hash works on login
        using var newClient = CreateClient();
        var newUserToken = await LoginAsAsync(newClient, newEmail, "password123");
        Assert.Equal(3, newUserToken.Split('.').Length);
    }

    [Fact]
    public async Task SystemOwner_CanUpdateUser_AndAccountantIsForbidden()
    {
        //1. ARRANGE - Sign in as a SystemOwner and create employee to edit
        using var ownerClient = CreateClient();
        var ownerToken = await LoginAsAsync(ownerClient, "system_owner@businessesbjerg.com");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var initialEmail = $"edit.{Guid.NewGuid():N}@businessesbjerg.com";
        var createRes = await ownerClient.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("Before", "LastName", initialEmail, "Password123!", Role.Employee));
        
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<UserResponseDto>(JsonOptions);
        Assert.NotNull(created);
        
        //2. ACT (happy) SystemOwner updates FirstName, LastName, and Email
        var updatedEmail = $"after.{Guid.NewGuid():N}@businessesbjerg.com";
        var updateRes = await ownerClient.PutAsJsonAsync(
            $"/api/User/{created.Id}",
            new UpdateUserRequestDto("After", "Surname", updatedEmail));
        
        //3. ASSERT (happy) Verify 200 OK  and re-fetch from db
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var fetched = await ownerClient.GetFromJsonAsync<UserResponseDto>($"/api/User/{created.Id}", JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal("After", fetched.FirstName);
        Assert.Equal("Surname", fetched.LastName);
        Assert.Equal(updatedEmail, fetched.Email);
        Assert.Equal(Role.Employee, fetched.Role);
        
        //Accountant must get 403 forbidden
        using var accountantClient = CreateClient();
        var accountantToken = await LoginAsAsync(accountantClient, "accountant@businessesbjerg.com");
        accountantClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accountantToken);

        var forbiddenRes = await accountantClient.PutAsJsonAsync(
            $"/api/User/{created.Id}",
            new UpdateUserRequestDto("Hack", "Attempt", updatedEmail));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRes.StatusCode);
    }

    [Fact]
    public async Task SystemOwner_CanDeactivateEmployee_AndDeactivatedUserCannotLogin()
    {
        //1. Arrange - Sign is as SystemOwner and create a disposable employee
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var email = $"deactivate.{Guid.NewGuid():N}@businessesbjerg.com";
        var createRes = await client.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("Temp", "Employee", email, "Password123!", Role.Employee));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<UserResponseDto>(JsonOptions);
        Assert.NotNull(created);
        
        //2. ACT - SystemOwner soft-deletes the employee
        var deleteRes = await client.DeleteAsync($"/api/User/{created.Id}");
        
        //3. ASSERT - 204 NoContent, hidden from GET endpoints and login return 401
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var getByIdRes = await client.GetAsync($"/api/User/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getByIdRes.StatusCode);

        var allUsers = await client.GetFromJsonAsync<List<UserResponseDto>>("/api/User", JsonOptions);
        Assert.NotNull(allUsers);
        Assert.DoesNotContain(allUsers , u => u.Id == created.Id);

        using var loginClient = CreateClient();
        var loginRes = await loginClient.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto(email, "Password123!"));
        Assert.Equal(HttpStatusCode.Unauthorized, loginRes.StatusCode);
    }

    [Fact]
    public async Task SystemOwner_CannotDeactivateSystemOwner_AndUnknownIdReturnsNotFound()
    {
        //1. ARRANGE - sign in as SystemOwner and capture their own user id from AuthResponseDto
        using var client = CreateClient();
        var loginRes = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto("system_owner@businessesbjerg.com", "Test1234"));
        loginRes.EnsureSuccessStatusCode();

        var auth = await loginRes.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        
        //2. ACT + ASSERT - deactivating SystemOwner must return 400 BadRequest
        var selfDeleteRes = await client.DeleteAsync($"/api/User/{auth.id}");
        Assert.Equal(HttpStatusCode.BadRequest, selfDeleteRes.StatusCode);
        
        //3. ACT + ASSERT - unknown GUID must return 404 NotFound
        var missingRes = await client.DeleteAsync($"/api/User/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingRes.StatusCode);


    }
   
}