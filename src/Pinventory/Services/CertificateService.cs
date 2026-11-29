using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Pinventory.Services;

public record CertificateInfo(string Subject, string Issuer, DateTime NotBefore, DateTime NotAfter, string Thumbprint,
    IReadOnlyList<string> Names, bool SelfSigned)
{
    public bool Expired => NotAfter < DateTime.Now;
    public bool ExpiresSoon => !Expired && NotAfter < DateTime.Now.AddDays(30);
}

/// <summary>
/// Zertifikat für HTTPS: selbst signiert erzeugen, PFX bzw. PEM hochladen, anzeigen, exportieren und entfernen.
/// Abgelegt wird es als <c>certs/pinventory.pfx</c> im Datenordner; der Pfad (und ggf. das Passwort) steht in den Einstellungen.
/// </summary>
public sealed class CertificateService(AppPaths paths, UserSettings settings)
{
    private const string FileName = "pinventory.pfx";

    public string? CertificatePath
    {
        get
        {
            var configured = settings.Get(UserSettings.HttpsCertificate);
            if (string.IsNullOrWhiteSpace(configured)) return null;
            return Path.IsPathRooted(configured) ? configured : Path.Combine(paths.DataDirectory, configured);
        }
    }

    public bool HttpsEnabled => settings.Get(UserSettings.HttpsEnabled, false);
    public int HttpsPort => settings.Get(UserSettings.HttpsPort, UserSettings.DefaultHttpsPort);

    /// <summary>Lädt das eingestellte Zertifikat (mit privatem Schlüssel) oder null.</summary>
    public X509Certificate2? Load() => Load(CertificatePath, settings.Get(UserSettings.HttpsPassword));

    public static X509Certificate2? Load(string? path, string? password)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            var cert = X509CertificateLoader.LoadPkcs12FromFile(path, string.IsNullOrEmpty(password) ? null : password,
                X509KeyStorageFlags.Exportable);
            return cert.HasPrivateKey ? cert : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public CertificateInfo? Current()
    {
        using var cert = Load();
        return cert is null ? null : Describe(cert);
    }

    public static CertificateInfo Describe(X509Certificate2 cert)
    {
        var names = new List<string>();
        foreach (var ext in cert.Extensions)
        {
            if (ext is not X509SubjectAlternativeNameExtension san) continue;
            names.AddRange(san.EnumerateDnsNames());
            names.AddRange(san.EnumerateIPAddresses().Select(ip => ip.ToString()));
        }
        return new CertificateInfo(cert.Subject, cert.Issuer, cert.NotBefore, cert.NotAfter, cert.Thumbprint, names,
            cert.SubjectName.RawData.AsSpan().SequenceEqual(cert.IssuerName.RawData));
    }

    /// <summary>Vorschlag für die Namen im Zertifikat: Rechnername, localhost und die Adressen im Heimnetz.</summary>
    public static List<string> SuggestedNames()
    {
        var names = new List<string> { Dns.GetHostName().ToLowerInvariant(), "localhost" };
        names.AddRange(LabelService.LocalAddresses());
        names.Add("127.0.0.1");
        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Erzeugt ein selbst signiertes Zertifikat (RSA 2048, SHA-256) für die angegebenen Namen bzw. IP-Adressen.</summary>
    public CertificateInfo CreateSelfSigned(IEnumerable<string> names, int years = 5)
    {
        var list = names.Select(n => n.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0) throw new ArgumentException(L("Mindestens ein Name ist nötig."));

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest($"CN={list[0]}, O=Pinventory", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        foreach (var name in list)
        {
            if (IPAddress.TryParse(name, out var ip)) san.AddIpAddress(ip);
            else san.AddDnsName(name);
        }
        request.CertificateExtensions.Add(san.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid("1.3.6.1.5.5.7.3.1")], false)); // Serverauthentifizierung
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(years));
        Store(cert.Export(X509ContentType.Pkcs12), null);
        return Describe(cert);
    }

    /// <summary>Übernimmt eine PFX-/PKCS#12-Datei. Wirft bei falschem Passwort oder fehlendem privaten Schlüssel.</summary>
    public CertificateInfo ImportPfx(byte[] data, string? password)
    {
        X509Certificate2 cert;
        try
        {
            cert = X509CertificateLoader.LoadPkcs12(data, string.IsNullOrEmpty(password) ? null : password, X509KeyStorageFlags.Exportable);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException(L("Die Datei lässt sich nicht öffnen – falsches Passwort oder keine PFX-Datei."));
        }
        using (cert)
        {
            if (!cert.HasPrivateKey) throw new InvalidOperationException(L("Die Datei enthält keinen privaten Schlüssel."));
            // Ohne Passwort neu verpacken – die Datei liegt ohnehin geschützt im Datenordner.
            Store(cert.Export(X509ContentType.Pkcs12), null);
            return Describe(cert);
        }
    }

    /// <summary>Übernimmt Zertifikat und privaten Schlüssel im PEM-Format (z.B. von Let's Encrypt: fullchain.pem + privkey.pem).</summary>
    public CertificateInfo ImportPem(string certificatePem, string keyPem)
    {
        X509Certificate2 cert;
        try
        {
            cert = X509Certificate2.CreateFromPem(certificatePem, keyPem);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException(L("Zertifikat und Schlüssel passen nicht zusammen oder sind kein gültiges PEM."));
        }
        using (cert)
        {
            Store(cert.Export(X509ContentType.Pkcs12), null);
            return Describe(cert);
        }
    }

    /// <summary>Öffentlicher Teil als PEM (.crt) – zum Vertrauen auf Handy oder PC.</summary>
    public string? ExportPublicPem()
    {
        using var cert = Load();
        return cert?.ExportCertificatePem();
    }

    public void Remove()
    {
        if (CertificatePath is { } path && File.Exists(path)) File.Delete(path);
        settings.Set(new Dictionary<string, object?>
        {
            [UserSettings.HttpsCertificate] = null,
            [UserSettings.HttpsPassword] = null,
            [UserSettings.HttpsEnabled] = false,
        });
    }

    private void Store(byte[] pfx, string? password)
    {
        Directory.CreateDirectory(paths.CertificatesDirectory);
        var path = Path.Combine(paths.CertificatesDirectory, FileName);
        File.WriteAllBytes(path, pfx);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        settings.Set(new Dictionary<string, object?>
        {
            [UserSettings.HttpsCertificate] = Path.GetRelativePath(paths.DataDirectory, path).Replace('\\', '/'),
            [UserSettings.HttpsPassword] = password,
        });
    }
}
