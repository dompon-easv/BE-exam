using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using service.DTOs;
using service.interfaces;

namespace service;

public class HolidayRequestService(
    AppDataConnection db,
    IHolidayAccrualProcessor processor,
    IHolidayCalculator calculator,
    IHolidayAccrualService accrualService ) : IHolidayRequestService
{
    public async Task<HolidayRequestResponseDto> CreateRequestAsync(Guid userId,
        CreateHolidayRequestDto dto,
        CancellationToken ct = default)
    {
        if (dto.EndDate < dto.StartDate)
            throw new InvalidOperationException("End date cannot be earlier than start date");

        //catch up accrued hours to today before checking available balance
        await processor.AccrueToDateAsync(userId, ct: ct);

        // verify the selected HolidayPeriod (Week 1–5 vs Week 6) exists and belongs to the caller                                                                           
        var period = await db.GetTable<HolidayPeriod>()
                         .FirstOrDefaultAsync(p => p.Id == dto.BalanceId && p.UserId == userId, ct)
                     ?? throw new KeyNotFoundException("Selected holiday balance period was not found.");

        // ensure requested dates fall inside the agreement's 16-month/12-month spending window.                                                                              
        if (dto.StartDate < period.UsageStart || dto.EndDate > period.UsageEnd)
            throw new InvalidOperationException(
                $"Requested dates must fall within spending period {period.UsageStart:yyyy-MM-dd} to {period.UsageEnd:yyyy-MM-dd}.");

        // block overlapping active requests (Pending, Approved, or awaiting cancellation)                                                                                   
        bool hasOverlap = await db.GetTable<HolidayRequest>()
            .AnyAsync(r => r.UserId == userId
                           && (r.Status == HolidayRequestStatus.Pending
                               || r.Status == HolidayRequestStatus.Approved
                               || r.Status == HolidayRequestStatus.CancellationRequested)
                           && r.StartDate <= dto.EndDate
                           && r.EndDate >= dto.StartDate, ct);

        if (hasOverlap)
            throw new InvalidOperationException("Requested dates overlap with an existing holiday request.");

        // load employee contracts overlapping the requested window along with their Mon–Fri schedules                                                                       
        var contracts = await db.GetTable<Contract>()
            .Where(c => c.UserId == userId
                        && c.ValidFrom <= dto.EndDate
                        && (c.ValidTo == null || c.ValidTo >= dto.StartDate))
            .ToListAsync(ct);

        var contractIds = contracts.Select(c => c.Id).ToList();
        var schedules = contractIds.Count == 0
            ? []
            : await db.GetTable<WorkSchedule>().Where(ws => contractIds.Contains(ws.ContractId)).ToListAsync();

        //attach schedules onto each contract so HolidayCalculator evaluates active weekday hours per day
        var schedulesByContract = schedules.GroupBy(ws => ws.ContractId)
            .ToDictionary(g => g.Key, g => g.ToList());
        foreach (var contract in contracts)
        {
            contract.WorkSchedules = schedulesByContract.TryGetValue(contract.Id, out var list) ? list : [];
        }

        //load company closed days within StartDate ..EndDate so not to let public holidays deduct anything
        var closedDayList = await db.GetTable<ClosedDay>()
            .Where(cd => cd.Date >= dto.StartDate && cd.Date <= dto.EndDate)
            .Select(cd => cd.Date)
            .ToListAsync(ct);

        var deduction = calculator.CalculateDeduction(
            dto.StartDate,
            dto.EndDate,
            contracts,
            closedDayList.ToHashSet());

        if (deduction.HoursDeducted <= 0m)
            throw new InvalidOperationException("Requested range contains no scheduled working hours");

        //compute remaining available hours for this specific period
        //accrued + incoming transfers - outgoing transfer - active/approved requests
        decimal accruedHours = await db.GetTable<HolidayLedgerEntry>()
            .Where(l => l.HolidayPeriodId == period.Id)
            .SumAsync(l => (decimal?)l.Hours, ct) ?? 0m;

        decimal transferredIn = await db.GetTable<HolidayTransferRequest>()
            .Where(t => t.ToBalanceId == period.Id && t.Status == TransferRequestStatus.Approved)
            .SumAsync(t => (decimal?)t.Hours, ct) ?? 0m;

        decimal transferredOut = await db.GetTable<HolidayTransferRequest>()
            .Where(t => t.FromBalanceId == period.Id &&
                        (t.Status == TransferRequestStatus.Approved || t.Status == TransferRequestStatus.Pending))
            .SumAsync(t => (decimal?)t.Hours, ct) ?? 0m;

        //include Pending and CancellationRequested requestes to prevent double-booking the same hours 
        decimal usedOrReserved = await db.GetTable<HolidayRequest>()
            .Where(r => r.BalanceId == period.Id
                        && (r.Status == HolidayRequestStatus.Approved
                            || r.Status == HolidayRequestStatus.Pending
                            || r.Status == HolidayRequestStatus.CancellationRequested))
            .SumAsync(r => (decimal?)r.HoursDeducted, ct) ?? 0m;

        decimal availableHours = accruedHours + transferredIn - transferredOut - usedOrReserved;

        if (deduction.HoursDeducted > availableHours)
        {
            bool allowedWithDebt = await CanCoverWithStatutoryDebtAsync(
                period, availableHours, deduction.HoursDeducted, contracts, ct);
            if (!allowedWithDebt)
                throw new InvalidOperationException(
                    $"Insufficient holiday balance. Available: {availableHours:0.00}h, required: {deduction.HoursDeducted:0.00}h");
        }

        var request = new HolidayRequest
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            BalanceId = period.Id,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            HoursDeducted = deduction.HoursDeducted,
            IsMainHoliday = false,
            Status = HolidayRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await db.InsertAsync(request, token: ct);

        return new HolidayRequestResponseDto(
            request.Id,
            request.UserId,
            request.BalanceId,
            request.StartDate,
            request.EndDate,
            request.HoursDeducted,
            request.IsMainHoliday,
            request.Status,
            request.CreatedAt);

    }

    private async Task<bool> CanCoverWithStatutoryDebtAsync(
        HolidayPeriod period,
        decimal availableHours,
        decimal hoursDeducted,
        List<Contract> contracts, CancellationToken ct)
    
    { //only statutory Danish Holiday Act permits holiday debt
        var agreement = await db.GetTable<VacationAgreement>()
            .FirstOrDefaultAsync(a => a.Id == period.AgreementId, ct);
        if (agreement == null || !agreement.IsMandatory)
            return false;
        
        //1- week debt cap = employee's weekly scheduled hours 
        var activeContract = contracts.OrderByDescending(c => c.ValidFrom).FirstOrDefault();
        if (activeContract == null || activeContract.WorkSchedules.Count == 0)
            return false;
        
        decimal maxDebtHours = activeContract.WorkSchedules.
            Where(ws => ws.Weekday is >=1 and <= 5 && ws.Hours > 0m)
            .Sum(ws => ws.Hours);
        
        //count how many unaccrued months remain until period.EarningEnd
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        decimal remainingAccrual = 0m;

        if (period.EarningEnd >= today)
        {
            var monthStart = new DateOnly(today.Year, today.Month, 1);
            var firstUnaccrued = today.Day == DateTime.DaysInMonth(today.Year, today.Month)
                ? monthStart.AddMonths(1)
                : monthStart;

            var lastEarningMonth = new DateOnly(period.EarningEnd.Year, period.EarningEnd.Month, 1);
            int remainingMonths = firstUnaccrued <= lastEarningMonth
                ? ((lastEarningMonth.Year - firstUnaccrued.Year) * 12) + (lastEarningMonth.Month - firstUnaccrued.Month) + 1
                : 0;

            var detail = await db.GetTable<VacationDetail>()
                .FirstOrDefaultAsync(d => d.AgreementId == period.AgreementId
                                          && (d.ValidTo == null || d.ValidTo >= today), ct);

            if (remainingMonths > 0 && detail?.Rate > 0m)
            {
                decimal monthlyHours = accrualService.CalculateMonthlyAccrualHours(
                    detail.Rate.Value, activeContract.WorkSchedules, 30, 30, detail.Unit ?? "DAYS");
                remainingAccrual = monthlyHours * remainingMonths;
            }
        }

        return calculator.CanCoverWithDebt(availableHours, hoursDeducted, maxDebtHours, remainingAccrual);
    }

    public async Task<HolidayRequestResponseDto> ReviewRequestAsync(Guid requestId, Guid reviewerId, bool approve,
        CancellationToken ct = default)
    {
        //load the request; MyExceptionHandler maps KeyNoyFoundException to 404 Not Found
        var request = await db.GetTable<HolidayRequest>()
                          .FirstOrDefaultAsync(r => r.Id == requestId, ct)
                      ?? throw new KeyNotFoundException("Holiday request was not found");

        //pending and cancellationrequested
        var newStatus = (request.Status, approve) switch
        {
            (HolidayRequestStatus.Pending, true) => HolidayRequestStatus.Approved,
            (HolidayRequestStatus.Pending, false) => HolidayRequestStatus.Rejected,
            (HolidayRequestStatus.CancellationRequested, true) => HolidayRequestStatus.Cancelled,
            (HolidayRequestStatus.CancellationRequested, false) => HolidayRequestStatus.Approved,
            _ => throw new InvalidOperationException(
                "Only pending or cancellation-requested holiday requests can be reviewed.")
        };

        var reviewedAt = DateTime.UtcNow;

        int affected = await db.GetTable<HolidayRequest>()
            .Where(r => r.Id == requestId && r.Status == request.Status)
            .Set(r => r.Status, newStatus)
            .Set(r => r.ReviewedById, reviewerId)
            .Set(r => r.ReviewedAt, reviewedAt)
            .UpdateAsync(ct);

        if (affected == 0)
            throw new InvalidOperationException("Holiday request was already reviewed");
        return new HolidayRequestResponseDto(
            requestId,
            request.UserId,
            request.BalanceId,
            request.StartDate,
            request.EndDate,
            request.HoursDeducted,
            request.IsMainHoliday,
            newStatus,
            request.CreatedAt,
            reviewerId,
            reviewedAt);
    }

    public async Task<List<HolidayRequestResponseDto>> GetRequestsAsync(
        Guid? userId,
        CancellationToken ct = default)
    {
        var query = db.GetTable<HolidayRequest>().AsQueryable();

        if (userId.HasValue)
            query = query.Where(r => r.UserId == userId.Value);

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new HolidayRequestResponseDto(
                r.Id,
                r.UserId,
                r.BalanceId,
                r.StartDate,
                r.EndDate,
                r.HoursDeducted,
                r.IsMainHoliday,
                r.Status,
                r.CreatedAt,
                r.ReviewedById,
                r.ReviewedAt))
            .ToListAsync(ct);
    }

    public async Task<HolidayRequestResponseDto> RequestCancellationAsync(
        Guid requestId,
        Guid callerid,
        CancellationToken ct = default)
    {
        //filter by callerId so employees cannot cancel another colleague's request
        var request = await db.GetTable<HolidayRequest>()
                          .FirstOrDefaultAsync(r => r.Id == requestId && r.UserId == callerid, ct)
                      ?? throw new KeyNotFoundException("Holiday request was not found");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        HolidayRequestStatus newStatus;

        if (request.Status == HolidayRequestStatus.Pending)
        {
            //pending requests were never approved , so employee can cancel directly
            newStatus = HolidayRequestStatus.Cancelled;
        }
        else if (request.Status == HolidayRequestStatus.Approved)
        {
            //only future , unspent approved holidays can be requested for cancellation
            if (request.StartDate <= today)
                throw new InvalidOperationException(
                    "Cannot cancel an approved holiday that has already started or passed");
            newStatus = HolidayRequestStatus.CancellationRequested;
        }
        else
        {
            throw new InvalidOperationException("Only pending or approved future holiday requests can be cancelled");
        }

        int affected = await db.GetTable<HolidayRequest>()
            .Where(r => r.Id == requestId && r.Status == request.Status)
            .Set(r => r.Status, newStatus)
            .UpdateAsync(ct);
        
        if (affected == 0)
            throw new InvalidOperationException("Holiday request status changed concurrently");

        return new HolidayRequestResponseDto(
            request.Id,
            request.UserId,
            request.BalanceId,
            request.StartDate,
            request.EndDate,
            request.HoursDeducted,
            request.IsMainHoliday,
            newStatus,
            request.CreatedAt,
            request.ReviewedById,
            request.ReviewedAt);
    }
    
    public async Task<List<TeamCalendarEntryDto>> GetTeamCalendarAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var query =
            from r in db.HolidayRequests
            join u in db.Users on r.UserId equals u.Id
            where r.Status == HolidayRequestStatus.Approved || r.Status == HolidayRequestStatus.CancellationRequested
            select new { r, u };

        if (from.HasValue)
            query = query.Where(x => x.r.EndDate >= from.Value);

        if (to.HasValue)
            query = query.Where(x => x.r.StartDate <= to.Value);

        return await query
            .OrderBy(x => x.r.StartDate)
            .Select(x => new TeamCalendarEntryDto(
                x.r.Id,
                x.r.UserId,
                $"{x.u.FirstName} {x.u.LastName}",
                x.r.StartDate,
                x.r.EndDate,
                x.r.Status))
            .ToListAsync(ct);
    }
}