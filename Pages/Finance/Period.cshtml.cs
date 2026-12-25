using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Finance;

[Authorize(Roles = "Admin")]
public class PeriodModel : PageModel
{
    private readonly IFinanceService _financeService;

    public PeriodModel(IFinanceService financeService) => _financeService = financeService;

    public int Year { get; private set; }
    public int? Month { get; private set; }
    public List<AccountFinancialRow> Rows { get; private set; } = new();

    public string PeriodLabel => Month.HasValue
        ? new DateTime(Year, Month.Value, 1).ToString("MMMM yyyy")
        : Year.ToString();

    public decimal TotalExpected => Rows.Sum(r => r.Expected);
    public decimal TotalPaid => Rows.Sum(r => r.Paid);
    public decimal TotalDifference => TotalExpected - TotalPaid;

    public async Task<IActionResult> OnGetAsync(int year, int? month)
    {
        if (year <= 0)
            return RedirectToPage("/Finance/Index");

        Year = year;
        Month = month;
        Rows = await _financeService.GetAccountsForPeriodAsync(year, month);

        return Page();
    }
}