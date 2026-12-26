using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Users;

[Authorize]
public class DetailsModel : PageModel
{
    private readonly IUserService _userService;
    private readonly IAuthService _authService;
    private readonly IClientInfoService _clientInfo;
    private readonly IReportService _reportService;
    private readonly ILogger<DetailsModel> _logger;

    public DetailsModel(
        IUserService userService,
        IAuthService authService,
        IClientInfoService clientInfo,
        IReportService reportService,
        ILogger<DetailsModel> logger)
    {
        _userService = userService;
        _authService = authService;
        _clientInfo = clientInfo;
        _reportService = reportService;
        _logger = logger;
    }

    public User User { get; private set; } = new();
    public List<PasswordResetLog> PasswordHistory { get; private set; } = new();
    public List<LoginHistory> LoginHistory { get; private set; } = new();
    public List<PrintLog> PrintLogs { get; private set; } = new();
    public List<ModuleInfo> Modules { get; private set; } = new();
    public List<ProblemReport> Reports { get; private set; } = new();
    public SelectList Salespersons { get; private set; } = default!;

    public bool IsOnline { get; private set; }
    public int? DaysLeft { get; private set; }

    [BindProperty]
    public User Input { get; set; } = new();

    [BindProperty]
    public Dictionary<string, bool> Features { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var salespersonId = _authService.GetCurrentSalespersonId();
        var user = await _userService.GetUserByIdAsync(id, salespersonId);

        if (user == null)
            return NotFound();

        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostSaveUserInfoAsync(int id)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var userId = id > 0 ? id : Input.UserId;
        var existing = await _userService.GetUserByIdAsync(userId, null);
        if (existing == null) return NotFound();

        // Not editable here — force the original values back.
        Input.UserId = userId;
        Input.UserName = existing.UserName;
        Input.FinalAmount = existing.FinalAmount;
        Input.UserStatus = existing.UserStatus;

        if (Input.SalespersonId.HasValue)
        {
            var list = await _userService.GetSalespersonsAsync();
            var selected = list.FirstOrDefault(s => s.Id == Input.SalespersonId.Value);

            if (selected == null)
            {
                Input.SalespersonId = existing.SalespersonId;
                Input.SalespersonName = existing.SalespersonName;
            }
            else
            {
                Input.SalespersonName = selected.Name;
            }
        }
        else
        {
            Input.SalespersonName = null;
        }

        var ok = await _userService.UpdateUserAsync(Input);
        if (!ok)
        {
            TempData["Error"] = "Failed to update user information.";
            return RedirectToPage(new { id = userId });
        }

        if (Input.PaidAmount != existing.PaidAmount)
        {
            await _userService.UpdateUserFinancialsAsync(
                userId, existing.FinalAmount, Input.PaidAmount);
        }

        TempData["Success"] = "User information updated successfully.";
        return RedirectToPage(new { id = userId });
    }

    public async Task<IActionResult> OnPostSaveFeaturesAsync(int id)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var existing = await _userService.GetUserByIdAsync(id, null);
        if (existing == null) return NotFound();

        var modules = await _userService.GetModulesAsync();
        var normalized = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        foreach (var module in modules)
        {
            if (string.IsNullOrEmpty(module.PrivilegeColumn)) continue;

            normalized[module.PrivilegeColumn] =
                Features != null &&
                Features.TryGetValue(module.PrivilegeColumn, out var value) &&
                value;
        }

        await _userService.UpdateUserFeaturesAsync(id, normalized);

        TempData["Success"] = "Features updated successfully.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostToggleStatusAsync(int id)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var existing = await _userService.GetUserByIdAsync(id, null);
        if (existing == null) return NotFound();

        var newStatus = !existing.UserStatus;
        var ok = await _userService.UpdateUserStatusAsync(id, newStatus);

        TempData[ok ? "Success" : "Error"] = ok
            ? (newStatus ? "Account enabled." : "Account disabled.")
            : "Failed to update account status.";

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRenewAsync(
        int id, int durationMonths, string baseDateOption,
        decimal finalAmount, decimal paidAmount)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var existing = await _userService.GetUserByIdAsync(id, null);
        if (existing == null) return NotFound();

        var isDemo = durationMonths == 0;

        DateTime baseDate;
        if (string.Equals(baseDateOption, "expiry", StringComparison.OrdinalIgnoreCase)
            && existing.ExpiryDate.HasValue)
        {
            baseDate = existing.ExpiryDate.Value.Date;
        }
        else
        {
            baseDate = DateTime.Today;
        }

        var ok = await _userService.RenewUserAsync(
            id, durationMonths, isDemo, baseDate, finalAmount, paidAmount);

        TempData[ok ? "Success" : "Error"] = ok
            ? "Account renewed successfully."
            : "Failed to renew account.";

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostUpdateAccountTypeAsync(int id, string accountType)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var allowed = new[] { "Paid", "Complimentary", "Company" };
        var normalized = allowed.FirstOrDefault(x =>
            string.Equals(x, accountType, StringComparison.OrdinalIgnoreCase));

        if (normalized == null)
        {
            TempData["Error"] = "Invalid account type.";
            return RedirectToPage(new { id });
        }

        var ok = await _userService.UpdateUserAccountTypeAsync(id, normalized);

        TempData[ok ? "Success" : "Error"] = ok
            ? "Account type updated."
            : "Failed to update account type.";

        return RedirectToPage(new { id });
    }

    private async Task LoadAsync(User user)
    {
        User = user;
        Input = user;

        PasswordHistory = await _userService.GetPasswordResetHistoryAsync(user.UserId);

        LoginHistory = await _userService.GetLoginHistoryAsync(user.UserId);
        // Enrich with Device + Location (this was the missing call)
        await _clientInfo.EnrichLoginHistoryAsync(LoginHistory);

        IsOnline = LoginHistory.Any(x => x.IsActive);
        DaysLeft = user.ExpiryDate.HasValue
            ? (int)(user.ExpiryDate.Value.Date - DateTime.Today).TotalDays
            : null;

        PrintLogs = await _userService.GetPrintLogAsync(user.UserId);
        Modules = await _userService.GetModulesAsync();
        Features = BuildFeatures(user, Modules);

        Reports = await _reportService.GetReportsAsync(null, user.UserId, 1, 50);

        var list = await _userService.GetSalespersonsAsync();
        Salespersons = new SelectList(list, "Id", "Name", Input.SalespersonId);
    }

    private static Dictionary<string, bool> BuildFeatures(User user, List<ModuleInfo> modules)
    {
        var dict = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        foreach (var m in modules)
        {
            if (string.IsNullOrEmpty(m.PrivilegeColumn)) continue;
            dict[m.PrivilegeColumn] = GetFeatureValue(user, m.PrivilegeColumn);
        }

        return dict;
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
}