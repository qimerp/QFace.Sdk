namespace QFace.Sdk.BlobStorage.Models;

public class FileUploadResponse
{
    /// <summary>Stable object key. Store this, not a URL, and resolve it with <c>IFileUploadService.ResolveUrlAsync</c> at read time.</summary>
    public string Key { get; set; } = string.Empty;

    public string SaveUrl { get; set; } = string.Empty;

    /// <summary>Short-lived presigned link; never persist it.</summary>
    public string Url { get; set; } = string.Empty;
}
