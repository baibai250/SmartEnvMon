namespace SmartEnvMon.Models;

public enum UserRole
{
    Viewer,
    Operator,
    Admin
}

public class UserInfo
{
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Viewer;
}
