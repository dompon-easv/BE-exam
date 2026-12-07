using service.DTOs;

namespace service;

public interface IHolidayBalanceService
{
    Task<HolidayBalanceResponseDto> GetBalanceAsync(Guid userId, CancellationToken ct = default);
}