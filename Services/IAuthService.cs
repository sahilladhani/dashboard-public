using LTGDashboard.Models;

namespace LTGDashboard.Services;

public interface IAuthService
{
    Task<bool> ValidateCredentialsAsync(string username, string password);
    Task SignInAsync(string username, bool isPersistent);
    Task SignOutAsync();
}