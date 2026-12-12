using infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service.DTOs;
using service.interfaces;

namespace api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = nameof(Role.Accountant))] // only accountant is allowed to transfer days
public class HolidayTransferController(IHolidayTransferService transferService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<HolidayTransferResponseDto>> TransferDays(
        [FromBody] TransferHolidayDaysDto dto,
        CancellationToken ct)
    {
        var result = await transferService.TransferHolidayDaysAsync(dto, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}