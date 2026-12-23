using LTGDashboard.Models;

namespace LTGDashboard.Services;

public interface IUserService
{
    Task<DashboardViewModel> GetDashboardCountsAsync();
    Task<(List<User> Users, int TotalCount)> GetUsersAsync(string mode, string? search, int page, int pageSize);
    Task<User?> GetUserByIdAsync(int userId);
    Task<List<ModuleInfo>> GetModulesAsync();
    Task<bool> UpdateUserAsync(User user);
    Task<bool> UpdateUserStatusAsync(int userId, bool status);
    Task<bool> DeleteUserAsync(int userId);
    Task<bool> UpdateUserFeaturesAsync(int userId, Dictionary<string, bool> features);
    Task<bool> UpdateUserFinancialsAsync(int userId, decimal finalAmount, decimal paidAmount);
    Task<bool> ActivateUserAsync(int userId, int durationMonths, bool isDemo, Dictionary<string, bool> features, decimal finalAmount, decimal paidAmount);
    
    // Pending users
    Task<List<PendingUser>> GetPendingUsersAsync(string? search);
    Task<PendingUser?> GetPendingUserByIdAsync(int uniqueId);
    Task<bool> TransferPendingUserAsync(int uniqueId, decimal paidAmount, bool isDemo);
    Task<bool> DeletePendingUserAsync(int uniqueId);
    
    // Password reset history
    Task<List<PasswordResetLog>> GetPasswordResetHistoryAsync(int userId);
    
    // Login history
    Task<List<LoginHistory>> GetLoginHistoryAsync(int userId);
    
    // Expire overdue accounts
    Task<int> ExpireOverdueAccountsAsync();
}