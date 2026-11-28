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
    [Authorize]
    public async Task<List<ContractResponseDto>> GetContracts(Guid userId)
    {
        return await contractService.GetContractsAsync(userId);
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