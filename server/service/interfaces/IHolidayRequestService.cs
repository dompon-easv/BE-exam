using service.DTOs;

namespace service;

public interface IHolidayRequestService
{
    Task<HolidayRequestResponseDto> CreateRequestAsync(
        Guid userId,
        CreateHolidayRequestDto dto,
        CancellationToken ct = default);
}