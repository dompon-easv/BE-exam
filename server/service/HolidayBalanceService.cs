using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.DTOs;
using service.interfaces;

namespace service;

public class HolidayBalanceService(AppDataConnection db, IHolidayAccrualProcessor processor) : IHolidayBalanceService
{
    public async Task<HolidayBalanceResponseDto> GetBalanceAsync(
        Guid userId,
        DateOnly? asOfDate = null,
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        //  must be today or in the future, up to 2 years ahead
        if (asOfDate.HasValue)
        {
            if (asOfDate.Value < today)
                throw new InvalidOperationException("Forecast date cannot be in the past.");

            if (asOfDate.Value > today.AddYears(2))
                throw new InvalidOperationException("Forecast date cannot be more than 2 years in the future.");
        }

        // for today and save them to the database
        await processor.AccrueToDateAsync(userId, today, ct: ct);
        
        var dbPeriods = await db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == userId)
            .ToListAsync(ct);

        // not saving for forecasts
        IReadOnlyList<HolidayPeriod> virtualPeriods = [];
        IReadOnlyList<HolidayLedgerEntry> virtualEntries = [];

        if (asOfDate.HasValue && asOfDate.Value > today)
        {
            (virtualPeriods, virtualEntries) = await processor.SimulateAccrualsAsync(userId, asOfDate.Value, ct);
        }

        // glue real and simulated buckets together and hide expired ones
        var referenceDate = asOfDate ?? today;
        var activePeriods = dbPeriods
            .Concat(virtualPeriods)
            .Where(p => p.UsageEnd >= referenceDate)
            .OrderBy(p => p.UsageStart)
            .ToList();

        if (activePeriods.Count == 0)
            return new HolidayBalanceResponseDto(userId, []);

        //  agreement titles
        var agreementIds = activePeriods.Select(p => p.AgreementId).Distinct().ToList();
        var agreements = await db.GetTable<VacationAgreement>()
            .Where(a => agreementIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Title, ct);

        // Query the db only using IDs of real buckets
        var dbPeriodIds = dbPeriods
            .Where(p => p.UsageEnd >= referenceDate)
            .Select(p => p.Id)
            .ToList();

        // Sum real accrued hours from the database per bucket
        var ledgerHoursByPeriod = dbPeriodIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await db.GetTable<HolidayLedgerEntry>()
                .Where(l => dbPeriodIds.Contains(l.HolidayPeriodId))
                .GroupBy(l => l.HolidayPeriodId)
                .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(l => l.Hours) })
                .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        // Add the simulated future hours on top of each bucket's total
        foreach (var entry in virtualEntries)
        {
            ledgerHoursByPeriod[entry.HolidayPeriodId] =
                ledgerHoursByPeriod.GetValueOrDefault(entry.HolidayPeriodId) + entry.Hours;
        }

        // Load transfers and holiday requests
        var transferredInByPeriod = dbPeriodIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await db.GetTable<HolidayTransferRequest>()
                .Where(t => t.ToBalanceId != null
                            && dbPeriodIds.Contains(t.ToBalanceId.Value)
                            && t.Status == TransferRequestStatus.Approved)
                .GroupBy(t => t.ToBalanceId!.Value)
                .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(t => t.Hours) })
                .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var transferredOutByPeriod = dbPeriodIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await db.GetTable<HolidayTransferRequest>()
                .Where(t => dbPeriodIds.Contains(t.FromBalanceId)
                            && (t.Status == TransferRequestStatus.Approved || t.Status == TransferRequestStatus.Pending))
                .GroupBy(t => t.FromBalanceId)
                .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(t => t.Hours) })
                .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var usedHoursByPeriod = dbPeriodIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await db.GetTable<HolidayRequest>()
                .Where(r => dbPeriodIds.Contains(r.BalanceId)
                            && (r.Status == HolidayRequestStatus.Approved
                                || r.Status == HolidayRequestStatus.Pending
                                || r.Status == HolidayRequestStatus.CancellationRequested))
                .GroupBy(r => r.BalanceId)
                .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(r => r.HoursDeducted) })
                .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        // Build one DTO card for every visible bucket (both real and simulated)
        var periodBalances = new List<HolidayPeriodBalanceDto>();
        var virtualPeriodIds = virtualPeriods.Select(vp => vp.Id).ToHashSet();

        foreach (var p in activePeriods)
        {
            agreements.TryGetValue(p.AgreementId, out var title);
            ledgerHoursByPeriod.TryGetValue(p.Id, out var hours);
            transferredInByPeriod.TryGetValue(p.Id, out var transferredIn);
            transferredOutByPeriod.TryGetValue(p.Id, out var transferredOut);
            usedHoursByPeriod.TryGetValue(p.Id, out var usedHours);

            decimal transferred = transferredIn - transferredOut;
            decimal available = hours + transferred - usedHours;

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
                AvailableHours: available,
                IsProjected: virtualPeriodIds.Contains(p.Id)
            ));
        }
        return new HolidayBalanceResponseDto(
            UserId: userId,
            Periods: periodBalances
        );
    }
}