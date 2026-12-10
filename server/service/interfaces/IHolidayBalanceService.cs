using service.DTOs;

namespace service;

public interface IHolidayBalanceService
{
    Task<HolidayBalanceResponseDto> GetBalanceAsync(Guid userId, DateOnly? asOfDate = null, CancellationToken ct = default);
}