using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize(Roles = "Admin")]
public class EditModel : PageModel
{
    private readonly IUserService _userService;
    private readonly ILogger<EditModel> _logger;

    public EditModel(IUserService userService, ILogger<EditModel> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    [BindProperty]
    public User Input { get; set; } = new();

    public SelectList Salespersons { get; set; } = default!;

    private async Task LoadDropdownAsync(object? selected = null)
    {
        var list = await _userService.GetSalespersonsAsync();
        Salespersons = new SelectList(list, "Id", "Name", selected);
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (id <= 0)
        {
            TempData["Error"] = "Invalid user.";
            return RedirectToPage("/Users/Index");
        }

        // Admin-only page: do NOT scope by salesperson.
        var user = await _userService.GetUserByIdAsync(id, null);
        if (user == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToPage("/Users/Index");
        }

        Input = user;
        await LoadDropdownAsync(Input.SalespersonId);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadDropdownAsync(Input.SalespersonId);
            return Page();
        }

        var existing = await _userService.GetUserByIdAsync(Input.UserId, null);
        if (existing == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToPage("/Users/Index");
        }

        if (Input.SalespersonId.HasValue)
        {
            var list = await _userService.GetSalespersonsAsync();
            var selected = list.FirstOrDefault(s => s.Id == Input.SalespersonId.Value);
            if (selected == null)
            {
                ModelState.AddModelError("Input.SalespersonId",
                    "Selected salesperson is not available.");
                await LoadDropdownAsync(Input.SalespersonId);
                return Page();
            }

            Input.SalespersonName = selected.Name;
        }
        else
        {
            Input.SalespersonName = null;
        }

        var success = await _userService.UpdateUserAsync(Input);
        if (!success)
        {
            _logger.LogWarning("Failed to update user {UserId}", Input.UserId);
            ModelState.AddModelError(string.Empty, "Failed to update user.");
            await LoadDropdownAsync(Input.SalespersonId);
            return Page();
        }

        TempData["Success"] = "User updated successfully.";
        return RedirectToPage("/Users/Index");
    }
}