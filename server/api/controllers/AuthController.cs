using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using service;
using service.DTOs;

namespace api.controllers;
[Authorize] // authorize on top of the class to match the other conttoller structure
[ApiController]
[Route("api/[controller]")]
public class AuthController(AuthService authService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]   
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto dto)
    {
        //wrapped in try catch because we dont have a front end helper
        try 
        {
            var result = await authService.LoginAsync(dto);
            return Ok(result);

        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }
    
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto dto)
    {
        //always read called if from the verified JWT claim so users can only change their own password
        var rawClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawClaim, out var calledId))
            return Unauthorized();

        await authService.ChangePasswordAsync(calledId, dto);
        return NoContent();
    }
}