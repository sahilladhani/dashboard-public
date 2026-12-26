using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize]
public class DetailsModel : PageModel
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;

    public DetailsModel(IUserService userService, IAuthService authService)
    {
        _userService = userService;
        _authService = authService;
    }

    public User User { get; private set; } = new();
    public List<PasswordResetLog> PasswordHistory { get; private set; } = new();
    public List<LoginHistory> LoginHistory { get; private set; } = new();
    public List<PrintLog> PrintLogs { get; private set; } = new();
    public List<ModuleInfo> Modules { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var salespersonId = _authService.GetCurrentSalespersonId();
        var user = await _userService.GetUserByIdAsync(id, salespersonId);

        if (user == null)
            return NotFound();

        User = user;
        PasswordHistory = await _userService.GetPasswordResetHistoryAsync(id);
        LoginHistory = await _userService.GetLoginHistoryAsync(id);
        PrintLogs = await _userService.GetPrintLogAsync(id);
        Modules = await _userService.GetModulesAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostUpdateAccountTypeAsync(int id, string accountType)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var allowed = new[] { "Paid", "Complimentary", "Company" };

        var normalized = allowed.FirstOrDefault(x =>
            string.Equals(x, accountType, StringComparison.OrdinalIgnoreCase));

        if (normalized == null)
        {
            TempData["Error"] = "Invalid account type.";
            return RedirectToPage(new { id });
        }

        var ok = await _userService.UpdateUserAccountTypeAsync(id, normalized);

        TempData[ok ? "Success" : "Error"] = ok
            ? "Account type updated."
            : "Failed to update account type.";

        return RedirectToPage(new { id });
    }
}