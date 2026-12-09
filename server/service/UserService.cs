using System.ComponentModel.DataAnnotations;
using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.DTOs;
using service.Security;

namespace service;

public class UserService(AppDataConnection db, IPasswordHasher hasher)
{

    public async Task<List<UserResponseDto>> GetUsersAsync()
    {
        return await db.Users
            .Where(u => u.IsActive)
            .Select(u => 
                new UserResponseDto(u.Id, u.FirstName,u.LastName, u.Email, u.Role))
            .ToListAsync();
    }

    public async Task<UserResponseDto> GetUserByIdAsync(Guid id)
    {
        var user = await db.Users
            .Where(u => u.Id == id && u.IsActive)
            .Select(u => new UserResponseDto(u.Id, u.FirstName, u.LastName, u.Email, u.Role))
            .FirstOrDefaultAsync();

        return user ?? throw new KeyNotFoundException("User not found.");
    }

    public async Task<UserResponseDto> CreateUserAsync(CreateUserRequestDto dto)
    {
        string normalisedEmail = await ValidateUserEmailAsync(dto.Email);
        await ValidateSingleRoleAsync(dto.Role);
        
        string hashedPassword = hasher.HashAndSaltPassword(dto.Password);

        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Email = normalisedEmail,
            PasswordHash = hashedPassword,
            Role = dto.Role,
            IsActive = true,
            MustChangePassword = true
        };

        await db.InsertAsync(user);

        return new UserResponseDto(user.Id, user.FirstName,user.LastName, user.Email, user.Role);
        
    }


    public async Task<UserResponseDto> UpdateUserAsync(Guid id, UpdateUserRequestDto dto)
    {
        var existing = await db.Users.FirstOrDefaultAsync(u => u.Id == id)
                       ?? throw new KeyNotFoundException("User not found");

        if (!existing.IsActive)
        {
            throw new ValidationException("Cannot update a deactivated user.");
        }

        string normalisedEmail = await ValidateUserEmailAsync(dto.Email, excludeUserId: id);
        string trimmedFirstName = dto.FirstName.Trim();
        string trimmedLastName = dto.LastName.Trim();

        await db.Users
            .Where(u => u.Id == id)
            .Set(u => u.FirstName, trimmedFirstName)
            .Set(u => u.LastName, trimmedLastName)
            .Set(u => u.Email, normalisedEmail)
            .UpdateAsync();

        return new UserResponseDto(id, trimmedFirstName, trimmedLastName, normalisedEmail, existing.Role);
    }

    public async Task DeactivateUserAsync(Guid id)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id)
                   ?? throw new KeyNotFoundException("User not found.");
        if (user.Role == Role.SystemOwner)
        {
            throw new ValidationException("Cannot deactivate the System Owner.");
        }

        if (!user.IsActive)
        {
            return;
        }

        await db.Users
            .Where(u => u.Id == id)
            .Set(u => u.IsActive, false)
            .UpdateAsync();
    }
    
    private async Task ValidateSingleRoleAsync(Role role)
    {
        if (role == Role.SystemOwner && await db.Users.AnyAsync(u =>
                u.Role == Role.SystemOwner && u.IsActive ))
        {
            throw new ValidationException("Only one System Owner is permitted");
        }

        if (role == Role.Accountant && await db.Users.AnyAsync(u =>
                u.Role == Role.Accountant && u.IsActive ))
        {
            throw new ValidationException("Only one Accountant is permitted");
        }
    }
    private async Task<string> ValidateUserEmailAsync(string email, Guid? excludeUserId = null)
    {
        string normalisedEmail = email.Trim().ToLower();
        if (!normalisedEmail.EndsWith("@businessesbjerg.dk", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("Email must belong to the @businessesbjerg.dk domain");
        }

        bool emailExists = await db.Users.AnyAsync(u =>
            u.Email.ToLower() == normalisedEmail && (!excludeUserId.HasValue || u.Id != excludeUserId.Value));
        if (emailExists)
        {
            throw new ValidationException($"A user with email '{email}' already exists");
        }

        return normalisedEmail;
    }

    public async Task ResetPasswordAsync(Guid id, ResetPasswordRequestDto dto)
    {
        //enforce minimum length on the admin-issued temporary password
        if (string.IsNullOrWhiteSpace(dto.TemporaryPassword) || dto.TemporaryPassword.Length < 8)
        {
            throw new ValidationException("Tempory password must be at least 8 characters long");
        }
        
        //confirm the target user exists before modifying credentials
        _ = await db.Users.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new KeyNotFoundException("User not found");
        
        //store new Argon2Id hash and force password change on the user's next login
        string tempHash = hasher.HashAndSaltPassword(dto.TemporaryPassword);

        await db.Users
            .Where(u => u.Id == id)
            .Set(u => u.PasswordHash, tempHash)
            .Set(u => u.MustChangePassword, true)
            .UpdateAsync();
    }
    
    
}