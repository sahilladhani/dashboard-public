using System.ComponentModel.DataAnnotations;

namespace LTGDashboard.Models;

public class User
{
    public int UserId { get; set; }
    
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100)]
    [Display(Name = "Full Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required")]
    [StringLength(50, MinimumLength = 3)]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Phone")]
    public string? Phone { get; set; }

    [Display(Name = "Company")]
    public string? CompanyName { get; set; }

    [Display(Name = "Salesperson")]
    public string? SalespersonName { get; set; }

    [Display(Name = "Created")]
    public DateTime? DataEnteredDate { get; set; }

    [Display(Name = "Expiry")]
    public DateTime? ExpiryDate { get; set; }

    [Display(Name = "Disabled On")]
    public DateTime? DisabledDate { get; set; }

    public bool UserStatus { get; set; }
    public bool Demo { get; set; }

    [Display(Name = "Expected Amount")]
    public decimal FinalAmount { get; set; }

    [Display(Name = "Paid Amount")]
    public decimal PaidAmount { get; set; }

    // Features
    public bool ReadIncomeTax { get; set; }
    public bool ReadWht { get; set; }
    public bool ReadStax { get; set; }
    public bool ReadSst { get; set; }
    public bool ReadFed { get; set; }
    public bool ReadCustoms { get; set; }
    public bool ReadCompany { get; set; }
    public bool ReadIntellectual { get; set; }
    public bool ReadItr { get; set; }

    // Computed
    public string StatusText => UserStatus ? "Active" : "Disabled";
    public string AccountType => Demo ? "Demo" : "Full";
    public bool IsExpiringSoon => !Demo && ExpiryDate.HasValue && 
                                   ExpiryDate.Value >= DateTime.Today && 
                                   ExpiryDate.Value <= DateTime.Today.AddDays(7);
    public bool IsExpired => !Demo && ExpiryDate.HasValue && ExpiryDate.Value < DateTime.Today;
}

public class ModuleInfo
{
    public int Id { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public decimal Charge { get; set; }
    public string PrivilegeColumn { get; set; } = string.Empty;
    public string RegistrationOnlineColumn { get; set; } = string.Empty;
}