using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize]
public class EditModel : PageModel
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;

    public EditModel(IUserService userService, IAuthService authService)
    {
        _userService = userService;
        _authService = authService;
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
        var salespersonId = _authService.GetCurrentSalespersonId();
        var user = await _userService.GetUserByIdAsync(id, salespersonId);
        if (user == null) return NotFound();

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

        // Resolve salesperson name from the selected id
        if (Input.SalespersonId.HasValue)
        {
            var list = await _userService.GetSalespersonsAsync();
            var selected = list.FirstOrDefault(s => s.Id == Input.SalespersonId.Value);
            if (selected != null)
                Input.SalespersonName = selected.Name;
        }
        else
        {
            Input.SalespersonName = null;
        }

        var success = await _userService.UpdateUserAsync(Input);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, "Failed to update user.");
            await LoadDropdownAsync(Input.SalespersonId);
            return Page();
        }

        TempData["Success"] = "User updated successfully.";
        return RedirectToPage("/Users/Index");
    }
}