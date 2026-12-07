using infra.data;
using LinqToDB.Async;
using service.Auth;
using service.DTOs;
using service.Security;

namespace service;

public class AuthService(
    AppDataConnection db,
    IPasswordHasher hasher,
    IAuthorizationService authorizationService)
{
    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto)
    {
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.Email.ToLower() == dto.Email.Trim().ToLower());

        if (user == null || !user.IsActive || !hasher.VerifyHashedPassword(dto.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Invalid email or password");
        }
        
        //placeholder for jwt
        string token = authorizationService.GenerateToken(user);

        return new AuthResponseDto(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Role,
            token,
            user.MustChangePassword);
    }

    public Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto dto)
    {
        // TODO (#64 Step 1 Green):
        // 1. Make method async and load active user by userId (throw UnauthorizedAccessException if missing/inactive).
        // 2. Verify dto.CurrentPassword via hasher.VerifyHashedPassword (throw ValidationException if wrong).
        // 3. Validate dto.NewPassword is at least 8 chars and differs from dto.CurrentPassword (throw ValidationException).
        // 4. Hash dto.NewPassword, update PasswordHash, and set MustChangePassword = false in db.Users.
        throw new NotImplementedException();
    }
}