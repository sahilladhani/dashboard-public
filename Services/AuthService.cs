using System.Security.Claims;
using LTGDashboard.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;

namespace LTGDashboard.Services;

public interface IAuthService
{
    Task<LoginResult> ValidateCredentialsAsync(string username, string password);
    Task SignInAsync(string username, bool isPersistent, string role,
        int? salespersonId, string displayName);
    Task SignOutAsync();

    int? GetCurrentSalespersonId();
    string? GetCurrentRole();
    string? GetCurrentDisplayName();
}

public class AuthService : IAuthService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuthService> _logger;
    private readonly string _mainConnectionString;

    public AuthService(
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuthService> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _mainConnectionString = configuration.GetConnectionString("MainDb")
            ?? throw new InvalidOperationException("MainDb connection string not configured");
    }

    public async Task<LoginResult> ValidateCredentialsAsync(string username, string password)
    {
        // Login is DB-only now. The old AdminCredentials config fallback is gone,
        // so "admin / admin123" from user-secrets no longer works.
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT salesperson_id_pk, salesperson_name, password_hash, role, is_active
                FROM [um_v2.1].[dbo].[tbl_um_salesperson]
                WHERE login_username = @User";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var isActive = reader["is_active"] != DBNull.Value
                    && Convert.ToBoolean(reader["is_active"]);
                if (!isActive)
                {
                    _logger.LogWarning("Inactive login attempted: {Username}", username);
                    return new LoginResult(false, "", null, "");
                }

                var hash = reader["password_hash"]?.ToString() ?? "";
                if (!string.IsNullOrEmpty(hash) && hash.StartsWith("$2") &&
                    BCrypt.Net.BCrypt.Verify(password, hash))
                {
                    var role = reader["role"]?.ToString() ?? "Salesperson";
                    var pk = Convert.ToInt32(reader["salesperson_id_pk"]);

                    // Admin is never scoped to a salesperson id, even though the row has one.
                    int? scopeId = string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
                        ? null
                        : pk;

                    _logger.LogInformation("Login successful: {Username} ({Role})", username, role);
                    return new LoginResult(
                        true,
                        role,
                        scopeId,
                        reader["salesperson_name"]?.ToString() ?? username);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating credentials for {Username}", username);
        }

        _logger.LogWarning("Login failed for user: {Username}", username);
        return new LoginResult(false, "", null, "");
    }

    public async Task SignInAsync(string username, bool isPersistent, string role,
        int? salespersonId, string displayName)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, username),
            new(ClaimTypes.Role, role),
            new("DisplayName", displayName),
            new("LoginTime", DateTime.UtcNow.ToString("O"))
        };

        // Only salespersons get a SalespersonId claim; admin is unscoped
        if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
            && salespersonId.HasValue)
        {
            claims.Add(new Claim("SalespersonId", salespersonId.Value.ToString()));
        }

        var claimsIdentity = new ClaimsIdentity(claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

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
            await httpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    public int? GetCurrentSalespersonId()
    {
        var http = _httpContextAccessor.HttpContext;
        if (http == null) return null;

        // Admin always sees everything — never filter by a salesperson id
        if (http.User.IsInRole("Admin")) return null;

        var value = http.User.FindFirst("SalespersonId")?.Value;
        return int.TryParse(value, out var id) ? id : null;
    }

    public string? GetCurrentRole() =>
        _httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Role)?.Value;

    public string? GetCurrentDisplayName() =>
        _httpContextAccessor.HttpContext?.User.FindFirst("DisplayName")?.Value;
}