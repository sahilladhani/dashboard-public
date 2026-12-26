using System.ComponentModel.DataAnnotations;

namespace LTGDashboard.Models
{
    public class Salesperson
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = "Salesperson";
        public bool IsActive { get; set; } = true;
    }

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

        public int? SalespersonId { get; set; }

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

        // NEW: database column account_type
        [Display(Name = "Account Type")]
        public string AccountType { get; set; } = "Paid";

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

        public string AccountTypeDisplay =>
            string.IsNullOrWhiteSpace(AccountType) ? "Paid" : AccountType;

        public bool IsBillable =>
            string.Equals(AccountTypeDisplay, "Paid", StringComparison.OrdinalIgnoreCase);

        public string AccountTypeBadgeClass => AccountTypeDisplay switch
        {
            "Complimentary" => "bg-info text-dark",
            "Company" => "bg-dark",
            _ => "bg-primary"
        };

        public bool IsExpiringSoon => !Demo && ExpiryDate.HasValue
            && ExpiryDate.Value >= DateTime.Today
            && ExpiryDate.Value <= DateTime.Today.AddDays(7);

        public bool IsExpired => !Demo && ExpiryDate.HasValue
            && ExpiryDate.Value < DateTime.Today;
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
        public string? CustomerName { get; set; }
        public string? Username { get; set; }
        public string? Email { get; set; }
        public string? MobileNumber { get; set; }
        public string? CompanyName { get; set; }
        public string? SalespersonName { get; set; }
        public DateTime? Date { get; set; }

        public bool Itax { get; set; }
        public bool Wtax { get; set; }
        public bool Stax { get; set; }
        public bool Sst { get; set; }
        public bool Fed { get; set; }
        public bool Customs { get; set; }
        public bool CompanyLaw { get; set; }
        public bool IpLaw { get; set; }
        public bool ItrIndia { get; set; }

        public decimal FinalAmount { get; set; }
        public int Duration { get; set; }

        public bool IsDemo => Duration == 7;
        public string DurationText => Duration == 7 ? "7 Days (Demo)" : $"{Duration} Days";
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
        public bool IsDemo { get; set; }
        public Dictionary<string, bool> Features { get; set; } = new();
        public decimal FinalAmount { get; set; }
        public decimal PaidAmount { get; set; }
    }
}