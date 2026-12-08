using System.ComponentModel.DataAnnotations;
using infra.data;
using LinqToDB;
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

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto dto)
    {
        //only active account may rotate their password
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive)
                   ?? throw new UnauthorizedAccessException("User is not active");
        
        //verify the caller knows the current passwrod
        if (!hasher.VerifyHashedPassword(dto.CurrentPassword, user.PasswordHash))
        {
            throw new ValidationException("Current password is incorrect");
        }
        
        //enforce minimum length 
        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 8)
        {
            throw new ValidationException("New password must be at least 8 characters long");
        }
        
        ///reject reusing the existing password
        if (dto.NewPassword == dto.CurrentPassword)
        {
            throw new ValidationException("New password must be different that the current one");
        }
        
        //hash with fresh Argo2id salt and clear the forced-change flag atomically
        string newHash = hasher.HashAndSaltPassword(dto.NewPassword);

        await db.Users
            .Where(u => u.Id == userId)
            .Set(u => u.PasswordHash, newHash)
            .Set(u => u.MustChangePassword, false)
            .UpdateAsync();

    }
}