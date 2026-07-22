using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

public interface IUserService
{
    UserInfo? CurrentUser { get; }
    bool IsLoggedIn { get; }
    bool Login(string username, string password);
    void Logout();
    bool HasPermission(UserRole minimumRole);
}
