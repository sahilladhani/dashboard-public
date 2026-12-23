namespace LTGDashboard.Models;

public class DashboardViewModel
{
    public int ActiveUsers { get; set; }
    public int UnusedDemos { get; set; }
    public int PendingUsers { get; set; }
    public int ExpiredUsers { get; set; }
}

public class UserListViewModel
{
    public List<User> Users { get; set; } = new();
    public string Mode { get; set; } = "Current";
    public string SearchTerm { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

public class ActivateUserViewModel
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public int DurationMonths { get; set; } = 12;
    public decimal FinalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public bool IsDemo { get; set; }
    public Dictionary<string, bool> Features { get; set; } = new();
}

public class PendingUserTransferViewModel
{
    public int UniqueId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int Duration { get; set; }
    public decimal ExpectedAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string DurationText { get; set; } = string.Empty;
}