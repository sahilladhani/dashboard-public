using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[Authorize]
public class UsersController : Controller
{
    private readonly IUserService _userService;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IUserService userService, ILogger<UsersController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(string mode = "Current", string? search = null, int page = 1)
    {
        var (users, totalCount) = await _userService.GetUsersAsync(mode, search, page, 25);

        var model = new UserListViewModel
        {
            Users = users,
            Mode = mode,
            SearchTerm = search ?? "",
            TotalCount = totalCount,
            PageNumber = page
        };

        ViewBag.Mode = mode;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        ViewBag.PasswordResetHistory = await _userService.GetPasswordResetHistoryAsync(id);
        ViewBag.LoginHistory = await _userService.GetLoginHistoryAsync(id);
        ViewBag.Modules = await _userService.GetModulesAsync();

        return View(user);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(User model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var success = await _userService.UpdateUserAsync(model);
        if (success)
        {
            TempData["Success"] = "User updated successfully.";
            return RedirectToAction("Index");
        }

        ModelState.AddModelError(string.Empty, "Failed to update user.");
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Activate(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        var modules = await _userService.GetModulesAsync();

        var model = new ActivateUserViewModel
        {
            UserId = user.UserId,
            UserName = user.FirstName,
            Features = modules.ToDictionary(
                m => m.PrivilegeColumn,
                m => GetFeatureValue(user, m.PrivilegeColumn)
            )
        };

        ViewBag.Modules = modules;
        return View(model);
    }

    private static bool GetFeatureValue(User user, string column) => column switch
    {
        "read_incometax" => user.ReadIncomeTax,
        "read_wht" => user.ReadWht,
        "read_stax" => user.ReadStax,
        "read_sst" => user.ReadSst,
        "read_fed" => user.ReadFed,
        "read_customs" => user.ReadCustoms,
        "read_company" => user.ReadCompany,
        "read_intellectual" => user.ReadIntellectual,
        "read_itr" => user.ReadItr,
        _ => false
    };

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(ActivateUserViewModel model)
    {
        var success = await _userService.ActivateUserAsync(
            model.UserId,
            model.DurationMonths,
            model.IsDemo,
            model.Features,
            model.FinalAmount,
            model.PaidAmount);

        if (success)
        {
            TempData["Success"] = "User activated successfully.";
            return RedirectToAction("Index");
        }

        TempData["Error"] = "Failed to activate user.";
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        var newStatus = !user.UserStatus;
        var success = await _userService.UpdateUserStatusAsync(id, newStatus);

        if (success)
        {
            TempData["Success"] = newStatus ? "User enabled." : "User disabled.";
        }
        else
        {
            TempData["Error"] = "Failed to update user status.";
        }

        return RedirectToAction("Index", new { mode = Request.Query["mode"].ToString() });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _userService.DeleteUserAsync(id);

        if (success)
        {
            TempData["Success"] = "User deleted successfully.";
        }
        else
        {
            TempData["Error"] = "Failed to delete user.";
        }

        return RedirectToAction("Index", new { mode = "Expired" });
    }

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        ViewBag.PasswordResetHistory = await _userService.GetPasswordResetHistoryAsync(id);
        ViewBag.LoginHistory = await _userService.GetLoginHistoryAsync(id);
        ViewBag.User = user;

        return View();
    }
}