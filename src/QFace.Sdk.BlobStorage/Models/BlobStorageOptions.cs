namespace QFace.Sdk.BlobStorage.Models;

public class BlobStorageOptions
{
    public string Provider { get; set; } = "DigitalOcean";

    public int UrlExpirationMinutes { get; set; }

    public string ServiceURL { get; set; }

    public string Region { get; set; } = "nyc3";

    public bool ForcePathStyle { get; set; } = false;

    public BlobStorageCredentials Credentials { get; set; } = new();

    public BlobStorageBucketOptions Bucket { get; set; } = new();

    public TemplateStorage TemplateStorage { get; set; } = new();

}

public class BlobStorageCredentials
{
    public string AccessKey { get; set; }

    public string SecretKey { get; set; }
}

public class BlobStorageBucketOptions
{
    public string Name { get; set; }

    public string CdnBaseDomain { get; set; } = "cdn.digitaloceanspaces.com";
}
public class TemplateStorage
{
    public string Prefix { get; set; } = null!;
    public int CacheMinutes { get; set; } = 60;
}
public enum S3Provider
{
    AWS,

    CloudflareR2,

    DigitalOcean,

    Backblaze,

    Wasabi,

    MinIO,

    Generic
}