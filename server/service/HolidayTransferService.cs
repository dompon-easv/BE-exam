using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.DTOs;
using service.interfaces;

namespace service;

public class HolidayTransferService(
    AppDataConnection db,
    IHolidayAccrualProcessor processor) : IHolidayTransferService
{

   public async Task<HolidayTransferResponseDto> TransferHolidayDaysAsync(
    TransferHolidayDaysDto dto, 
    CancellationToken ct = default)
{
   await processor.AccrueToDateAsync(dto.EmployeeId, ct: ct);

    var fromPeriod = await db.GetTable<HolidayPeriod>()
        .FirstOrDefaultAsync(p => p.Id == dto.FromPeriodId && p.UserId == dto.EmployeeId, ct)
        ?? throw new KeyNotFoundException("Source holiday period was not found.");

    var toPeriod = await db.GetTable<HolidayPeriod>()
        .FirstOrDefaultAsync(p => p.Id == dto.ToPeriodId && p.UserId == dto.EmployeeId, ct)
        ?? throw new KeyNotFoundException("Target holiday period was not found.");

    if (toPeriod.EarningStart <= fromPeriod.EarningStart)
    {
        throw new InvalidOperationException("Target period must be later than the source period.");
    }

    var contract = await db.GetTable<Contract>()
        .Where(c => c.UserId == dto.EmployeeId 
                    && c.ValidFrom <= fromPeriod.UsageEnd 
                    && (c.ValidTo == null || c.ValidTo >= fromPeriod.UsageStart))
        .OrderByDescending(c => c.ValidFrom)
        .FirstOrDefaultAsync(ct)
        ?? throw new InvalidOperationException("No active contract found for the employee in this period.");

    decimal maxTransferHours = contract.Fte * 37.0m;

    if (dto.Hours <= 0m || dto.Hours > maxTransferHours)
    {
        throw new InvalidOperationException(
            $"You can transfer between 0 and {maxTransferHours:0.00} hours (1 week at FTE {contract.Fte:0.00}).");
    }

    decimal accruedHours = await db.GetTable<HolidayLedgerEntry>()
        .Where(l => l.HolidayPeriodId == fromPeriod.Id)
        .SumAsync(l => (decimal?)l.Hours, ct) ?? 0m;

    decimal alreadyTransferredIn = await db.GetTable<HolidayTransferRequest>()
        .Where(t => t.ToBalanceId == fromPeriod.Id && t.Status == TransferRequestStatus.Approved)
        .SumAsync(t => (decimal?)t.Hours, ct) ?? 0m;

    decimal alreadyTransferredOut = await db.GetTable<HolidayTransferRequest>()
        .Where(t => t.FromBalanceId == fromPeriod.Id &&
                    (t.Status == TransferRequestStatus.Approved || t.Status == TransferRequestStatus.Pending))
        .SumAsync(t => (decimal?)t.Hours, ct) ?? 0m;

    decimal usedOrScheduledHours = await db.GetTable<HolidayRequest>()
        .Where(r => r.BalanceId == fromPeriod.Id
                    && (r.Status == HolidayRequestStatus.Approved 
                        || r.Status == HolidayRequestStatus.Pending))
        .SumAsync(r => (decimal?)r.HoursDeducted, ct) ?? 0m;

    decimal availableHours = accruedHours + alreadyTransferredIn - alreadyTransferredOut - usedOrScheduledHours;

    if (availableHours > maxTransferHours)
    {
        throw new InvalidOperationException(
            $"Cannot transfer holiday. Employee still has {availableHours:0.00}h remaining. " +
            $"Under the rules, at most {maxTransferHours:0.00}h (1 week) can remain unspent to qualify for a transfer.");
    }

    if (dto.Hours > availableHours)
    {
        throw new InvalidOperationException(
            $"Insufficient available holiday to transfer. Available: {availableHours:0.00}h, requested: {dto.Hours:0.00}h.");
    }

    var transfer = new HolidayTransferRequest
    {
        Id = Guid.NewGuid(),
        UserId = dto.EmployeeId,
        FromBalanceId = fromPeriod.Id,
        ToBalanceId = toPeriod.Id,
        Hours = dto.Hours,
        Status = TransferRequestStatus.Approved,
        CreatedAt = DateTime.UtcNow
    };

    await db.InsertAsync(transfer, token: ct);

    return new HolidayTransferResponseDto(
        transfer.Id,
        transfer.UserId,
        transfer.FromBalanceId,
        transfer.ToBalanceId,
        transfer.Hours,
        transfer.Status,
        transfer.CreatedAt);
}
}