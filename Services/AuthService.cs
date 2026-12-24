using System.Security.Claims;
using LTGDashboard.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LTGDashboard.Services;

public interface IAuthService
{
    Task<LoginResult> ValidateCredentialsAsync(string username, string password);
    Task SignInAsync(string username, bool rememberMe, string role,
        int? salespersonId, string displayName);
    Task SignOutAsync();

    int? GetCurrentSalespersonId();
    string? GetCurrentRole();
    string? GetCurrentDisplayName();
}

public class AuthService : IAuthService
{
    private readonly IHttpContextAccessor _http;
    private readonly IConfiguration _config;
    private readonly string _mainConn;

    public AuthService(IHttpContextAccessor http, IConfiguration config)
    {
        _http = http;
        _config = config;
        _mainConn = config.GetConnectionString("MainDb")
            ?? throw new InvalidOperationException("MainDb not configured");
    }

    public async Task<LoginResult> ValidateCredentialsAsync(string username, string password)
    {
        // 1) Config-based admin (kept for backward compatibility)
        var adminUser = _config["AdminCredentials:Username"];
        var adminPass = _config["AdminCredentials:Password"];
        if (!string.IsNullOrEmpty(adminUser) &&
            string.Equals(username, adminUser, StringComparison.OrdinalIgnoreCase) &&
            password == adminPass)
        {
            return new LoginResult(true, "Admin", null, "Administrator");
        }

        // 2) Staff table (admin + salespersons)
        try
        {
            using var conn = new Microsoft.Data.SqlClient.SqlConnection(_mainConn);
            await conn.OpenAsync();

            const string query = @"
                SELECT salesperson_id_pk, salesperson_name, password_hash, role
                FROM [um_v2.1].[dbo].[tbl_um_salesperson]
                WHERE login_username = @User AND is_active = 1";

            using var cmd = new Microsoft.Data.SqlClient.SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var hash = reader["password_hash"]?.ToString() ?? "";
                if (!string.IsNullOrEmpty(hash) && hash != "CHANGE_ME_HASH" &&
                    BCrypt.Net.BCrypt.Verify(password, hash))
                {
                    return new LoginResult(
                        true,
                        reader["role"]?.ToString() ?? "Salesperson",
                        Convert.ToInt32(reader["salesperson_id_pk"]),
                        reader["salesperson_name"]?.ToString() ?? username);
                }
            }
        }
        catch
        {
            // log if you have a logger; returning failure is safe
        }

        return new LoginResult(false, "", null, "");
    }

    public async Task SignInAsync(string username, bool rememberMe, string role,
        int? salespersonId, string displayName)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, username),
            new(ClaimTypes.Role, role),
            new("DisplayName", displayName)
        };
        if (salespersonId.HasValue)
            claims.Add(new Claim("SalespersonId", salespersonId.Value.ToString()));

        var identity = new ClaimsIdentity(claims,
            CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await _http.HttpContext!.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = rememberMe });
    }

    public Task SignOutAsync() =>
        _http.HttpContext!.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    public int? GetCurrentSalespersonId()
    {
        var v = _http.HttpContext?.User.FindFirst("SalespersonId")?.Value;
        return int.TryParse(v, out var id) ? id : null;
    }

    public string? GetCurrentRole() =>
        _http.HttpContext?.User.FindFirst(ClaimTypes.Role)?.Value;

    public string? GetCurrentDisplayName() =>
        _http.HttpContext?.User.FindFirst("DisplayName")?.Value;
}