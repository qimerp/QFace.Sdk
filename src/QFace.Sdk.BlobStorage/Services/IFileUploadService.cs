using Microsoft.AspNetCore.Http;
using QFace.Sdk.BlobStorage.Models;

namespace QFace.Sdk.BlobStorage.Services;

public interface IFileUploadService
{
    /// <summary>A unique name is generated when fileName is not provided.</summary>
    Task<FileUploadResponse> UploadFileAsync(IFormFile file, string folder, string fileName = null, bool isPublic = false);
        
    Task DeleteFileAsync(string fileUrl);
        
    bool IsValidFile(IFormFile file, string[] allowedExtensions, long maxSizeInBytes);
        
    Task<string> GetPreSignedUrlAsync(string fileKey, int expirationMinutes = 15);

    /// <summary>Creates a browser-direct presigned PUT URL. Content-Type and Content-Length are signed; the client must send the same headers when uploading.</summary>
    Task<PresignedPutUrlResult> CreatePresignedPutUrlAsync(
        string key,
        string contentType,
        long contentLength,
        int expirationMinutes = 15);
        
    string GetCdnUrl(string s3Key);

    /// <summary>Returns null for an empty key. Public files resolve to the CDN URL, private files to a presigned GET link.</summary>
    async Task<string?> ResolveUrlAsync(string? fileKey, bool isPublic = false, int expirationMinutes = 15)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            return null;

        return isPublic ? GetCdnUrl(fileKey) : await GetPreSignedUrlAsync(fileKey, expirationMinutes);
    }
    
    /// <summary>Accepts Base64 with or without a data URI prefix.</summary>
    Task<FileUploadResponse> UploadBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null, bool isPublic = false);
    
    Task<FileUploadResponse> UploadPublicFileAsync(IFormFile file, string folder, string fileName = null);
    
    Task<FileUploadResponse> UploadPublicBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null);
    
    Task<FileUploadResponse> UploadPrivateFileAsync(IFormFile file, string folder, string fileName = null);
    
    Task<FileUploadResponse> UploadPrivateBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null);

    /// <summary>Returns null if the object is not found.</summary>
    Task<string?> GetObjectContentAsync(string s3Key, CancellationToken cancellationToken = default);

    /// <summary>Returns null if the object is not found.</summary>
    Task<byte[]?> GetObjectBytesAsync(string s3Key, CancellationToken cancellationToken = default);

    Task UploadContentAsync(string content, string s3Key, string contentType = "text/html", CancellationToken cancellationToken = default);

    /// <summary>Streams to storage without buffering into memory.</summary>
    Task UploadStreamAsync(Stream stream, string s3Key, string contentType, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListObjectKeysAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>Uploads the source <paramref name="file"/> as five public S3 objects: original + four WebP variants (thumb 48, sm 96, md 256, lg 512). Returns CDN URLs for all variants.</summary>
    Task<ProfileImageVariants> UploadProfileImageVariantsAsync(
        IFormFile file,
        string folder,
        string baseFileName,
        CancellationToken cancellationToken = default);
}