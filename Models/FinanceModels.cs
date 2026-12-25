namespace LTGDashboard.Models;

public class FinancePeriodSummary
{
    public int Year { get; set; }
    public int? Month { get; set; }
    public string Period { get; set; } = string.Empty;
    public int Accounts { get; set; }
    public decimal Expected { get; set; }
    public decimal Paid { get; set; }
    public decimal Difference => Expected - Paid;
}

public class AccountFinancialRow
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? SalespersonName { get; set; }
    public bool UserStatus { get; set; }
    public DateTime? DataEnteredDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal Expected { get; set; }
    public decimal Paid { get; set; }
    public decimal Difference => Expected - Paid;

    public bool IsOverpaid => Difference >= 0;
    public string StatusText => UserStatus ? "Active" : "Disabled";
}