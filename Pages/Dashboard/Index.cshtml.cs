using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Dashboard;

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

    public DashboardViewModel Dashboard { get; private set; } = new();
    public List<User> ExpiringSoon { get; private set; } = new();
    public List<OnlineUser> OnlineUsers { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await _userService.ExpireOverdueAccountsAsync();
        var salespersonId = _authService.GetCurrentSalespersonId();
        Dashboard = await _userService.GetDashboardCountsAsync(salespersonId);
        ExpiringSoon = await _userService.GetExpiringSoonAsync(salespersonId, 7);
        OnlineUsers = await _userService.GetOnlineUsersAsync(salespersonId);
    }
}