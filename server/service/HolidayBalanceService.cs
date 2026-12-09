using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.DTOs;
using service.interfaces;

namespace service;

public class HolidayBalanceService(AppDataConnection db, IHolidayAccrualProcessor processor) : IHolidayBalanceService
{
    public async Task<HolidayBalanceResponseDto> GetBalanceAsync(Guid userId, CancellationToken ct = default)
    {
        await processor.AccrueToDateAsync(userId, ct: ct);

        var periods = await db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == userId)
            .ToListAsync(ct);

        if (periods.Count == 0)
            return new HolidayBalanceResponseDto(userId, []);
        
        var agreementIds = periods.Select(p => p.AgreementId).Distinct().ToList();
        
        var agreements = await db.GetTable<VacationAgreement>()
            .Where(a => agreementIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Title, ct);

        var periodIds = periods.Select(p => p.Id).ToList();
        var ledgerHoursByPeriod = await db.GetTable<HolidayLedgerEntry>()
            .Where(l => periodIds.Contains(l.HolidayPeriodId))
            .GroupBy(l => l.HolidayPeriodId)
            .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(l => l.Hours) })
            .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);
        
        var transferredInByPeriod = await db.GetTable<HolidayTransferRequest>()
            .Where(t => t.ToBalanceId != null 
                        && periodIds.Contains(t.ToBalanceId.Value) 
                        && t.Status == TransferRequestStatus.Approved)
            .GroupBy(t => t.ToBalanceId!.Value)
            .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(t => t.Hours) })
            .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var transferredOutByPeriod = await db.GetTable<HolidayTransferRequest>()
            .Where(t => periodIds.Contains(t.FromBalanceId) 
                        && (t.Status == TransferRequestStatus.Approved || t.Status == TransferRequestStatus.Pending))
            .GroupBy(t => t.FromBalanceId)
            .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(t => t.Hours) })
            .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var usedHoursByPeriod = await db.GetTable<HolidayRequest>()
            .Where(r => periodIds.Contains(r.BalanceId)
                        && (r.Status == HolidayRequestStatus.Approved 
                            || r.Status == HolidayRequestStatus.Pending 
                            || r.Status == HolidayRequestStatus.CancellationRequested))
            .GroupBy(r => r.BalanceId)
            .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(r => r.HoursDeducted) })
            .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var periodBalances = new List<HolidayPeriodBalanceDto>();

        foreach (var p in periods)
        {
            agreements.TryGetValue(p.AgreementId, out var title);
            ledgerHoursByPeriod.TryGetValue(p.Id, out var hours);
            transferredInByPeriod.TryGetValue(p.Id, out var transferredIn);
            transferredOutByPeriod.TryGetValue(p.Id, out var transferredOut);
            usedHoursByPeriod.TryGetValue(p.Id, out var usedHours);
            
            decimal transferred = transferredIn - transferredOut;
            decimal available = hours + transferred -  usedHours;

            periodBalances.Add(new HolidayPeriodBalanceDto(

                PeriodId: p.Id,
                AgreementTitle: title ?? "Unknown Agreement",
                EarningStart: p.EarningStart,
                EarningEnd: p.EarningEnd,
                UsageStart: p.UsageStart,
                UsageEnd: p.UsageEnd,
                TotalAccruedHours: hours,
                TransferredHours: transferred,
                UsedHours: usedHours,
                AvailableHours: available
            ));
        }
        return new HolidayBalanceResponseDto(
                UserId: userId,
                Periods: periodBalances
        );
    }
    
}