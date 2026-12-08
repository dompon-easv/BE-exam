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
public class HolidayController(IHolidayBalanceService balanceService, IHolidayRequestService requestService) : ControllerBase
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

    [HttpPost("requests")]
    public async Task<ActionResult<HolidayRequestResponseDto>> CreateRequest(
        [FromBody] CreateHolidayRequestDto dto,
        CancellationToken ct)
    {
        //always identify the employee from JWT claims ,never trust a userId from the request body
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();
        
        var created = await requestService.CreateRequestAsync(callerId, dto, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

}