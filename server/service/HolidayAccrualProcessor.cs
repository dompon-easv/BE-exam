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

    private sealed record ActiveAgreementPolicy(VacationAgreement Agreement, VacationDetail Detail);

    public HolidayAccrualProcessor(AppDataConnection db, IHolidayAccrualService accrualService)
    {
        _db = db;
        _accrualService = accrualService;
    }

    // Batch job entry point: calculates and saves monthly accruals for every active employee in the company.
    public async Task<int> AccrueMonthForAllActiveUsersAsync(int year, int month, CancellationToken ct = default)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

        var (monthStart, monthEnd) = GetMonthBounds(year, month);

        var activeAgreements = await LoadActiveAgreementsAsync(monthStart, monthEnd, ct);
        if (activeAgreements.Count == 0)
            return 0;

        var employeeIds = await _db.GetTable<User>()
            .Where(u => u.Role == Role.Employee && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(ct);

        int totalEntriesCreated = 0;
        foreach (var employeeId in employeeIds)
        {
            totalEntriesCreated += await AccrueMonthForEmployeeAsync(
                employeeId,
                year,
                month,
                activeAgreements,
                ct);
        }

        return totalEntriesCreated;
    }

    // Real catch-up entry point: calculates missing months up to targetDate (capped at today) and saves them to the DB.
    public async Task<int> AccrueToDateAsync(Guid userId, DateOnly? targetDate = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var target = targetDate ?? today;

        // Safety guard: real DB catch-up can never accrue past today
        if (target > today)
            target = today;

        var (_, _, persistedEntryCount) = await CalculateUserAccrualsAsync(userId, target, persistToDb: true, ct);
        return persistedEntryCount;
    }

    // Forecast entry point: runs the exact same accrual math up to a future date in memory without saving anything to the DB.
    public async Task<(IReadOnlyList<HolidayPeriod> VirtualPeriods, IReadOnlyList<HolidayLedgerEntry> VirtualEntries)> SimulateAccrualsAsync(
        Guid userId,
        DateOnly targetDate,
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (targetDate < today || targetDate > today.AddYears(2))
            throw new InvalidOperationException("Forecast date must be between today and 2 years in the future.");

        var (virtualPeriods, virtualEntries, _) = await CalculateUserAccrualsAsync(userId, targetDate, persistToDb: false, ct);
        return (virtualPeriods, virtualEntries);
    }

    // Shared calculation engine used by both real catch-up (persistToDb = true) and future forecast (persistToDb = false).
    private async Task<(IReadOnlyList<HolidayPeriod> NewPeriods, IReadOnlyList<HolidayLedgerEntry> NewEntries, int PersistedEntryCount)> CalculateUserAccrualsAsync(
        Guid userId,
        DateOnly targetDate,
        bool persistToDb,
        CancellationToken ct)
    {
        // Only active employees earn holiday; non-employees or inactive accounts simply return empty lists.
        bool isEligibleEmployee = await _db.GetTable<User>()
            .AnyAsync(u => u.Id == userId && u.Role == Role.Employee && u.IsActive, ct);

        if (!isEligibleEmployee)
            return ([], [], 0);

        // Load all contracts for this employee from oldest to newest.
        var contracts = await _db.GetTable<Contract>()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.ValidFrom)
            .ToListAsync(ct);

        if (contracts.Count == 0 || contracts.Min(c => c.ValidFrom) > targetDate)
            return ([], [], 0);

        // Load all weekly work schedules (Mon–Fri hours) for those contracts and group them by ContractId.
        var contractIds = contracts.Select(c => c.Id).ToList();
        var schedules = await _db.GetTable<WorkSchedule>()
            .Where(ws => contractIds.Contains(ws.ContractId))
            .ToListAsync(ct);

        if (schedules.Count == 0)
            return ([], [], 0);

        var schedulesByContract = schedules
            .GroupBy(ws => ws.ContractId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<WorkSchedule>)g.ToList());

        // Load all mandatory/offered agreements once upfront so we don't query the DB on every month in the loop.
        var allEligibleAgreements = await (
            from a in _db.GetTable<VacationAgreement>()
            from d in _db.GetTable<VacationDetail>().Where(vd => vd.AgreementId == a.Id)
            where a.IsMandatory || a.IsOffered
            select new ActiveAgreementPolicy(a, d)
        ).ToListAsync(ct);

        // Load holiday buckets that already exist in the DB (using GroupBy so concurrent duplicate rows never crash).
        var existingPeriods = await _db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == userId)
            .ToListAsync(ct);

        var periodsByKey = existingPeriods
            .GroupBy(p => (p.AgreementId, p.EarningStart))
            .ToDictionary(g => g.Key, g => g.First());

        var periodKeyById = existingPeriods.ToDictionary(
            p => p.Id,
            p => (p.AgreementId, p.EarningStart));

        // Load all monthly accruals already recorded in the DB so we skip months the employee has already earned.
        var existingPeriodIds = existingPeriods.Select(p => p.Id).ToList();
        var accruedKeys = new HashSet<(Guid AgreementId, DateOnly EarningStart, int? Year, int? Month)>();

        if (existingPeriodIds.Count > 0)
        {
            var existingEntries = await _db.GetTable<HolidayLedgerEntry>()
                .Where(l => existingPeriodIds.Contains(l.HolidayPeriodId)
                            && l.EntryType == HolidayLedgerEntryType.MonthlyAccrual)
                .Select(l => new { l.HolidayPeriodId, l.Year, l.Month })
                .ToListAsync(ct);

            foreach (var entry in existingEntries)
            {
                if (periodKeyById.TryGetValue(entry.HolidayPeriodId, out var key))
                    accruedKeys.Add((key.AgreementId, key.EarningStart, entry.Year, entry.Month));
            }
        }

        // Collect any brand-new buckets and monthly entries in temporary in-memory lists.
        var newPeriods = new List<HolidayPeriod>();
        var newEntries = new List<HolidayLedgerEntry>();

        // Start from the employee's earliest contract month and stop at the last completed month.
        DateOnly earliestStart = contracts.Min(c => c.ValidFrom);
        var current = new DateOnly(earliestStart.Year, earliestStart.Month, 1);
        var targetMonthStart = new DateOnly(targetDate.Year, targetDate.Month, 1);
        var lastCompletedMonthStart = targetDate.Day == DateTime.DaysInMonth(targetDate.Year, targetDate.Month)
            ? targetMonthStart
            : targetMonthStart.AddMonths(-1);

        // Walk forward one calendar month at a time up to lastCompletedMonthStart.
        while (current <= lastCompletedMonthStart)
        {
            var (monthStart, monthEnd) = GetMonthBounds(current.Year, current.Month);

            // Filter the pre-loaded agreements in memory for this specific month.
            var activeAgreements = allEligibleAgreements
                .Where(x => x.Detail.ValidFrom <= monthEnd && (x.Detail.ValidTo == null || x.Detail.ValidTo >= monthStart))
                .ToList();

            var monthContracts = contracts
                .Where(c => c.ValidFrom <= monthEnd && (c.ValidTo == null || c.ValidTo >= monthStart))
                .ToList();

            if (activeAgreements.Count > 0 && monthContracts.Count > 0)
            {
                int daysInMonth = DateTime.DaysInMonth(current.Year, current.Month);

                foreach (var item in activeAgreements)
                {
                    var detail = item.Detail;

                    decimal hoursToAccrue = CalculateMonthHoursAcrossContracts(
                        detail,
                        monthContracts,
                        schedulesByContract,
                        current.Year,
                        current.Month,
                        daysInMonth);

                    if (hoursToAccrue <= 0m)
                        continue;

                    var periodTemplate = _accrualService.CreateHolidayPeriod(
                        userId,
                        detail,
                        current.Year,
                        current.Month);

                    var periodKey = (detail.AgreementId, periodTemplate.EarningStart);
                    if (!periodsByKey.TryGetValue(periodKey, out var period))
                    {
                        period = periodTemplate;
                        periodsByKey[periodKey] = period;
                        newPeriods.Add(period);
                    }

                    if (accruedKeys.Add((detail.AgreementId, period.EarningStart, current.Year, current.Month)))
                    {
                        newEntries.Add(new HolidayLedgerEntry
                        {
                            Id = Guid.NewGuid(),
                            HolidayPeriodId = period.Id,
                            EntryType = HolidayLedgerEntryType.MonthlyAccrual,
                            Year = current.Year,
                            Month = current.Month,
                            Hours = hoursToAccrue,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }
            }

            current = current.AddMonths(1);
        }

        // Persist the newly calculated buckets and entries only when running a real catch-up (never during forecast).
        int persistedEntryCount = 0;
        if (persistToDb && (newPeriods.Count > 0 || newEntries.Count > 0))
        {
            await using var transaction = await _db.BeginTransactionAsync(ct);

            var periodIdMap = new Dictionary<Guid, Guid>();
            foreach (var p in newPeriods)
            {
                var existing = await _db.GetTable<HolidayPeriod>()
                    .FirstOrDefaultAsync(x => x.UserId == userId
                                              && x.AgreementId == p.AgreementId
                                              && x.EarningStart == p.EarningStart, ct);
                if (existing != null)
                {
                    periodIdMap[p.Id] = existing.Id;
                }
                else
                {
                    await _db.InsertAsync(p, token: ct);
                    periodIdMap[p.Id] = p.Id;
                }
            }

            foreach (var entry in newEntries)
            {
                var actualPeriodId = periodIdMap.GetValueOrDefault(entry.HolidayPeriodId, entry.HolidayPeriodId);
                bool alreadyExists = await _db.GetTable<HolidayLedgerEntry>()
                    .AnyAsync(l => l.HolidayPeriodId == actualPeriodId
                                   && l.EntryType == HolidayLedgerEntryType.MonthlyAccrual
                                   && l.Year == entry.Year
                                   && l.Month == entry.Month, ct);

                if (!alreadyExists)
                {
                    entry.HolidayPeriodId = actualPeriodId;
                    await _db.InsertAsync(entry, token: ct);
                    persistedEntryCount++;
                }
            }

            await transaction.CommitAsync(ct);
        }

        return (newPeriods, newEntries, persistedEntryCount);
    }

    private async Task<int> AccrueMonthForEmployeeAsync(
        Guid userId,
        int year,
        int month,
        IReadOnlyList<ActiveAgreementPolicy> activeAgreements,
        CancellationToken ct)
    {
        if (activeAgreements.Count == 0)
            return 0;

        int daysInMonth = DateTime.DaysInMonth(year, month);
        var (monthStart, monthEnd) = GetMonthBounds(year, month);

        var contracts = await _db.GetTable<Contract>()
            .Where(c => c.UserId == userId
                        && c.ValidFrom <= monthEnd
                        && (c.ValidTo == null || c.ValidTo >= monthStart))
            .OrderBy(c => c.ValidFrom)
            .ToListAsync(ct);

        if (contracts.Count == 0)
            return 0;

        var contractIds = contracts.Select(c => c.Id).ToList();
        var schedules = await _db.GetTable<WorkSchedule>()
            .Where(ws => contractIds.Contains(ws.ContractId))
            .ToListAsync(ct);

        if (schedules.Count == 0)
            return 0;

        var schedulesByContract = schedules
            .GroupBy(ws => ws.ContractId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<WorkSchedule>)g.ToList());

        int created = 0;

        foreach (var item in activeAgreements)
        {
            var detail = item.Detail;
            decimal hoursToAccrue = CalculateMonthHoursAcrossContracts(
                detail,
                contracts,
                schedulesByContract,
                year,
                month,
                daysInMonth);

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

    private decimal CalculateMonthHoursAcrossContracts(
        VacationDetail detail,
        IReadOnlyCollection<Contract> contracts,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<WorkSchedule>> schedulesByContract,
        int year,
        int month,
        int daysInMonth)
    {
        decimal rate = detail.Rate ?? 0m;
        string unit = detail.Unit ?? "DAYS";
        if (rate <= 0m)
            return 0m;

        bool isHourBased = string.Equals(unit, "HOURS", StringComparison.OrdinalIgnoreCase);
        decimal remainingDayCap = rate;
        decimal totalHours = 0m;

        foreach (var contract in contracts)
        {
            if (!schedulesByContract.TryGetValue(contract.Id, out var contractSchedules) || contractSchedules.Count == 0)
                continue;

            int activeDays = _accrualService.CountActiveDaysInMonth(contract.ValidFrom, contract.ValidTo, year, month);
            if (activeDays <= 0)
                continue;

            if (isHourBased)
            {
                totalHours += _accrualService.CalculateMonthlyAccrualHours(
                    rate,
                    contractSchedules,
                    activeDays,
                    daysInMonth,
                    unit);
                continue;
            }

            if (remainingDayCap <= 0m)
                break;

            decimal sliceHours = _accrualService.CalculateMonthlyAccrualHours(
                remainingDayCap,
                contractSchedules,
                activeDays,
                daysInMonth,
                unit);

            totalHours += sliceHours;

            decimal usedDays = activeDays == daysInMonth
                ? remainingDayCap
                : Math.Min(remainingDayCap, 0.07m * activeDays);
            remainingDayCap = Math.Max(0m, remainingDayCap - usedDays);
        }

        return Math.Round(totalHours, 2, MidpointRounding.AwayFromZero);
    }

    private async Task<List<ActiveAgreementPolicy>> LoadActiveAgreementsAsync(
        DateOnly monthStart,
        DateOnly monthEnd,
        CancellationToken ct)
    {
        return await (
            from a in _db.GetTable<VacationAgreement>()
            from d in _db.GetTable<VacationDetail>().Where(vd => vd.AgreementId == a.Id)
            where (a.IsMandatory || a.IsOffered)
                  && d.ValidFrom <= monthEnd
                  && (d.ValidTo == null || d.ValidTo >= monthStart)
            select new ActiveAgreementPolicy(a, d)
        ).ToListAsync(ct);
    }

    private static (DateOnly MonthStart, DateOnly MonthEnd) GetMonthBounds(int year, int month)
    {
        int daysInMonth = DateTime.DaysInMonth(year, month);
        return (new DateOnly(year, month, 1), new DateOnly(year, month, daysInMonth));
    }
}