using service.DTOs;

namespace service;

public interface IHolidayRequestService
{
    Task<HolidayRequestResponseDto> CreateRequestAsync(
        Guid userId,
        CreateHolidayRequestDto dto,
        CancellationToken ct = default);

    Task<HolidayRequestResponseDto> ReviewRequestAsync(
        Guid requestId,
        Guid reviewerId,
        bool approve,
        CancellationToken ct = default
    );
}