namespace LTGDashboard.Models;

public class OnlineUser
{
    public int SessionPk { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? SalespersonName { get; set; }
    public DateTime? LoginTime { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    public string Device { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
}