using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.PendingUsers;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;

    public IndexModel(IUserService userService) => _userService = userService;

    public List<PendingUser> Users { get; private set; } = new();
    public string? SearchTerm { get; private set; }
    public int PageNumber { get; private set; } = 1;
    public int TotalCount { get; private set; }
    public int PageSize { get; private set; } = 25;
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

    public async Task OnGetAsync(string? search = null, int pageNumber = 1)
    {
        if (pageNumber < 1) pageNumber = 1;

        SearchTerm = search;
        PageNumber = pageNumber;

        var (users, totalCount) = await _userService.GetPendingUsersAsync(search, pageNumber, PageSize);
        Users = users;
        TotalCount = totalCount;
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