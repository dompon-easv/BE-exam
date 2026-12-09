using infra.Entities;

namespace service.DTOs;


public record TransferHolidayDaysDto(
    Guid EmployeeId,
    Guid FromPeriodId,
    Guid ToPeriodId,
    decimal Hours);

public record HolidayTransferResponseDto(
    Guid Id,
    Guid UserId,
    Guid FromBalanceId,
    Guid? ToBalanceId,
    decimal Hours,
    TransferRequestStatus Status,
    DateTime CreatedAt);