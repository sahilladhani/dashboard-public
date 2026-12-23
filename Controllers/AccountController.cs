using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AccountController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAuthService authService, ILogger<AccountController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    // POST: /api/account/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        if (!await _authService.ValidateCredentialsAsync(model.Username, model.Password))
            return Unauthorized(new { message = "Invalid username or password." });

        await _authService.SignInAsync(model.Username, model.RememberMe);
        _logger.LogInformation("User {Username} logged in successfully", model.Username);

        return Ok(new { message = "Login successful", username = model.Username });
    }

    // POST: /api/account/logout
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _authService.SignOutAsync();
        return Ok(new { message = "Logged out" });
    }
}