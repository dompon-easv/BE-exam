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
public class ContractsController(IContractService contractService) : ControllerBase
{
    [HttpGet(nameof(GetContracts))]
    //Authorize here would be redundant - we have one ot top of the class already
    public async Task<ActionResult<List<ContractResponseDto>>> GetContracts([FromQuery] Guid? userId)
    {
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var callerId))
            return Unauthorized();

        var isManager = User.IsInRole(nameof(Role.SystemOwner)) || User.IsInRole(nameof(Role.Accountant));
        var targetUserId = userId ?? callerId;

        if (targetUserId != callerId && !isManager)
            return Forbid();

        var contracts = await contractService.GetContractsAsync(targetUserId);
        return Ok(contracts);
    }

    [HttpPost(nameof(CreateContract))]
    [Authorize(Roles = $"{nameof(Role.Accountant)}, {nameof(Role.SystemOwner)}")]
    public async Task<ContractResponseDto> CreateContract(
        [FromBody] CreateContractDto dto)
    {
        return await contractService.CreateContractAsync(dto);
    }

    [HttpPut(nameof(UpdateContract))]
    [Authorize(Roles = $"{nameof(Role.Accountant)}, {nameof(Role.SystemOwner)}")]
    public async Task<ContractResponseDto> UpdateContract(
        Guid id,
        [FromBody] UpdateContractDto dto)
    {
        return await contractService.UpdateContractAsync(id, dto);
    }

    [HttpDelete(nameof(DeleteContract))]
    [Authorize(Roles = $"{nameof(Role.Accountant)}, {nameof(Role.SystemOwner)}")]
    public async Task<bool> DeleteContract(Guid id)
    {
        return await contractService.DeleteContractAsync(id);
    }
}
