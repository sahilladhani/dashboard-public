using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Finance;

[Authorize(Roles = "Admin")]
public class PaymentsModel : PageModel
{
    private readonly IFinanceService _financeService;
    private readonly IUserService _userService;

    public PaymentsModel(IFinanceService financeService, IUserService userService)
    {
        _financeService = financeService;
        _userService = userService;
    }

    public List<AccountFinancialRow> Rows { get; private set; } = new();
    public string? Search { get; private set; }

    public decimal TotalExpected => Rows.Sum(r => r.Expected);
    public decimal TotalPaid => Rows.Sum(r => r.Paid);
    public decimal TotalDifference => TotalExpected - TotalPaid;

    public async Task OnGetAsync(string? search = null)
    {
        Search = search;
        Rows = await _financeService.GetPaymentDifferencesAsync(search);
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, decimal expected, decimal paid)
    {
        var ok = await _userService.UpdateUserFinancialsAsync(id, expected, paid);

        TempData[ok ? "Success" : "Error"] = ok
            ? "Payment amounts updated."
            : "Failed to update payment amounts.";

        return RedirectToPage();
    }
}