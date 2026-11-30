using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net.Security;
using System.Reflection;
using Lab1_Sagayda_2_4.Services;

var checks = 0;
void Check(bool ok,string text) { if(!ok) throw new Exception(text); checks++; Console.WriteLine("PASS: " + text); }
var now = DateTimeOffset.UtcNow;
using var rootKey = RSA.Create(2048);
var rootReq = new CertificateRequest("CN=Pin test CA",rootKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
rootReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
rootReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign,true));
using var root = rootReq.CreateSelfSigned(now.AddDays(-2),now.AddYears(1));
using var key = RSA.Create(2048);
using var replacementKey = RSA.Create(2048);
X509Certificate2 Issue(RSA leafKey,DateTimeOffset from,DateTimeOffset to)
{
 var req = new CertificateRequest("CN=localhost",leafKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
 req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
 req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection {new("1.3.6.1.5.5.7.3.1")},true));
 return req.Create(root,from,to,RandomNumberGenerator.GetBytes(16));
}
using var leaf = Issue(key,now.AddMinutes(-1),now.AddDays(1));
using var replacement = Issue(replacementKey,now.AddMinutes(-1),now.AddDays(1));
using var renewal = Issue(key,now.AddMinutes(-1),now.AddDays(2));
using var expired = Issue(key,now.AddDays(-1),now.AddMinutes(-1));
var pin = Convert.ToBase64String(SHA256.HashData(leaf.PublicKey.ExportSubjectPublicKeyInfo()));
using var api = new AuthenticationApi(new Uri("https://localhost:5443"),root.RawData,pin);
var validate = typeof(AuthenticationApi).GetMethod("ValidateCertificate",BindingFlags.Instance|BindingFlags.NonPublic)!;
bool Valid(X509Certificate2? cert,SslPolicyErrors errors) => (bool)validate.Invoke(api,new object?[]{cert,errors})!;
Check(Valid(leaf,SslPolicyErrors.RemoteCertificateChainErrors),"Correct CA and pinned SPKI accepted");
using(var chain = new X509Chain()) {
 chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust; chain.ChainPolicy.CustomTrustStore.Add(root); chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
 Check(chain.Build(replacement),"Replacement certificate is valid under SAME trusted CA");
}
Check(!Valid(replacement,SslPolicyErrors.None),"Different server key rejected despite valid CA");
Check(Valid(renewal,SslPolicyErrors.None),"Renewed certificate with same pinned key accepted");
Check(!Valid(expired,SslPolicyErrors.RemoteCertificateChainErrors),"Expired certificate rejected despite correct pin");
Check(!Valid(leaf,SslPolicyErrors.RemoteCertificateNameMismatch),"Wrong hostname rejected despite correct pin");
Check(!Valid(null,SslPolicyErrors.RemoteCertificateNotAvailable),"Missing certificate rejected");
using var wrongPinApi = new AuthenticationApi(new Uri("https://localhost"),root.RawData,Convert.ToBase64String(new byte[32]));
Check(!(bool)validate.Invoke(wrongPinApi,new object?[]{leaf,SslPolicyErrors.None})!,"Incorrect configured pin fails closed");
try { using var invalid = new AuthenticationApi(new Uri("https://localhost"),root.RawData,Convert.ToBase64String(new byte[2])); throw new Exception("Invalid pin accepted"); }
catch(ArgumentException) { Check(true,"Invalid pin length rejected at startup"); }
using var untrustedKey = RSA.Create(2048);
var untrustedReq = new CertificateRequest("CN=Untrusted",untrustedKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
using var untrusted = untrustedReq.CreateSelfSigned(now.AddMinutes(-1),now.AddDays(1));
Check(!Valid(untrusted,SslPolicyErrors.RemoteCertificateChainErrors),"Untrusted issuer rejected");
Console.WriteLine($"All {checks} pinning checks passed.");
