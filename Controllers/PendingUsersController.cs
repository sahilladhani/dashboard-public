using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[Authorize]
public class PendingUsersController : Controller
{
    private readonly IUserService _userService;
    private readonly ILogger<PendingUsersController> _logger;

    public PendingUsersController(IUserService userService, ILogger<PendingUsersController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(string? search = null)
    {
        var users = await _userService.GetPendingUsersAsync(search);
        ViewBag.SearchTerm = search;
        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> Transfer(int id)
    {
        var user = await _userService.GetPendingUserByIdAsync(id);
        if (user == null)
            return NotFound();

        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer(int id, decimal paidAmount)
    {
        var pendingUser = await _userService.GetPendingUserByIdAsync(id);
        if (pendingUser == null)
            return NotFound();

        // Validate username
        if (string.IsNullOrWhiteSpace(pendingUser.Username) || pendingUser.Username.Contains(' '))
        {
            TempData["Error"] = "Invalid username. Please correct the username before proceeding.";
            return RedirectToAction("Index");
        }

        var isDemo = pendingUser.Duration == 7;
        var success = await _userService.TransferPendingUserAsync(id, paidAmount, isDemo);

        if (success)
        {
            TempData["Success"] = $"User '{pendingUser.CustomerName}' transferred successfully!";
            return RedirectToAction("Index");
        }

        TempData["Error"] = "Failed to transfer user.";
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _userService.DeletePendingUserAsync(id);

        if (success)
        {
            TempData["Success"] = "Pending user deleted successfully.";
        }
        else
        {
            TempData["Error"] = "Failed to delete pending user.";
        }

        return RedirectToAction("Index");
    }
}