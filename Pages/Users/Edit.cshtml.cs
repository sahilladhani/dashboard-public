using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize]
public class EditModel : PageModel
{
    private readonly IUserService _userService;

    public EditModel(IUserService userService) => _userService = userService;

    [BindProperty]
    public User Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null) return NotFound();
        Input = user;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var success = await _userService.UpdateUserAsync(Input);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, "Failed to update user.");
            return Page();
        }

        TempData["Success"] = "User updated successfully.";
        return RedirectToPage("/Users/Index");
    }
}