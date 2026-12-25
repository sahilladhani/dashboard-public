namespace LTGDashboard.Models;

public class ProblemReport
{
    public int ReportId { get; set; }
    public int UserId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public DateTime? CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }

    public string? UserName { get; set; }
    public string? UserEmail { get; set; }
    public int ReplyCount { get; set; }

    public List<ProblemReply> Replies { get; set; } = new();
}

public class ProblemReply
{
    public int ReplyId { get; set; }
    public int ReportId { get; set; }
    public int? AdminId { get; set; }
    public string ReplyText { get; set; } = string.Empty;
    public bool IsAdminReply { get; set; }
    public DateTime? CreatedDate { get; set; }
    public string? AdminName { get; set; }
}