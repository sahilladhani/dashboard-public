using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Finance;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly IFinanceService _financeService;

    public IndexModel(IFinanceService financeService) => _financeService = financeService;

    public List<FinancePeriodSummary> Monthly { get; private set; } = new();
    public List<FinancePeriodSummary> Yearly { get; private set; } = new();

    public decimal TotalExpected => Yearly.Sum(y => y.Expected);
    public decimal TotalPaid => Yearly.Sum(y => y.Paid);
    public decimal TotalDifference => TotalExpected - TotalPaid;

    public async Task OnGetAsync()
    {
        Monthly = await _financeService.GetMonthlySummaryAsync();
        Yearly = await _financeService.GetYearlySummaryAsync();
    }
}