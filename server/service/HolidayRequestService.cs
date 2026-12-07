using service.DTOs;

namespace service;

public class HolidayRequestService : IHolidayRequestService
{
    public Task<HolidayRequestResponseDto> CreateRequestAsync(Guid userId, CreateHolidayRequestDto dto, CancellationToken ct = default)
    {
        throw new NotImplementedException();
    }
}