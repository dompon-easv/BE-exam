using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.interfaces;

namespace service;

public class HolidayAccrualProcessor : IHolidayAccrualProcessor
{
    private readonly AppDataConnection _db;
    private readonly IHolidayAccrualService _accrualService;

    public HolidayAccrualProcessor(AppDataConnection db, IHolidayAccrualService accrualService)
    {
        _db = db;
        _accrualService = accrualService;
    }

    public async Task<int> AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct = default)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

        int daysInMonth = DateTime.DaysInMonth(year, month);
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, daysInMonth);

        // 1. Fetch all active/offered agreements and their policy details covering this month
        var activeAgreements = await (
            from a in _db.GetTable<VacationAgreement>()
            from d in _db.GetTable<VacationDetail>().Where(vd => vd.AgreementId == a.Id)
            where (a.IsMandatory || a.IsOffered)
                  && d.ValidFrom <= monthEnd
                  && (d.ValidTo == null || d.ValidTo >= monthStart)
            select new { Agreement = a, Detail = d }
        ).ToListAsync(ct);

        if (activeAgreements.Count == 0)
            return 0;

        // 2. Fetch all active employees
        var employees = await _db.GetTable<User>()
            .Where(u => u.Role == Role.Employee && u.IsActive)
            .ToListAsync(ct);

        int totalEntriesCreated = 0;

        foreach (var employee in employees)
        {
            // Active contracts overlapping this month
            var contracts = await _db.GetTable<Contract>()
                .Where(c => c.UserId == employee.Id
                            && c.ValidFrom <= monthEnd
                            && (c.ValidTo == null || c.ValidTo >= monthStart))
                .ToListAsync(ct);

            if (contracts.Count == 0)
                continue;

            // Associated working schedules
            var contractIds = contracts.Select(c => c.Id).ToList();
            var schedules = await _db.GetTable<WorkSchedule>()
                .Where(ws => contractIds.Contains(ws.ContractId))
                .ToListAsync(ct);

            if (schedules.Count == 0)
                continue;

            // Calculate active contract days within this calendar month
            DateOnly earliestStart = contracts.Min(c => c.ValidFrom);
            DateOnly? latestEnd = contracts.Any(c => c.ValidTo == null)
                ? null
                : contracts.Max(c => c.ValidTo);

            int activeDays = _accrualService.CountActiveDaysInMonth(earliestStart, latestEnd, year, month);
            if (activeDays <= 0)
                continue;

            // 3. Process each agreement (Holiday Act, KL Agreement, etc.)
            foreach (var item in activeAgreements)
            {
                var detail = item.Detail;
                decimal rate = detail.Rate ?? 0m;
                string unit = detail.Unit ?? "DAYS";

                decimal hoursToAccrue = _accrualService.CalculateMonthlyAccrualHours(
                    rate,
                    schedules,
                    activeDays,
                    daysInMonth,
                    unit);

                if (hoursToAccrue <= 0m)
                    continue;

                await using var transaction = await _db.BeginTransactionAsync(ct);

                // Derive the target holiday period boundaries
                var periodTemplate = _accrualService.CreateHolidayPeriod(employee.Id, detail, year, month);

                // await _db.InsertAsync(periodTemplate, token: ct);
                
                // Find existing period bucket or insert new one
                var existingPeriod = await _db.GetTable<HolidayPeriod>()
                    .FirstOrDefaultAsync(p => p.UserId == employee.Id
                                              && p.AgreementId == detail.AgreementId
                                              && p.EarningStart == periodTemplate.EarningStart, ct);

                Guid periodId;
                if (existingPeriod != null)
                {
                    periodId = existingPeriod.Id;
                }
                else
                {
                    await _db.InsertAsync(periodTemplate);
                    periodId = periodTemplate.Id;
                }

                
              /*  await _db.InsertAsync(new HolidayLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    HolidayPeriodId = periodId,
                    EntryType = HolidayLedgerEntryType.MonthlyAccrual,
                    Year = year,
                    Month = month,
                    Hours = hoursToAccrue,
                    CreatedAt = DateTime.UtcNow
                }, token: ct); */
                
                
                // Check idempotency: skip if already deposited for this period/year/month
                bool alreadyAccrued = await _db.GetTable<HolidayLedgerEntry>()
                    .AnyAsync(l => l.HolidayPeriodId == periodId
                                   && l.EntryType == HolidayLedgerEntryType.MonthlyAccrual
                                   && l.Year == year
                                   && l.Month == month, ct);

                if (!alreadyAccrued)
                {
                    await _db.InsertAsync(new HolidayLedgerEntry
                    {
                        Id = Guid.NewGuid(),
                        HolidayPeriodId = periodId,
                        EntryType = HolidayLedgerEntryType.MonthlyAccrual,
                        Year = year,
                        Month = month,
                        Hours = hoursToAccrue,
                        CreatedAt = DateTime.UtcNow
                    });

                    totalEntriesCreated++;
                }

                await transaction.CommitAsync(ct);
            }
        }

        return totalEntriesCreated;
    }

    public async Task<int> AccrueToDateAsync(Guid userId, DateOnly? targetDate = null, CancellationToken ct = default)
    {
    var target = targetDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

    // 1. Find the employee's earliest contract start date
    var contracts = await _db.GetTable<Contract>()
        .Where(c => c.UserId == userId)
        .ToListAsync(ct);

    if (contracts.Count == 0)
        return 0;

    DateOnly earliestStart = contracts.Min(c => c.ValidFrom);
    if (earliestStart > target)
        return 0;

    // 2. Iterate month by month from earliest contract start up to target month
    int totalEntriesCreated = 0;
    var current = new DateOnly(earliestStart.Year, earliestStart.Month, 1);
    var targetMonthStart = new DateOnly(target.Year, target.Month, 1);

    while (current <= targetMonthStart)
    {
        totalEntriesCreated += await AccrueMonthForEmployeeAsync(userId, current.Year, current.Month, ct);
        current = current.AddMonths(1);
    }

    return totalEntriesCreated;
}

