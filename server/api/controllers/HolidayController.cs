using System.Security.Claims;
using infra.data;
using infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service.DTOs;
using service.interfaces;

namespace api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class HolidayController : ControllerBase
{
    private readonly AppDataConnection _db;
    private readonly IHolidayAccrualProcessor _processor;

    public HolidayController(AppDataConnection db, IHolidayAccrualProcessor processor)
    {
        _db = db;
        _processor = processor;
    }

    [HttpGet("balance")]
    public async Task<ActionResult<HolidayBalanceResponseDto>> GetBalance(
        [FromQuery] Guid? userId,
        CancellationToken ct)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();

        var isManager = User.IsInRole(nameof(Role.SystemOwner)) || User.IsInRole(nameof(Role.Accountant));

        var targetUserId = userId ?? callerId;

        // Security: regular employees can ONLY view their own balance
        if (targetUserId != callerId && !isManager)
            return Forbid();

        await _processor.AccrueToDateAsync(targetUserId, ct: ct);

        var periods = await _db.GetTable<HolidayPeriod>()
            .Where(p => p.UserId == targetUserId)
            .ToListAsync(ct);

        if (periods.Count == 0)
        {
            return Ok(new HolidayBalanceResponseDto(targetUserId, []));
        }

        var agreementIds = periods.Select(p => p.AgreementId).Distinct().ToList();
        var agreements = await _db.GetTable<VacationAgreement>()
            .Where(a => agreementIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Title, ct);

        var periodIds = periods.Select(p => p.Id).ToList();
        var ledgerHoursByPeriod = await _db.GetTable<HolidayLedgerEntry>()
            .Where(l => periodIds.Contains(l.HolidayPeriodId))
            .GroupBy(l => l.HolidayPeriodId)
            .Select(g => new { PeriodId = g.Key, TotalHours = g.Sum(l => l.Hours) })
            .ToDictionaryAsync(x => x.PeriodId, x => x.TotalHours, ct);

        var periodBalances = new List<HolidayPeriodBalanceDto>();

        foreach (var p in periods)
        {
            agreements.TryGetValue(p.AgreementId, out var title);
            ledgerHoursByPeriod.TryGetValue(p.Id, out var hours);

            periodBalances.Add(new HolidayPeriodBalanceDto(

                PeriodId: p.Id,
                AgreementTitle: title ?? "Unknown Agreement",
                EarningStart: p.EarningStart,
                EarningEnd: p.EarningEnd,
                UsageStart: p.UsageStart,
                UsageEnd: p.UsageEnd,
                TotalAccruedHours: hours
            ));
        }

        return Ok(new HolidayBalanceResponseDto
        (
            UserId: targetUserId,
            Periods: periodBalances
        ));
    }
}