using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace StudentSyncApi;

public sealed record LoginRequest(string? Username, string? Password);
public sealed record AuthProfile(string Username, string Role);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, AuthProfile Profile);
internal sealed record TokenContent(string Username, string Role, DateTimeOffset ExpiresAtUtc, string Id);

public sealed class AuthTokenService
{
    private readonly IDataProtector _protector;
    private readonly PasswordHasher<string> _hasher = new();
    private readonly Dictionary<string, (string Hash, string Role)> _accounts;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revoked = new();

    public AuthTokenService(IDataProtectionProvider protection)
    {
        _protector = protection.CreateProtector("StudentCabinet.AuthToken.v1");
        // Training accounts, not production credentials. Only hashes are used for verification.
        _accounts = new(StringComparer.Ordinal)
        {
            ["admin"] = (_hasher.HashPassword("admin", "Admin123!"), "Administrator"),
            ["student"] = (_hasher.HashPassword("student", "Student123!"), "Student")
        };
    }

    public LoginResponse? Login(LoginRequest input)
    {
        var username = input.Username?.Trim() ?? "";
        var exists = _accounts.TryGetValue(username, out var account);
        // Verify an existing hash even for an unknown username.
        var hash = exists ? account.Hash : _accounts["student"].Hash;
        var result = _hasher.VerifyHashedPassword(username, hash, input.Password ?? "");
        if (!exists || result == PasswordVerificationResult.Failed) return null;
        var expires = DateTimeOffset.UtcNow.AddHours(8);
        var token = new TokenContent(username, account.Role, expires, Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        return new(_protector.Protect(JsonSerializer.Serialize(token)), expires, new(username, account.Role));
    }

    private TokenContent? Read(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 8192) return null;
        try
        {
            var content = JsonSerializer.Deserialize<TokenContent>(_protector.Unprotect(token));
            if (content is null || content.ExpiresAtUtc <= DateTimeOffset.UtcNow
                || !_accounts.TryGetValue(content.Username, out var account) || content.Role != account.Role
                || _revoked.ContainsKey(content.Id)) return null;
            return content;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { return null; }
    }

    public AuthProfile? Validate(string? token) => Read(token) is { } content ? new(content.Username, content.Role) : null;
    public void Revoke(string? token)
    {
        if (Read(token) is { } content) _revoked[content.Id] = content.ExpiresAtUtc;
        foreach (var entry in _revoked.Where(pair => pair.Value <= DateTimeOffset.UtcNow))
            _revoked.TryRemove(entry.Key, out _);
    }
    public static string? GetBearer(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..] : null;
    }
}
