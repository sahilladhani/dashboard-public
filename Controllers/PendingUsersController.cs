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

    public PendingUsersController(IUserService userService)
    {
        _userService = userService;
    }

    // GET: /api/pendingusers?search=...
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? search = null)
    {
        var pending = await _userService.GetPendingUsersAsync(search);
        return Ok(pending);
    }

    // POST: /api/pendingusers/transfer
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer([FromBody] PendingUserTransferViewModel model)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        // Method signature is TransferPendingUserAsync(int, decimal, bool)
        // Adjust the property names to match your PendingUserTransferViewModel
        var result = await _userService.TransferPendingUserAsync(
            model.PendingUserId,   // or model.Id — whatever the int is called
            model.PaidAmount,      // decimal
            model.SomeBool         // the bool — check the view model
        );

        if (result == null)
            return BadRequest(new { message = "Transfer failed" });

        return Ok(result);
    }

    // DELETE: /api/pendingusers/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var ok = await _userService.DeletePendingUserAsync(id);
        if (!ok)
            return NotFound(new { message = "Pending user not found" });

        return Ok(new { message = "Deleted" });
    }
}