using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

public class UserService : IUserService
{
    private readonly IDatabaseService _db;

    public UserService(IDatabaseService db)
    {
        _db = db;
    }

    public UserInfo? CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;

    public bool Login(string username, string password)
    {
        var user = _db.ValidateUserAsync(username, password).GetAwaiter().GetResult();
        if (user == null) return false;
        CurrentUser = user;
        return true;
    }

    public void Logout()
    {
        CurrentUser = null;
    }

    public bool HasPermission(UserRole minimumRole)
    {
        return CurrentUser != null && CurrentUser.Role >= minimumRole;
    }
}
