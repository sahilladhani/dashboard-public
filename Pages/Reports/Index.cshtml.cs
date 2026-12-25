using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Reports;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly IReportService _reportService;

    public IndexModel(IReportService reportService) => _reportService = reportService;

    public List<ProblemReport> Reports { get; private set; } = new();
    public string Status { get; private set; } = "";
    public int PendingCount { get; private set; }
    public int InProgressCount { get; private set; }
    public int ResolvedCount { get; private set; }
    public int ClosedCount { get; private set; }

    public async Task OnGetAsync(string? status = null)
    {
        Status = status ?? "";
        Reports = await _reportService.GetReportsAsync(Status);

        PendingCount = await _reportService.GetReportCountAsync("Pending");
        InProgressCount = await _reportService.GetReportCountAsync("In Progress");
        ResolvedCount = await _reportService.GetReportCountAsync("Resolved");
        ClosedCount = await _reportService.GetReportCountAsync("Closed");
    }
}