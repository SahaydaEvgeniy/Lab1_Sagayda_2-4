using Lab1_Sagayda_2_4.Models;
using Microsoft.Maui.Storage;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Lab1_Sagayda_2_4.Services;

public sealed class FingerprintLoginService(IFingerprintService fingerprint, ISecureStorage storage,
    IAuthenticationApi api, ISessionService session, ILogger<FingerprintLoginService> logger)
{
    public async Task<bool> LoginAsync(CancellationToken cancellationToken)
    {
        // No token is retrieved or sent to the server before the OS confirms biometrics.
        if (!await fingerprint.AuthenticateAsync(cancellationToken)) return false;
        cancellationToken.ThrowIfCancellationRequested();
        var token = await storage.GetAsync(AuthService.TokenKey);
        var expiryText = await storage.GetAsync(AuthService.ExpiryKey);
        if (string.IsNullOrEmpty(token)
            || !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiry)
            || expiry <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Збереженої чинної сесії немає. Спочатку увійдіть логіном і паролем.");
        var profile = await api.GetProfileAsync(token);
        cancellationToken.ThrowIfCancellationRequested();
        if (profile is null)
        {
            storage.Remove(AuthService.TokenKey);
            storage.Remove(AuthService.ExpiryKey);
            throw new InvalidOperationException("Сесія завершилася або відкликана сервером. Увійдіть паролем.");
        }
        if (string.IsNullOrWhiteSpace(profile.Username)
            || !Enum.TryParse<UserRole>(profile.Role, out var role) || !Enum.IsDefined(role))
            throw new InvalidDataException("Сервер повернув некоректний профіль.");
        session.Start(profile.Username, role, expiry);
        logger.LogInformation("Fingerprint session unlocked; role: {Role}", role);
        return true;
    }
}
