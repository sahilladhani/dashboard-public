using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.PendingUsers;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;

    public IndexModel(IUserService userService) => _userService = userService;

    public List<PendingUser> Users { get; private set; } = new();
    public string? SearchTerm { get; private set; }

    public async Task OnGetAsync(string? search = null)
    {
        SearchTerm = search;
        Users = await _userService.GetPendingUsersAsync(search);
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var success = await _userService.DeletePendingUserAsync(id);
        TempData[success ? "Success" : "Error"] = success
            ? "Pending user deleted successfully."
            : "Failed to delete pending user.";
        return RedirectToPage();
    }
}