private async Task<int> AccrueMonthForEmployeeAsync(Guid userId, int year, int month, CancellationToken ct)
{
    int daysInMonth = DateTime.DaysInMonth(year, month);
    var monthStart = new DateOnly(year, month, 1);
    var monthEnd = new DateOnly(year, month, daysInMonth);

    // Load active contracts overlapping this month
    var contracts = await _db.GetTable<Contract>()
        .Where(c => c.UserId == userId
                    && c.ValidFrom <= monthEnd
                    && (c.ValidTo == null || c.ValidTo >= monthStart))
        .ToListAsync(ct);

    if (contracts.Count == 0)
        return 0;

    var contractIds = contracts.Select(c => c.Id).ToList();
    var schedules = await _db.GetTable<WorkSchedule>()
        .Where(ws => contractIds.Contains(ws.ContractId))
        .ToListAsync(ct);

    if (schedules.Count == 0)
        return 0;

    DateOnly earliestStart = contracts.Min(c => c.ValidFrom);
    DateOnly? latestEnd = contracts.Any(c => c.ValidTo == null) ? null : contracts.Max(c => c.ValidTo);

    int activeDays = _accrualService.CountActiveDaysInMonth(earliestStart, latestEnd, year, month);
    if (activeDays <= 0)
        return 0;

    var activeAgreements = await (
        from a in _db.GetTable<VacationAgreement>()
        from d in _db.GetTable<VacationDetail>().Where(vd => vd.AgreementId == a.Id)
        where (a.IsMandatory || a.IsOffered)
              && d.ValidFrom <= monthEnd
              && (d.ValidTo == null || d.ValidTo >= monthStart)
        select new { Agreement = a, Detail = d }
    ).ToListAsync(ct);

    int created = 0;

    foreach (var item in activeAgreements)
    {
        var detail = item.Detail;
        decimal hoursToAccrue = _accrualService.CalculateMonthlyAccrualHours(
            detail.Rate ?? 0m,
            schedules,
            activeDays,
            daysInMonth,
            detail.Unit ?? "DAYS");

        if (hoursToAccrue <= 0m)
            continue;

        await using var transaction = await _db.BeginTransactionAsync(ct);

        var periodTemplate = _accrualService.CreateHolidayPeriod(userId, detail, year, month);

        var existingPeriod = await _db.GetTable<HolidayPeriod>()
            .FirstOrDefaultAsync(p => p.UserId == userId
                                      && p.AgreementId == detail.AgreementId
                                      && p.EarningStart == periodTemplate.EarningStart, ct);

        Guid periodId;
        if (existingPeriod != null)
        {
            periodId = existingPeriod.Id;
        }
        else
        {
            await _db.InsertAsync(periodTemplate, token: ct);
            periodId = periodTemplate.Id;
        }

        bool alreadyAccrued = await _db.GetTable<HolidayLedgerEntry>()
            .AnyAsync(l => l.HolidayPeriodId == periodId
                           && l.EntryType == HolidayLedgerEntryType.MonthlyAccrual
                           && l.Year == year
                           && l.Month == month, ct);

        if (!alreadyAccrued)
        {
            await _db.InsertAsync(new HolidayLedgerEntry
            {
                Id = Guid.NewGuid(),
                HolidayPeriodId = periodId,
                EntryType = HolidayLedgerEntryType.MonthlyAccrual,
                Year = year,
                Month = month,
                Hours = hoursToAccrue,
                CreatedAt = DateTime.UtcNow
            }, token: ct);

            created++;
        }

        await transaction.CommitAsync(ct);
    }

    return created;
}
}