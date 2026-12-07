using infra.Entities;

namespace service.DTOs;

    public record CreateUserRequestDto(
        string FirstName,
        string LastName,
        string Email,
        string Password,
        Role Role);

    public record UpdateUserRequestDto(
        string FirstName,
        string LastName,
        string Email);

    public record UserResponseDto(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        Role Role);
        
        public record ResetPasswordRequestDto(string TemporaryPassword);