using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.PendingUsers;

[Authorize]
public class TransferModel : PageModel
{
    private readonly IUserService _userService;

    public TransferModel(IUserService userService) => _userService = userService;

    public PendingUser User { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await _userService.GetPendingUserByIdAsync(id);
        if (user == null) return NotFound();
        User = user;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, decimal paidAmount)
    {
        var pendingUser = await _userService.GetPendingUserByIdAsync(id);
        if (pendingUser == null) return NotFound();

        if (string.IsNullOrWhiteSpace(pendingUser.Username) || pendingUser.Username.Contains(' '))
        {
            TempData["Error"] = "Invalid username. Please correct the username before proceeding.";
            return RedirectToPage("/PendingUsers/Index");
        }

        var isDemo = pendingUser.Duration == 7;
        var success = await _userService.TransferPendingUserAsync(id, paidAmount, isDemo);

        TempData[success ? "Success" : "Error"] = success
            ? $"User '{pendingUser.CustomerName}' transferred successfully!"
            : "Failed to transfer user.";

        return RedirectToPage("/PendingUsers/Index");
    }
}