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
    private readonly ILogger<DetailsModel> _logger;

    public DetailsModel(IUserService userService, IAuthService authService,
        ILogger<DetailsModel> logger)
    {
        _userService = userService;
        _authService = authService;
        _logger = logger;
    }

    public User User { get; private set; } = new();
    public List<PasswordResetLog> PasswordHistory { get; private set; } = new();
    public List<LoginHistory> LoginHistory { get; private set; } = new();
    public List<PrintLog> PrintLogs { get; private set; } = new();
    public List<ModuleInfo> Modules { get; private set; } = new();
    public SelectList Salespersons { get; private set; } = default!;

    [BindProperty]
    public User Input { get; set; } = new();

    [BindProperty]
    public Dictionary<string, bool> Features { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var salespersonId = _authService.GetCurrentSalespersonId();
        var user = await _userService.GetUserByIdAsync(id, salespersonId);
        if (user == null) return NotFound();

        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!base.User.IsInRole("Admin"))
            return Forbid();

        var userId = Input.UserId > 0 ? Input.UserId : id;
        var existing = await _userService.GetUserByIdAsync(userId, null);
        if (existing == null) return NotFound();

        // Non-editable fields: force the original values back.
        Input.UserId = userId;
        Input.UserName = existing.UserName;
        Input.FinalAmount = existing.FinalAmount;

        // Resolve the selected salesperson name from the dropdown id.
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
            TempData["Error"] = "Failed to update user.";
            return RedirectToPage(new { id = userId });
        }

        // Status changed? This also sets/clears disabled_date and closes sessions.
        if (Input.UserStatus != existing.UserStatus)
            await _userService.UpdateUserStatusAsync(userId, Input.UserStatus);

        // Paid amount changed? Expected amount stays as-is.
        if (Input.PaidAmount != existing.PaidAmount)
            await _userService.UpdateUserFinancialsAsync(userId, existing.FinalAmount, Input.PaidAmount);

        // Feature checkboxes
        if (Features != null && Features.Count > 0)
            await _userService.UpdateUserFeaturesAsync(userId, Features);

        TempData["Success"] = "User updated successfully.";
        return RedirectToPage(new { id = userId });
    }

    private async Task LoadAsync(User user)
    {
        User = user;
        Input = user;

        PasswordHistory = await _userService.GetPasswordResetHistoryAsync(user.UserId);
        LoginHistory = await _userService.GetLoginHistoryAsync(user.UserId);
        PrintLogs = await _userService.GetPrintLogAsync(user.UserId);
        Modules = await _userService.GetModulesAsync();

        Features = BuildFeatures(user, Modules);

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