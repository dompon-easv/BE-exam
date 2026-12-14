using System.Text;
using API;
using infra.data;

using LinqToDB;
using Npgsql;
using service;
using service.Data;
using service.Security;

using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NSwag;
using NSwag.Generation.Processors.Security;
using service.Auth;
using service.interfaces;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// Select the database provider based on connection string format:                                                                                                            
// 1) Empty -> default local development SQLite file (db.db).                                                                                                                 
// 2) Starts with "Data Source=" -> isolated SQLite file (used by E2E tests).                                                                                                 
// 3) Otherwise -> PostgreSQL (Production on Fly.io).  
var dataOptions = string.IsNullOrWhiteSpace(connectionString)
        ? new DataOptions().UseSQLite("Data Source=db.db")
        : connectionString.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase)
        ? new DataOptions().UseSQLite(connectionString)
        : new DataOptions().UsePostgreSQL(NormalizePostgresConnectionString(connectionString));

var options = new DataOptions<AppDataConnection>(dataOptions);
builder.Services.AddScoped<AppDataConnection>(_ => new AppDataConnection(options));

//security
builder.Services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
builder.Services.AddScoped<IAuthorizationService, JWTAuthorizationService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IConfiguration>((options, configuration) =>
        {
                var jwtSecret = configuration["JwtSecret"]
                                ?? throw new InvalidOperationException("JwtSecret is missing");
                        
                options.TokenValidationParameters = new TokenValidationParameters
                {
                        ValidateIssuer = true,
                        ValidIssuer = JWTAuthorizationService.Issuer,
                        ValidateAudience = true,
                        ValidAudience = JWTAuthorizationService.Audience,
                        ClockSkew = TimeSpan.Zero,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                };
        });

builder.Services.AddAuthorization();


//services
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IPresetService, PresetService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IHolidayAccrualService, HolidayAccrualService>();
builder.Services.AddScoped<IHolidayAccrualProcessor, HolidayAccrualProcessor>();
builder.Services.AddScoped<IHolidayBalanceService, HolidayBalanceService>();
builder.Services.AddScoped<IHolidayCalculator, HolidayCalculator>();
builder.Services.AddScoped<IHolidayRequestService, HolidayRequestService>();
builder.Services.AddScoped<IHolidayTransferService, HolidayTransferService>();

// Configure JSON serializer to emit string enum values instead of numbers   
builder.Services.AddControllers().AddJsonOptions(options =>
{
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddExceptionHandler<MyExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHttpClient();



builder.Services.AddOpenApiDocument(document =>
{
        document.AddSecurity("bearer", Enumerable.Empty<string>(), new OpenApiSecurityScheme
        {
                Type = OpenApiSecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Paster the JWT returned from /login"
        });
        
        document.OperationProcessors.Add(new AspNetCoreOperationSecurityScopeProcessor("bearer"));
});

//default local dev use HTTP because Bun and Vite serve http locally
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:3000,http://localhost5173").
        Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
{
        options.AddPolicy("AllowClient", policy =>
        {
                policy.WithOrigins(allowedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod();
        });
});

var app = builder.Build();

app.UseCors("AllowClient");
app.UseOpenApi();
app.UseSwaggerUi();
app.UseExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
        var db = scope.ServiceProvider.GetRequiredService<AppDataConnection>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        //db.CreateTable<User>(tableOptions: TableOptions.CreateIfNotExists);
        //I've moved this line to the seeder
        // Seed hardcoded demo accounts only in Development and IntegrationTests; Production requires configured secrets                                                      
        bool seedDemoData = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("IntegrationTests");                                                             
        await DatabaseSeeder.SeedAsync(db, hasher, app.Configuration, seedDemoData); 
}
//to verify container startup 
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapControllers();
app.Run();

static string NormalizePostgresConnectionString(string raw)
{
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
                return raw;
        
        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);

        var csb = new NpgsqlConnectionStringBuilder
        {
                Host = uri.Host,
                Port = uri.IsDefaultPort ? 5432 : uri.Port,
                Database = uri.AbsolutePath.TrimStart('/'),
                Username = Uri.UnescapeDataString(userInfo[0]),
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
                SslMode = SslMode.Require
        };
        return csb.ConnectionString;
}

public partial class Program
{
        
}
