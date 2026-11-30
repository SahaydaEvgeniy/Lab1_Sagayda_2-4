using Lab1_Sagayda_2_4.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace Lab1_Sagayda_2_4.Services;

public interface IAuthService
{
    Task<bool> LoginAsync(string username, string password);
    Task LogoutAsync();
    Task<string?> GetTokenAsync();
}

public sealed class AuthService(IAuthenticationApi api, ISecureStorage storage, ISessionService session,
    ILogger<AuthService> logger) : IAuthService
{
    internal const string ExpiryKey = "student_auth_expiry_v1";
    internal const string TokenKey = "student_auth_token_v1";
    private readonly SemaphoreSlim _gate = new(1, 1);
    public Task<string?> GetTokenAsync() => storage.GetAsync(TokenKey);

    public async Task<bool> LoginAsync(string username, string password)
    {
        await _gate.WaitAsync();
        try
        {
            var result = await api.LoginAsync(username.Trim(), password);
            if (result is null)
            {
                logger.LogWarning("Authentication rejected: invalid credentials");
                return false;
            }
            if (string.IsNullOrWhiteSpace(result.AccessToken) || result.ExpiresAtUtc <= DateTimeOffset.UtcNow
                || string.IsNullOrWhiteSpace(result.Profile?.Username)
                || !Enum.TryParse<UserRole>(result.Profile.Role, out var role) || !Enum.IsDefined(role))
                throw new InvalidDataException("Authentication response has invalid session fields.");
            logger.LogDebug("Authentication response validated");
            await storage.SetAsync(TokenKey, result.AccessToken);
            await storage.SetAsync(ExpiryKey, result.ExpiresAtUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            logger.LogDebug("Authentication token persisted to SecureStorage");
            session.Start(result.Profile.Username, role, result.ExpiresAtUtc);
            logger.LogInformation("Authentication succeeded; role: {Role}", role);
            return true;
        }
        finally { _gate.Release(); }
    }

    public async Task LogoutAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var token = await storage.GetAsync(TokenKey);
            // Never clear all SecureStorage: it also holds the student-card AES key.
            storage.Remove(TokenKey);
            storage.Remove(ExpiryKey);
            if (await storage.GetAsync(TokenKey) is not null)
                throw new IOException("The saved session token could not be removed.");
            session.End();
            logger.LogInformation("Session ended; saved token removed");
            if (token is not null)
            {
                try { await api.LogoutAsync(token); }
                catch (Exception ex) { logger.LogWarning("Server logout unavailable: {ErrorType}; local token is removed", ex.GetType().Name); }
            }
        }
        finally { _gate.Release(); }
    }
}
