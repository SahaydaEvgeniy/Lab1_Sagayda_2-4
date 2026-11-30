using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace StudentSyncApi;

public static class DevelopmentCertificates
{
    public static X509Certificate2 LoadOrCreate(string directory)
    {
        Directory.CreateDirectory(directory);
        var passwordFile = Path.Combine(directory, "pfx-password.txt");
        var serverFile = Path.Combine(directory, "server.pfx");
        if (File.Exists(serverFile) && File.Exists(passwordFile))
            return X509CertificateLoader.LoadPkcs12FromFile(serverFile, File.ReadAllText(passwordFile), X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet);

        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        using var caKey = RSA.Create(3072);
        var caRequest = new CertificateRequest("CN=Student Cabinet Local Development CA", caKey,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        caRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        caRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(caRequest.PublicKey, false));
        using var ca = caRequest.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(2));
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, true));
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        names.AddIpAddress(IPAddress.Parse("10.0.2.2"));
        request.CertificateExtensions.Add(names.Build());
        using var issued = request.Create(ca, now.AddMinutes(-5), now.AddYears(1), RandomNumberGenerator.GetBytes(16));
        using var server = issued.CopyWithPrivateKey(key);
        File.WriteAllText(passwordFile, password);
        File.WriteAllBytes(Path.Combine(directory, "ca.pfx"), ca.Export(X509ContentType.Pfx, password));
        File.WriteAllBytes(Path.Combine(directory, "auth-root.cer"), ca.Export(X509ContentType.Cert));
        File.WriteAllBytes(serverFile, server.Export(X509ContentType.Pfx, password));
        return X509CertificateLoader.LoadPkcs12FromFile(serverFile, password, X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet);
    }
}
