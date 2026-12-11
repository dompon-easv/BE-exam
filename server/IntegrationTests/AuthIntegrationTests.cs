using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using infra.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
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
    //login and return full AuthResponseDto
    private async Task<AuthResponseDto> LoginWithResponseAsync(
        HttpClient client,
        string email,
        string password = "Test1234")
    {
        var response = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequestDto(email, password));
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private async Task<UserResponseDto> CreateTestEmployeeAsync(
        string prefix = "test",
        string password = "Test1234")
    {
        using var ownerClient = CreateClient();
        var ownerToken = await LoginAsAsync(ownerClient, "system_owner@businessesbjerg.dk");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        
        var email = $"{prefix}.{Guid.NewGuid():N}@businessesbjerg.dk";
        var createRes = await ownerClient.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("Test", "Employee", email, password, Role.Employee));
        createRes.EnsureSuccessStatusCode();

        var created = await createRes.Content.ReadFromJsonAsync<UserResponseDto>(JsonOptions);
        Assert.NotNull(created);
        return created;

    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsOkAndJwt()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/Auth/Login",
            new LoginRequestDto("system_owner@businessesbjerg.dk", "Test1234"));
        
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
            new LoginRequestDto("anna.jensen@businessesbjerg.dk", "WrongPassword"));
        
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
    public async Task EmployeeRole_CanReadClosedDays_ForbiddenPresetAndUsers()
    {
        using var client = CreateClient();
        var token = await LoginAsAsync(client, "anna.jensen@businessesbjerg.dk");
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
        var token = await LoginAsAsync(client, "accountant@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var getUsersResponse = await client.GetAsync("/api/User");
        var createUserResponse = await client.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("New","Emp", "new.emp@businessesbjerg.dk", "password123", Role.Employee));
        
        Assert.Equal(HttpStatusCode.OK, getUsersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createUserResponse.StatusCode);
    }

    [Fact]
    public async Task SystemOwner_CanCreateUser_AndCreatedUserCanLogin()
    {
        using var client = CreateClient();
        var ownerToken = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var newEmail = $"test.{Guid.NewGuid():N}@businessesbjerg.dk";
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
        var ownerToken = await LoginAsAsync(ownerClient, "system_owner@businessesbjerg.dk");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var initialEmail = $"edit.{Guid.NewGuid():N}@businessesbjerg.dk";
        var createRes = await ownerClient.PostAsJsonAsync(
            "/api/User",
            new CreateUserRequestDto("Before", "LastName", initialEmail, "Password123!", Role.Employee));
        
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<UserResponseDto>(JsonOptions);
        Assert.NotNull(created);
        
        //2. ACT (happy) SystemOwner updates FirstName, LastName, and Email
        var updatedEmail = $"after.{Guid.NewGuid():N}@businessesbjerg.dk";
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
        var accountantToken = await LoginAsAsync(accountantClient, "accountant@businessesbjerg.dk");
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
        var token = await LoginAsAsync(client, "system_owner@businessesbjerg.dk");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var email = $"deactivate.{Guid.NewGuid():N}@businessesbjerg.dk";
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
            new LoginRequestDto("system_owner@businessesbjerg.dk", "Test1234"));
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

    [Fact]
    public async Task ChangePassword_WithoutToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/Auth/change-password",
            new ChangePasswordRequestDto("Test1234", "NewSecurePass1"));
            
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        
    }

    [Fact]
    public async Task CreatedUser_MustChangePassword_AndChangePasswordUpdatesHashAndClearsFlag()
    {
        //provide a new employee with a temporary password
        var created = await CreateTestEmployeeAsync("pwtest", "TempPass1");

        //first login succeeds and reports MustChangePassword = true
        using var userClient = CreateClient();
        var firstAuth = await LoginWithResponseAsync(userClient, created.Email, "TempPass1");
        Assert.True(firstAuth.MustChangePassword);
        
        //user changes their password via api/Auth/change-password
        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firstAuth.Token);
        var changeRes = await userClient.PostAsJsonAsync(
            "/api/Auth/change-password",
            new ChangePasswordRequestDto("TempPass1", "NewSecurePass1"));
        Assert.Equal(HttpStatusCode.NoContent, changeRes.StatusCode);
        
        //old temporary password fails and new password clears MustChangePassword
        var oldLoginRes = await userClient.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto(created.Email, "TempPass1"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldLoginRes.StatusCode);


        var newAuth = await LoginWithResponseAsync(userClient, created.Email, "NewSecurePass1");
        Assert.False(newAuth.MustChangePassword);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentOrTooShortNew_ReturnBadRequest()
    {
        var created = await CreateTestEmployeeAsync("pwval", "TempPass1");
        using var userClient = CreateClient();
        var userToken = await LoginAsAsync(userClient, created.Email, "TempPass1");
        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);
        
        //wrong current password must return 400 BadRequest
        var wrongCurrentRes = await userClient.PostAsJsonAsync(
            "/api/Auth/change-password",
            new ChangePasswordRequestDto("WrongPass1", "NewSecurePass1"));
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrentRes.StatusCode);
        
        //new password shorter than 8 characters must return 400 BadRequest
        var shortNewRes = await userClient.PostAsJsonAsync(
            "/api/Auth/change-password",
            new ChangePasswordRequestDto("TempPass1", "short"));
        Assert.Equal(HttpStatusCode.BadRequest, shortNewRes.StatusCode);
        
        //reusing the same password must return 400 BadRequest
        var samePasswordRes = await userClient.PostAsJsonAsync(                                                                                                               
            "/api/Auth/change-password",                                                                                                                                      
            new ChangePasswordRequestDto("TempPass1", "TempPass1"));                                                                                                          
        Assert.Equal(HttpStatusCode.BadRequest, samePasswordRes.StatusCode);  
    }

    [Fact]
    public async Task SystemOwner_CanResetPassword_AndNonOwnerIsForbidden()
    {
        //regular employee tries to call admin reset-password
        using var employeeClient = CreateClient();
        var employeeToken = await LoginAsAsync(employeeClient,"anna.jensen@businessesbjerg.dk");
        employeeClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);
        
        //non SystemOwner receives 403 Forbidden
        var forbiddenRes = await employeeClient.PostAsJsonAsync(
            $"/api/User/{Guid.NewGuid()}/reset-password",
            new ResetPasswordRequestDto("ResetTemp1"));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRes.StatusCode);
        
        //provide employee and authenticate as SystemOwner
        var created = await CreateTestEmployeeAsync("pwreset", "InitialPass1");
        using var ownerClient = CreateClient();
        var ownerToken = await LoginAsAsync(ownerClient, "system_owner@businessesbjerg.dk");
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        
        //system owner resets the user's password to a new temporary password
        var resetRes = await ownerClient.PostAsJsonAsync(
            $"/api/User/{created.Id}/reset-password",
            new ResetPasswordRequestDto("ResetTemp1"));
        Assert.Equal(HttpStatusCode.NoContent, resetRes.StatusCode);
        
        //old password fails, temporary passwrod logs in with MustChangePassword = true
        var oldLoginRes = await ownerClient.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto(created.Email, "InitialPass1"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldLoginRes.StatusCode);

        var resetAuth = await LoginWithResponseAsync(ownerClient, created.Email, "ResetTemp1");
        Assert.True(resetAuth.MustChangePassword);
        
        //unknown user ID returns 404 NotFound
        var missingRes = await ownerClient.PostAsJsonAsync(
            $"/api/User/{Guid.NewGuid()}/reset-password",
            new ResetPasswordRequestDto("ResetTemp1"));
        Assert.Equal(HttpStatusCode.NotFound, missingRes.StatusCode);
    }

    [Fact]
    public void Production_WithoutSeedPassword_ThrowsInvalidOperationException()
    {
        //arrange - use a fresh factor so each run gets en empty SQLite file before SeedUsersAsync executes
        using var baseFactory = new CustomWebApplicationFactory();
        using var prodFactory = baseFactory.WithWebHostBuilder(builder =>
        {
            //override environment after base ConfigureWebHost to force Production seeding rules
            builder.UseEnvironment("Production");
        });
        
        //startup fails fast when Seed:SystemOwnerPassword is missing in Production
        Assert.Throws<InvalidOperationException>(() => prodFactory.CreateClient());
    }

    [Fact]
    public async Task Production_WithOnlySystemOwnerPassword_SeedsOnlySystemOwner()
    {
        //boot Production host with Seed:SystemOwnerPassword provided via configuration
        using var baseFactory = new CustomWebApplicationFactory();                                                                                                            
        using var prodFactory = baseFactory.WithWebHostBuilder(builder =>                                                                                                     
        {                                                                                                                                                                     
            builder.UseEnvironment("Production");                                                                                                                             
            builder.ConfigureAppConfiguration((_, config) =>                                                                                                                  
            {                                                                                                                                                                 
                config.AddInMemoryCollection(new Dictionary<string, string?>                                                                                                  
                {                                                                                                                                                             
                    ["Seed:SystemOwnerPassword"] = "ProdOwnerSecret1"                                                                                                         
                });                                                                                                                                                           
            });                                                                                                                                                               
        });

        using var client = prodFactory.CreateClient();
        
        //SystemOwner logs in with configure secret and MustChangePassword = true
        var ownerAuth = await LoginWithResponseAsync(
            client,
            "system_owner@businessesbjerg.dk",
            "ProdOwnerSecret1");
        Assert.True(ownerAuth.MustChangePassword);
        
        //demo employee accounts are not seeded without Seed:DemoUserPassword
        var demoLoginRes = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new LoginRequestDto("anna.jensen@businessesbjerg.dk", "Test1234"));
        Assert.Equal(HttpStatusCode.Unauthorized, demoLoginRes.StatusCode);
    }
   
    [Fact]
    public async Task Production_WithDemoPassword_SeedsDemoUsersWithConfiguredSecret()
    {
        // boot Production host with both SystemOwner and DemoUser secrets set  
        using var baseFactory = new CustomWebApplicationFactory();                                                                                                            
            using var prodFactory = baseFactory.WithWebHostBuilder(builder =>                                                                                                     
            {                                                                                                                                                                     
                builder.UseEnvironment("Production");                                                                                                                             
                builder.ConfigureAppConfiguration((_, config) =>                                                                                                                  
                {                                                                                                                                                                 
                    config.AddInMemoryCollection(new Dictionary<string, string?>                                                                                                  
                    {                                                                                                                                                             
                        ["Seed:SystemOwnerPassword"] = "ProdOwnerSecret1",                                                                                                        
                        ["Seed:DemoUserPassword"] = "ProdDemoSecret1"                                                                                                             
                    });                                                                                                                                                           
                });                                                                                                                                                               
            });
            using var client = prodFactory.CreateClient();
           
            //hardcoded Test1234 must fail in Production
            var hardcodedLoginRes = await client.PostAsJsonAsync(
                "/api/Auth/login",
                new LoginRequestDto("anna.jensen@businessesbjerg.dk",
                    "Test1234"));
            Assert.Equal(HttpStatusCode.Unauthorized, hardcodedLoginRes.StatusCode);
            
            //demo accounts use configured secret with MustChangePassword = false
            var demoAuth = await LoginWithResponseAsync(
                client,
                "anna.jensen@businessesbjerg.dk",
                "ProdDemoSecret1");
            Assert.False(demoAuth.MustChangePassword);

    }
   
}