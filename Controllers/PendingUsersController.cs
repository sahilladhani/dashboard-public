using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PendingUsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly ILogger<PendingUsersController> _logger;

    public PendingUsersController(IUserService userService, ILogger<PendingUsersController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    // GET: /api/pendingusers?search=
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? search = null)
    {
        var users = await _userService.GetPendingUsersAsync(search);
        return Ok(users);
    }

    // GET: /api/pendingusers/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var user = await _userService.GetPendingUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "Pending user not found." });

        return Ok(user);
    }

    // POST: /api/pendingusers/{id}/transfer
    [HttpPost("{id:int}/transfer")]
    public async Task<IActionResult> Transfer(int id, [FromBody] PendingTransferRequest request)
    {
        var pendingUser = await _userService.GetPendingUserByIdAsync(id);
        if (pendingUser == null)
            return NotFound(new { message = "Pending user not found." });

        // Same username validation as the MVC version
        if (string.IsNullOrWhiteSpace(pendingUser.Username) ||
            pendingUser.Username.Contains(' '))
        {
            return BadRequest(new
            {
                message = "Invalid username. Please correct the username before proceeding."
            });
        }

        var isDemo = pendingUser.Duration == 7;
        var success = await _userService.TransferPendingUserAsync(id, request.PaidAmount, isDemo);

        if (!success)
            return BadRequest(new { message = "Failed to transfer user." });

        _logger.LogInformation("Pending user {Id} transferred", id);

        return Ok(new
        {
            message = $"User '{pendingUser.CustomerName}' transferred successfully!",
            paidAmount = request.PaidAmount,
            isDemo
        });
    }

    // DELETE: /api/pendingusers/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _userService.DeletePendingUserAsync(id);
        if (!success)
            return BadRequest(new { message = "Failed to delete pending user." });

        return Ok(new { message = "Pending user deleted successfully." });
    }
}

// Request body for POST /api/pendingusers/{id}/transfer
public class PendingTransferRequest
{
    public decimal PaidAmount { get; set; }
}