using System.Security.Claims;
using infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service;
using service.DTOs;

namespace api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class HolidayController(IHolidayBalanceService balanceService) : ControllerBase
{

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

        var balance = await balanceService.GetBalanceAsync(targetUserId, ct);
        return Ok(balance);


    }

}