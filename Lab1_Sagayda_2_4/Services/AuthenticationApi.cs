using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Lab1_Sagayda_2_4.Models;

namespace Lab1_Sagayda_2_4.Services;

public interface IAuthenticationApi
{
    Task<AuthResponse?> LoginAsync(string username, string password);
    Task<AuthProfile?> GetProfileAsync(string token);
    Task LogoutAsync(string token);
}

public sealed class AuthenticationApi : IAuthenticationApi, IDisposable
{
    private readonly HttpClient _client;
    internal HttpClient Client => _client;
    private readonly X509Certificate2 _root;
    private readonly byte[] _expectedPin;

    public AuthenticationApi(Uri baseAddress, byte[] trustedRoot, string expectedPin)
    {
        if (baseAddress.Scheme != Uri.UriSchemeHttps) throw new ArgumentException("Authentication requires HTTPS.");
        _expectedPin = Convert.FromBase64String(expectedPin.Trim());
        if (_expectedPin.Length != 32) throw new ArgumentException("Expected a SHA-256 SPKI pin.", nameof(expectedPin));
        _root = X509CertificateLoader.LoadCertificate(trustedRoot);
        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false };
        handler.ServerCertificateCustomValidationCallback = (_, certificate, _, errors) => ValidateCertificate(certificate, errors);
        _client = new HttpClient(handler) { BaseAddress = baseAddress, Timeout = TimeSpan.FromSeconds(10) };
    }

    private bool ValidateCertificate(X509Certificate2? certificate, SslPolicyErrors errors)
    {
        if (certificate is null || (errors & (SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateNotAvailable)) != 0)
            return false;
        // Trust the local development CA, while still checking host, validity and server usage.
        // Require both the trusted CA chain and the explicitly bundled server key.
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(_root);
        chain.ChainPolicy.ExtraStore.Add(_root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.ApplicationPolicy.Add(new System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.1"));
        if (!chain.Build(certificate)) return false;
        var actualPin = System.Security.Cryptography.SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo());
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(actualPin, _expectedPin);
    }

    public async Task<AuthResponse?> LoginAsync(string username, string password)
    {
        using var response = await _client.PostAsJsonAsync("auth/login", new AuthLoginRequest(username, password),
            AuthJsonContext.Default.AuthLoginRequest);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(AuthJsonContext.Default.AuthResponse)
            ?? throw new InvalidDataException("Authentication response is empty.");
    }
    public async Task<AuthProfile?> GetProfileAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _client.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(AuthJsonContext.Default.AuthProfile);
    }
    public async Task LogoutAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }
    public void Dispose() { _client.Dispose(); _root.Dispose(); }
}
