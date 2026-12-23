using System.ComponentModel.DataAnnotations;

namespace LTGDashboard.Models;

public class PendingUser
{
    public int UniqueId { get; set; }
    
    [Display(Name = "ID")]
    public string? CustomId { get; set; }

    [Display(Name = "Name")]
    public string? CustomerName { get; set; }

    [Display(Name = "Username")]
    public string? Username { get; set; }

    [Display(Name = "Email")]
    public string? Email { get; set; }

    [Display(Name = "Phone")]
    public string? MobileNumber { get; set; }

    [Display(Name = "Company")]
    public string? CompanyName { get; set; }

    [Display(Name = "Salesperson")]
    public string? SalespersonName { get; set; }

    [Display(Name = "Applied On")]
    public DateTime? Date { get; set; }

    [Display(Name = "IT")]
    public bool Itax { get; set; }

    [Display(Name = "WT")]
    public bool Wtax { get; set; }

    [Display(Name = "STG")]
    public bool Stax { get; set; }

    [Display(Name = "STS")]
    public bool Sst { get; set; }

    [Display(Name = "FED")]
    public bool Fed { get; set; }

    [Display(Name = "CUS")]
    public bool Customs { get; set; }

    [Display(Name = "COR")]
    public bool CompanyLaw { get; set; }

    [Display(Name = "IP")]
    public bool IpLaw { get; set; }

    [Display(Name = "ITR")]
    public bool ItrIndia { get; set; }

    [Display(Name = "Expected Amount")]
    public decimal FinalAmount { get; set; }

    public int Duration { get; set; }

    public string DurationText => Duration switch
    {
        7 => "7 Days Demo",
        30 => "1 Month",
        182 => "6 Months",
        365 => "1 Year",
        _ => $"{Duration} days"
    };

    public bool IsDemo => Duration == 7;
}