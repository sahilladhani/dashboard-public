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
    private readonly IClientInfoService _clientInfo;
    private readonly IReportService _reportService;

    public IndexModel(
        IUserService userService,
        IAuthService authService,
        IClientInfoService clientInfo,
        IReportService reportService)
    {
        _userService = userService;
        _authService = authService;
        _clientInfo = clientInfo;
        _reportService = reportService;
    }

    public DashboardViewModel Dashboard { get; private set; } = new();
    public List<User> ExpiringSoon { get; private set; } = new();
    public List<OnlineUser> OnlineUsers { get; private set; } = new();

    public int PendingReportsCount { get; private set; }
    public List<ProblemReport> PendingReports { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await _userService.ExpireOverdueAccountsAsync();

        var salespersonId = _authService.GetCurrentSalespersonId();

        Dashboard = await _userService.GetDashboardCountsAsync(salespersonId);
        ExpiringSoon = await _userService.GetExpiringSoonAsync(salespersonId, 7);

        OnlineUsers = await _userService.GetOnlineUsersAsync(salespersonId);
        await _clientInfo.EnrichOnlineUsersAsync(OnlineUsers);

        if (User.IsInRole("Admin"))
        {
            PendingReportsCount = await _reportService.GetPendingReportCountAsync();
            PendingReports = await _reportService.GetPendingReportsAsync(5);
        }
    }
}