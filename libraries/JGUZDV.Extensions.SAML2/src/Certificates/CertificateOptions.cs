namespace JGUZDV.Extensions.SAML2.Certificates;

/// <summary>
/// Options for certifcate managers.
/// </summary>
public class CertificateOptions
{
    /// <summary>
    /// Gets or sets the path to the certificates.
    /// </summary>
    public required string CertificatesPath { get; set; }

    /// <summary>
    /// Gets or sets the password used to access the certificates.
    /// </summary>
    public string? CertificatePassword { get; set; }

    /// <summary>
    /// Gets or sets the time before certificate expiration when renewal is triggered.
    /// </summary>
    /// <remarks>The default value is 15 days.</remarks>
    public TimeSpan CertificateRenewThreshold { get; set; } = TimeSpan.FromDays(15);
}
