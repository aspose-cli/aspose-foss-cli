using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>Certificates made when a test runs, so that no key lives in the repository.</summary>
public static class Certificates
{
    /// <summary>A self-signed certificate with its RSA key as the bytes of a PKCS #12 file, protected by the password when one is given.</summary>
    public static byte[] Pfx(string? password)
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test Signer", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.Export(X509ContentType.Pkcs12, password);
    }
}
