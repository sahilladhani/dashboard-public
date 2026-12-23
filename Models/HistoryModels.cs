namespace LTGDashboard.Models;

/// <summary>
/// Represents a password reset log entry from tbl_um_password_reset_log
/// </summary>
public class PasswordResetLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string ResetCode { get; set; } = string.Empty;
    public DateTime? CreatedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public int FailedAttempts { get; set; }
    public string? IpAddress { get; set; }
    public string? Status { get; set; }
}

/// <summary>
/// Represents a login session entry from tbl_um_user_session
/// </summary>
public class LoginHistory
{
    public string SessionId { get; set; } = string.Empty;
    public DateTime? LoginTime { get; set; }
    public DateTime? LogoutTime { get; set; }
    public bool IsActive { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public int SessionPk { get; set; }
}