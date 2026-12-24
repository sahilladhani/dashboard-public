using System.ComponentModel.DataAnnotations;

namespace LTGDashboard.Models
{
    public class UserModels
    {
    }

    public class User
    {
        public int UserId { get; set; }
        public int? SalespersonId { get; set; }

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
}
