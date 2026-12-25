namespace LTGDashboard.Models
{
    public class PasswordResetLog
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Email { get; set; } = "";
        public string ResetCode { get; set; } = "";
        public DateTime? CreatedAt { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public int FailedAttempts { get; set; }
        public string? IpAddress { get; set; }
        public string? Status { get; set; }
    }

    public class LoginHistory
    {
        public string SessionId { get; set; } = "";
        public DateTime? LoginTime { get; set; }
        public DateTime? LogoutTime { get; set; }
        public bool IsActive { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public int SessionPk { get; set; }
    }

    public class PrintLog
    {
        public int LogId { get; set; }
        public int? UserId { get; set; }
        public string? UserName { get; set; }
        public DateTime? PrintDate { get; set; }
        public int? SNo { get; set; }
    }
}