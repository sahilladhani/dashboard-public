using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using LTGDashboard.Models;
using LTGDashboard.Services;

namespace LTGDashboard.Pages.Reports;

[Authorize(Roles = "Admin")]
public class DetailsModel : PageModel
{
    private readonly IReportService _reportService;
    private readonly IAuthService _authService;

    public DetailsModel(IReportService reportService, IAuthService authService)
    {
        _reportService = reportService;
        _authService = authService;
    }

    public ProblemReport Report { get; private set; } = new();
    public List<ProblemReply> Replies { get; private set; } = new();

    [BindProperty]
    public string ReplyText { get; set; } = "";

    [BindProperty]
    public string Status { get; set; } = "Pending";

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var report = await _reportService.GetReportByIdAsync(id);
        if (report == null) return NotFound();

        Report = report;
        Replies = await _reportService.GetRepliesAsync(id);
        Status = report.Status;
        return Page();
    }

    public async Task<IActionResult> OnPostReplyAsync(int id)
    {
        if (string.IsNullOrWhiteSpace(ReplyText))
        {
            TempData["Error"] = "Reply cannot be empty.";
            return RedirectToPage(new { id });
        }

        var staffId = _authService.GetCurrentSalespersonId();
        if (!staffId.HasValue)
            staffId = await _reportService.GetStaffIdByUsernameAsync(User.Identity?.Name ?? "");

        var ok = await _reportService.AddReplyAsync(id, staffId, ReplyText.Trim(), true);
        TempData[ok ? "Success" : "Error"] = ok ? "Reply added." : "Failed to add reply.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(int id)
    {
        var ok = await _reportService.UpdateReportStatusAsync(id, Status);
        TempData[ok ? "Success" : "Error"] = ok ? "Status updated." : "Failed to update status.";
        return RedirectToPage(new { id });
    }
}