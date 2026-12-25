using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;

    public IndexModel(IUserService userService, IAuthService authService)
    {
        _userService = userService;
        _authService = authService;
    }

    public UserListViewModel UserList { get; private set; } = new();
    public string Mode { get; private set; } = "Current";
    public int ExpiringSoonCount { get; private set; }

    public async Task OnGetAsync(string mode = "Current", string? search = null, int pageNumber = 1)
    {
        if (pageNumber < 1) pageNumber = 1;

        Mode = mode;
        var salespersonId = _authService.GetCurrentSalespersonId();
        const int pageSize = 25;

        var (users, totalCount) = await _userService.GetUsersAsync(
            mode, search, pageNumber, pageSize, salespersonId);

        UserList = new UserListViewModel
        {
            Users = users,
            Mode = mode,
            SearchTerm = search ?? "",
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        ExpiringSoonCount = await _userService.GetExpiringSoonCountAsync(salespersonId, 7);
    }

    public async Task<IActionResult> OnPostToggleStatusAsync(int id, string? mode)
    {
        if (!User.IsInRole("Admin")) return Forbid();

        var user = await _userService.GetUserByIdAsync(id);
        if (user == null) return NotFound();

        var newStatus = !user.UserStatus;
        var success = await _userService.UpdateUserStatusAsync(id, newStatus);

        TempData[success ? "Success" : "Error"] = success
            ? (newStatus ? "User enabled." : "User disabled.")
            : "Failed to update user status.";

        return RedirectToPage(new { mode = mode ?? "Current" });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!User.IsInRole("Admin")) return Forbid();

        var success = await _userService.DeleteUserAsync(id);

        TempData[success ? "Success" : "Error"] = success
            ? "User deleted successfully."
            : "Failed to delete user.";

        return RedirectToPage(new { mode = "Expired" });
    }
}