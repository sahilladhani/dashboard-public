namespace LTGDashboard.Models;

public class Salesperson
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Username { get; set; } = "";
    public string Role { get; set; } = "Salesperson";
    public bool IsActive { get; set; } = true;
}