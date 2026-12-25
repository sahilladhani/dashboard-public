using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Salespersons;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;
    private readonly ILogger<IndexModel> _logger;

    public IndexModel(IUserService userService, ILogger<IndexModel> logger)
    {
        _userService = userService;
        _logger = logger;
    }
    public async Task<IActionResult> OnPostCreateAsync(string name, string username, string password)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            password.Length < 6)
        {
            TempData["Error"] = "Name, username, and a password of at least 6 characters are required.";
            return RedirectToPage();
        }

        var ok = await _userService.CreateSalespersonAsync(name, username, password);
        TempData[ok ? "Success" : "Error"] = ok
            ? $"Salesperson '{name}' created."
            : "Failed to create salesperson. The username may already exist.";

        return RedirectToPage();
    }
    public List<Salesperson> Salespersons { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Salespersons = await _userService.GetAllSalespersonsAsync();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(int id, string? newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            TempData["Error"] = "Password must be at least 6 characters.";
            return RedirectToPage();
        }

        var ok = await _userService.UpdateSalespersonPasswordAsync(id, newPassword);
        TempData[ok ? "Success" : "Error"] = ok
            ? "Salesperson password changed."
            : "Failed to change password.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleStatusAsync(int id, bool active)
    {
        var ok = await _userService.UpdateSalespersonStatusAsync(id, active);
        TempData[ok ? "Success" : "Error"] = ok
            ? (active ? "Salesperson enabled." : "Salesperson disabled.")
            : "Failed to update status.";
        return RedirectToPage();
    }
}