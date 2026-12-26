using LTGDashboard.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Controllers + Razor Pages + Swagger
builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddHttpContextAccessor();

// ---------- CORS from configuration ----------
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins").Get<string[]>();

if (allowedOrigins == null || allowedOrigins.Length == 0)
    allowedOrigins = new[] { "http://localhost:3000" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());
});

// ---------- Data Protection (persist keys across restarts) ----------
var keysPath = builder.Configuration["DataProtection:KeysPath"];
var dp = builder.Services.AddDataProtection().SetApplicationName("LTGDashboard");

if (!string.IsNullOrWhiteSpace(keysPath))
{
    Directory.CreateDirectory(keysPath);
    dp.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// ---------- Reverse proxy (real client IP) ----------
if (builder.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // Clear so the proxy's headers are trusted. Restrict to known proxies if possible.
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

// ---------- HSTS: 1 year, include subdomains ----------
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

// ---------- Cookie authentication ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        // Re-validate salesperson accounts at most once every 5 minutes
        options.Events.OnValidatePrincipal = async ctx =>
        {
            if (ctx.Principal?.IsInRole("Admin") == true) return;

            var spIdClaim = ctx.Principal?.FindFirst("SalespersonId")?.Value;
            if (!int.TryParse(spIdClaim, out var spId)) return;

            var lastChecked = DateTime.MinValue;
            if (ctx.Properties.Items.TryGetValue("spChecked", out var raw) &&
                DateTime.TryParse(raw, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var parsed))
            {
                lastChecked = parsed;
            }

            if (DateTime.UtcNow - lastChecked < TimeSpan.FromMinutes(5)) return;

            try
            {
                var connStr = builder.Configuration.GetConnectionString("MainDb");
                if (string.IsNullOrEmpty(connStr)) return;

                using var conn = new SqlConnection(connStr);
                await conn.OpenAsync();

                using var cmd = new SqlCommand(
                    "SELECT is_active FROM [um_v2.1].[dbo].[tbl_um_salesperson] " +
                    "WHERE salesperson_id_pk = @Id AND role = 'Salesperson'", conn);
                cmd.Parameters.AddWithValue("@Id", spId);

                var result = await cmd.ExecuteScalarAsync();
                var active = result != null && result != DBNull.Value && Convert.ToBoolean(result);

                if (!active)
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                ctx.Properties.Items["spChecked"] = DateTime.UtcNow.ToString("O");
                ctx.ShouldRenew = true;
            }
            catch
            {
                // If the DB check fails, do not lock everyone out.
            }
        };

        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };

        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        if (!builder.Environment.IsDevelopment())
        {
            options.Cookie.Name = "__Host-LTGAuth";
        }
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
});

// ---------- Application services ----------
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IFinanceService, FinanceService>();
builder.Services.AddScoped<IReportService, ReportService>();

builder.Services.AddHttpClient("GeoIp", client =>
{
    client.Timeout = TimeSpan.FromSeconds(3);
});
builder.Services.AddSingleton<IClientInfoService, ClientInfoService>();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ---------- Health checks: liveness + readiness (with SQL) ----------
builder.Services.AddHealthChecks()
    .AddCheck<SqlHealthCheck>("MainDb", tags: new[] { "ready" });

// ---------- Rate limiting ----------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddFixedWindowLimiter("login", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5; // Only 5 attempts per minute
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
    });
});

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB
});

// Per-request CSP nonce
builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            context.Response.StatusCode = 500;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { error = "Internal server error" });
        });
    });
    app.UseHsts();
}

if (builder.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
    app.UseForwardedHeaders();

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("AllowFrontend");
app.UseCookiePolicy(new CookiePolicyOptions
{
    MinimumSameSitePolicy = SameSiteMode.Lax,
    HttpOnly = HttpOnlyPolicy.Always,
    Secure = CookieSecurePolicy.Always // Use Always in production
});
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();
app.UseRateLimiter();

// ---------- Security headers with per-request nonce ----------
app.Use(async (context, next) =>
{
    // Generate a fresh nonce per request
    var nonce = Convert.ToBase64String(
        System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));

    // Store for Razor views to read (in base64 form, as the browser expects)
    context.Items["CspNonce"] = nonce;

    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    context.Response.Headers.Append("Content-Security-Policy",
        $"default-src 'self'; " +
        $"script-src 'self' 'nonce-{nonce}' https://cdn.jsdelivr.net https://code.jquery.com; " +
        $"style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        $"img-src 'self' data: https://cdn.jsdelivr.net; " +
        $"font-src 'self' https://cdn.jsdelivr.net; " +
        $"connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self';");

    await next();
});

// Root "/" → login page (or Dashboard if already signed in)
app.MapGet("/", (HttpContext http) =>
{
    return Results.Redirect(http.User.Identity?.IsAuthenticated == true
        ? "/Dashboard"
        : "/Account/Login");
});

// Liveness: process is up
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

// Readiness: DB reachable
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// Backwards-compatible single endpoint
app.MapHealthChecks("/health");

app.MapControllers();
app.MapRazorPages();

app.Run();