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

    public async Task<int> AccrueToDateAsync(Guid userId, DateOnly? targetDate = null, CancellationToken ct = default)
    {
        bool isEligibleEmployee = await _db.GetTable<User>()
            .AnyAsync(u => u.Id == userId && u.Role == Role.Employee && u.IsActive, ct);

        if (!isEligibleEmployee)
            return 0;

        var target = targetDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var contracts = await _db.GetTable<Contract>()
            .Where(c => c.UserId == userId)
            .ToListAsync(ct);

        if (contracts.Count == 0)
            return 0;

        DateOnly earliestStart = contracts.Min(c => c.ValidFrom);
        if (earliestStart > target)
            return 0;

        int totalEntriesCreated = 0;
        var current = new DateOnly(earliestStart.Year, earliestStart.Month, 1);

        // Ferieloven § 5: monthly holiday is accrued at the end of each completed month,
        // never prematurely for an in-progress month.
        var targetMonthStart = new DateOnly(target.Year, target.Month, 1);
        var lastCompletedMonthStart = target.Day == DateTime.DaysInMonth(target.Year, target.Month)
            ? targetMonthStart
            : targetMonthStart.AddMonths(-1);

        while (current <= lastCompletedMonthStart)
        {
            var (monthStart, monthEnd) = GetMonthBounds(current.Year, current.Month);
            var activeAgreements = await LoadActiveAgreementsAsync(monthStart, monthEnd, ct);
            totalEntriesCreated += await AccrueMonthForEmployeeAsync(
                userId,
                current.Year,
                current.Month,
                activeAgreements,
                ct);

            current = current.AddMonths(1);
        }

        return totalEntriesCreated;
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
