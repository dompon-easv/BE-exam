using System.ComponentModel.DataAnnotations;
using infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service;
using service.DTOs;

namespace api.controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserController(UserService service) : ControllerBase
{
    [HttpGet] 
    [Authorize(Roles = $"{nameof(Role.Accountant)},{nameof(Role.SystemOwner)}")]
    [ProducesResponseType(typeof(List<UserResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<UserResponseDto>>> GetUsers()
    {
        var users = await service.GetUsersAsync();
        return Ok(users);
    }
    
    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{nameof(Role.Accountant)},{nameof(Role.SystemOwner)}")]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponseDto>> GetUserById(Guid id)
    {
        var user = await service.GetUserByIdAsync(id);
        return Ok(user);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = nameof(Role.SystemOwner))]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponseDto>> UpdateUser(Guid id, [FromBody] UpdateUserRequestDto dto)
    {
        var updatedUser = await service.UpdateUserAsync(id, dto);
        return Ok(updatedUser);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = nameof(Role.SystemOwner))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateUser(Guid id)
    {
        await service.DeactivateUserAsync(id);
        return NoContent();
    }
    

    [HttpPost]         
    [Authorize(Roles = nameof(Role.SystemOwner))]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)] public async Task<ActionResult<UserResponseDto>> CreateUser([FromBody] CreateUserRequestDto dto)
    {
        //wrapped in try catch because we dont have a front end helper
        try
        {
            var createdUser = await service.CreateUserAsync(dto);
            return StatusCode(StatusCodes.Status201Created, createdUser);
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/reset-password")]
    [Authorize(Roles = nameof(Role.SystemOwner))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetPasswordRequestDto dto)
    {
        //SystemOwner issues a temporary password and forces MustChangePassword 
        await service.ResetPasswordAsync(id, dto);
        return NoContent();
    }

}