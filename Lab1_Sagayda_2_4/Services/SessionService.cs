using Lab1_Sagayda_2_4.Models;

namespace Lab1_Sagayda_2_4.Services;

public interface ISessionService
{
    bool IsAuthenticated { get; }
    string Username { get; }
    UserRole? CurrentRole { get; }
    DateTimeOffset? ExpiresAtUtc { get; }
    bool IsInRole(UserRole role);
    void Start(string username, UserRole role, DateTimeOffset expiresAtUtc);
    void End();
    event EventHandler? Changed;
}

public sealed class SessionService : ISessionService
{
    public bool IsAuthenticated => CurrentRole is not null && ExpiresAtUtc > DateTimeOffset.UtcNow;
    public string Username { get; private set; } = string.Empty;
    public UserRole? CurrentRole { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public bool IsInRole(UserRole role) => IsAuthenticated && CurrentRole == role;
    public event EventHandler? Changed;
    public void Start(string username, UserRole role, DateTimeOffset expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(username) || !Enum.IsDefined(role) || expiresAtUtc <= DateTimeOffset.UtcNow)
            throw new ArgumentException("Invalid session profile.");
        Username = username;
        CurrentRole = role;
        ExpiresAtUtc = expiresAtUtc;
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void End()
    {
        Username = string.Empty;
        CurrentRole = null;
        ExpiresAtUtc = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
