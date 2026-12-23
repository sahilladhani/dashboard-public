using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly IUserService _userService;

    public DashboardController(IUserService userService)
    {
        _userService = userService;
    }

    public async Task<IActionResult> Index()
    {
        // Auto-expire overdue accounts
        await _userService.ExpireOverdueAccountsAsync();

        var model = await _userService.GetDashboardCountsAsync();
        return View(model);
    }
}