using LTGDashboard.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

namespace LTGDashboard.Services;

public interface IAuthService
{
    Task<bool> ValidateCredentialsAsync(string username, string password);
    Task SignInAsync(string username, bool isPersistent);
    Task SignOutAsync();
}

public class AuthService : IAuthService
{
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuthService> logger)
    {
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public Task<bool> ValidateCredentialsAsync(string username, string password)
    {
        try
        {
            // ⚠️ PLAIN-TEXT AUTH — FOR TESTING ONLY
            // TODO: Switch to BCrypt.Net.BCrypt.Verify() before production
            var adminUsername = _configuration["AdminCredentials:Username"];
            var adminPassword = _configuration["AdminCredentials:Password"];

            if (string.IsNullOrEmpty(adminUsername) || string.IsNullOrEmpty(adminPassword))
            {
                _logger.LogError("Admin credentials not configured. " +
                    "Set AdminCredentials:Username and AdminCredentials:Password in appsettings.json");
                return Task.FromResult(false);
            }

            var isUsernameValid = string.Equals(username, adminUsername, StringComparison.OrdinalIgnoreCase);
            var isPasswordValid = password == adminPassword;

            if (isUsernameValid && isPasswordValid)
            {
                _logger.LogInformation("Login successful for user: {Username}", username);
                return Task.FromResult(true);
            }

            _logger.LogWarning("Login failed for user: {Username}", username);
            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating credentials");
            return Task.FromResult(false);
        }
    }

    public async Task SignInAsync(string username, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, username),
            new(ClaimTypes.Role, "Admin"),
            new("LoginTime", DateTime.UtcNow.ToString("O"))
        };

        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = isPersistent,
            ExpiresUtc = isPersistent ? DateTimeOffset.UtcNow.AddDays(30) : null
        };

        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext != null)
        {
            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);
        }
    }

    public async Task SignOutAsync()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext != null)
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}