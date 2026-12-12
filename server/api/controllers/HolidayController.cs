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
        [FromQuery] DateOnly? asOfDate,
        CancellationToken ct)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();

        var isManager = User.IsInRole(nameof(Role.SystemOwner)) || User.IsInRole(nameof(Role.Accountant));

        var targetUserId = userId ?? callerId;

        // employees can ONLY view their own balance
        if (targetUserId != callerId && !isManager)
            return Forbid();

        var balance = await balanceService.GetBalanceAsync(targetUserId, asOfDate, ct);
        return Ok(balance);
        
    }
    [Authorize(Roles = nameof(Role.Employee))]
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
    
    [HttpPatch("requests/{id:guid}/approve")]
    [Authorize(Roles = nameof(Role.Accountant))]
    public async Task<ActionResult<HolidayRequestResponseDto>> ApproveRequest(
        Guid id,
        CancellationToken ct)

    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var reviewerId))
            return Unauthorized();
        
        var updated = await requestService.ReviewRequestAsync(id,reviewerId,approve: true, ct);
        return Ok(updated);
    }

    [HttpPatch("requests/{id:guid}/reject")]
    [Authorize(Roles = nameof(Role.Accountant))]
    public async Task<ActionResult<HolidayRequestResponseDto>> RejectRequest(
        Guid id,
        CancellationToken ct)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var reviewerId))
            return Unauthorized();

        var updated = await requestService.ReviewRequestAsync(id, reviewerId, approve: false, ct);
        return Ok(updated);
    }

    [Authorize(Roles = nameof(Role.Employee))]
    [HttpPatch("requests/{id:guid}/cancel")]
    public async Task<ActionResult<HolidayRequestResponseDto>> CancelRequest(
        Guid id,
        CancellationToken ct)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();
        
        var updated = await requestService.RequestCancellationAsync(id, callerId, ct);
        return Ok(updated);
    }
    
    [HttpGet("requests")]
    public async Task<ActionResult<List<HolidayRequestResponseDto>>> GetRequests(
        [FromQuery] Guid? userId,
        CancellationToken ct)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();

        var isManager = User.IsInRole(nameof(Role.SystemOwner)) || User.IsInRole(nameof(Role.Accountant));

        if (!isManager && userId.HasValue && userId.Value != callerId)
            return Forbid();

        var targetUserId = isManager ? userId : callerId;
        var requests = await requestService.GetRequestsAsync(targetUserId, ct);
        return Ok(requests);
    }

    [HttpGet("calendar")]
    public async Task<ActionResult<List<TeamCalendarEntryDto>>> GetTeamCalendar(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken ct)
    {
        var entries = await requestService.GetTeamCalendarAsync(from, to, ct);
        return Ok(entries);
    }

}
