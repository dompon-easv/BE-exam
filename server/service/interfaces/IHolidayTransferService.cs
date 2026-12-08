using service.DTOs;

namespace service.interfaces;

public interface IHolidayTransferService
{
    public Task<HolidayTransferResponseDto> TransferHolidayDaysAsync(TransferHolidayDaysDto dto,
        CancellationToken ct = default);
}