using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Dashboard;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IUserService _userService;

    public IndexModel(IUserService userService) => _userService = userService;

    public DashboardViewModel Dashboard { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await _userService.ExpireOverdueAccountsAsync();
        Dashboard = await _userService.GetDashboardCountsAsync();
    }
}