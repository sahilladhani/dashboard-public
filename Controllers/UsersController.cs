using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IUserService userService, ILogger<UsersController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    // GET: /api/users?mode=Current&search=&page=1
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] string mode = "Current",
        [FromQuery] string? search = null,
        [FromQuery] int page = 1)
    {
        var (users, totalCount) = await _userService.GetUsersAsync(mode, search, page, 25);

        var model = new UserListViewModel
        {
            Users = users,
            Mode = mode,
            SearchTerm = search ?? string.Empty,
            TotalCount = totalCount,
            PageNumber = page
        };

        return Ok(model);
    }

    // GET: /api/users/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "User not found." });

        var passwordResetHistory = await _userService.GetPasswordResetHistoryAsync(id);
        var loginHistory = await _userService.GetLoginHistoryAsync(id);
        var modules = await _userService.GetModulesAsync();

        return Ok(new
        {
            user,
            passwordResetHistory,
            loginHistory,
            modules
        });
    }

    // GET: /api/users/{id}/edit
    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "User not found." });

        return Ok(user);
    }

    // PUT: /api/users/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Edit(int id, [FromBody] User model)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        model.UserId = id;

        var success = await _userService.UpdateUserAsync(model);
        if (!success)
            return BadRequest(new { message = "Failed to update user." });

        return Ok(new { message = "User updated successfully." });
    }

    // GET: /api/users/{id}/activate
    [HttpGet("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "User not found." });

        var modules = await _userService.GetModulesAsync();

        var model = new ActivateUserViewModel
        {
            UserId = user.UserId,
            UserName = user.FirstName,
            Features = modules.ToDictionary(
                m => m.PrivilegeColumn,
                m => GetFeatureValue(user, m.PrivilegeColumn))
        };

        return Ok(new { model, modules });
    }

    // POST: /api/users/{id}/activate
    [HttpPost("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id, [FromBody] ActivateUserViewModel model)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        model.UserId = id;

        var success = await _userService.ActivateUserAsync(
            model.UserId,
            model.DurationMonths,
            model.IsDemo,
            model.Features,
            model.FinalAmount,
            model.PaidAmount);

        if (!success)
            return BadRequest(new { message = "Failed to activate user." });

        _logger.LogInformation("User {UserId} activated", id);
        return Ok(new { message = "User activated successfully." });
    }

    // POST: /api/users/{id}/toggle-status
    [HttpPost("{id:int}/toggle-status")]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "User not found." });

        var newStatus = !user.UserStatus;
        var success = await _userService.UpdateUserStatusAsync(id, newStatus);

        if (!success)
            return BadRequest(new { message = "Failed to update user status." });

        return Ok(new
        {
            message = newStatus ? "User enabled." : "User disabled.",
            userStatus = newStatus
        });
    }

    // DELETE: /api/users/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _userService.DeleteUserAsync(id);
        if (!success)
            return BadRequest(new { message = "Failed to delete user." });

        return Ok(new { message = "User deleted successfully." });
    }

    // GET: /api/users/{id}/history
    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound(new { message = "User not found." });

        var passwordResetHistory = await _userService.GetPasswordResetHistoryAsync(id);
        var loginHistory = await _userService.GetLoginHistoryAsync(id);

        return Ok(new
        {
            user,
            passwordResetHistory,
            loginHistory
        });
    }

    private static bool GetFeatureValue(User user, string column) => column switch
    {
        "read_incometax" => user.ReadIncomeTax,
        "read_wht" => user.ReadWht,
        "read_stax" => user.ReadStax,
        "read_sst" => user.ReadSst,
        "read_fed" => user.ReadFed,
        "read_customs" => user.ReadCustoms,
        "read_company" => user.ReadCompany,
        "read_intellectual" => user.ReadIntellectual,
        "read_itr" => user.ReadItr,
        _ => false
    };
}