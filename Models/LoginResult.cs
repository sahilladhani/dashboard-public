namespace LTGDashboard.Models;

public record LoginResult(bool Success, string Role, int? SalespersonId, string DisplayName);