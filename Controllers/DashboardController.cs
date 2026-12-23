using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IUserService _userService;

    public DashboardController(IUserService userService)
    {
        _userService = userService;
    }

    // GET: /api/dashboard
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var counts = await _userService.GetDashboardCountsAsync();
        return Ok(counts);
    }
}