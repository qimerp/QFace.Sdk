namespace QFace.Sdk.Temporal.Options;

public sealed class TemporalTlsOptions
{
    /// <summary>PEM-encoded root CA, for a server certificate outside the system trust store.</summary>
    public string? ServerRootCaCert { get; set; }

    /// <summary>SNI override; null uses the host portion of TemporalOptions.Address.</summary>
    public string? Domain { get; set; }

    /// <summary>PEM-encoded client certificate for mTLS.</summary>
    public string? ClientCert { get; set; }

    /// <summary>PEM-encoded mTLS private key; must be set together with ClientCert.</summary>
    public string? ClientPrivateKey { get; set; }
}
