using infra.Entities;

namespace service.DTOs;

    public record LoginRequestDto(
        string Email,
        string Password)
        ;

    public record AuthResponseDto(
        Guid id,
        string FirstName,
        string LastName,
        string Email,
        Role Role,
        string Token ); //jwt
