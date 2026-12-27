using System.Runtime.ExceptionServices;
using System.Text;
using Amazon.S3.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace QFace.Sdk.BlobStorage.Services;

public class FileUploadService : IFileUploadService
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly string _region;
    private readonly ILogger<FileUploadService> _logger;
    private readonly BlobStorageOptions _options;
    private readonly IImageResizeService _imageResizeService;

    public FileUploadService(
        IAmazonS3 s3Client,
        IOptions<BlobStorageOptions> options,
        ILogger<FileUploadService> logger,
        IImageResizeService imageResizeService)
    {
        _s3Client = s3Client;
        _options = options.Value;
        _bucketName = _options.Bucket?.Name ??
                      throw new ArgumentException("Bucket Name configuration is missing");

        _region = _options.Region ?? "nyc3";

        _logger = logger;
        _imageResizeService = imageResizeService;

        _logger.LogInformation("Initialized S3FileUploadService for provider {Provider}, region {Region}", _options.Provider, _region);
    }

    /// <summary>Object keys carry tenant, record and file names, so logs name a key only by this hash.</summary>
    private static string KeyRef(string s3Key) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(s3Key)))[..12].ToLowerInvariant();

    private static string KeyRefOrNone(string? s3Key) => s3Key is null ? "none" : KeyRef(s3Key);

    /// <summary>S3 and URI messages can carry keys and signed URLs, so a failure leaves this class only as its type and stack trace.</summary>
    private static Exception TypeOnly(Exception ex) =>
        ExceptionDispatchInfo.SetRemoteStackTrace(new Exception(ex.GetType().FullName), ex.StackTrace ?? string.Empty);

    private bool SupportsCannedAcl()
    {
        var provider = _options.Provider ?? "";
        // DigitalOcean, Wasabi and Backblaze support ACLs; MinIO, Generic, AWS and R2 do not.
        return !provider.Equals("MinIO", StringComparison.OrdinalIgnoreCase) &&
               !provider.Equals("Generic", StringComparison.OrdinalIgnoreCase) &&
               !provider.Equals("CloudflareR2", StringComparison.OrdinalIgnoreCase) &&
               !provider.Equals("Cloudflare", StringComparison.OrdinalIgnoreCase) &&
               !provider.Equals("AWS", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSvg(string? fileNameOrKey, string? contentType)
    {
        if (!string.IsNullOrWhiteSpace(contentType))
        {
            var mediaType = contentType.Split(';', 2)[0].Trim();
            if (mediaType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        if (!string.IsNullOrWhiteSpace(fileNameOrKey))
        {
            var ext = Path.GetExtension(fileNameOrKey.Trim());
            if (ext.Equals(".svg", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".svgz", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void RejectSvg(string? fileNameOrKey, string? contentType, string paramName)
    {
        if (IsSvg(fileNameOrKey, contentType))
            throw new ArgumentException("SVG uploads are not allowed.", paramName);
    }

    public async Task<FileUploadResponse> UploadFileAsync(IFormFile file, string folder, string fileName = null, bool isPublic = false)
    {
        if (file == null || file.Length == 0)
        {
            throw new ArgumentException("File is empty or null", nameof(file));
        }

        RejectSvg(file.FileName, file.ContentType, nameof(file));
        RejectSvg(fileName, null, nameof(fileName));

        string? s3Key = null;
        try
        {
            fileName = string.IsNullOrEmpty(fileName) ? $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}" :
                $"{fileName}{Path.GetExtension(file.FileName)}";

            s3Key = string.IsNullOrEmpty(folder) ? fileName : $"{folder.TrimEnd('/')}/{fileName}";

            _logger.LogInformation("Attempting to upload file to S3, key ref {KeyRef}", KeyRef(s3Key));

            using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream);
            memoryStream.Position = 0;

            await UploadObjectAsync(memoryStream, s3Key, file.ContentType ?? "application/octet-stream", isPublic);

            _logger.LogInformation("Successfully uploaded file to S3, key ref {KeyRef}", KeyRef(s3Key));


            return await ToResponseAsync(s3Key);
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "AWS S3 Error uploading file to S3. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}",
                ex.StatusCode, ex.ErrorCode);
            throw new Exception("Error uploading file to S3", TypeOnly(ex));
        }

        catch (Exception ex)
        {
            _logger.LogError("Unexpected error uploading file to S3 ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw;
        }
    }

    public async Task DeleteFileAsync(string fileUrl)
    {
        if (string.IsNullOrEmpty(fileUrl))
        {
            throw new ArgumentException("File URL cannot be null or empty", nameof(fileUrl));
        }

        string? s3Key = null;
        try
        {
            s3Key = ExtractS3KeyFromUrl(fileUrl);

            var deleteObjectRequest = new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = s3Key
            };

            await _s3Client.DeleteObjectAsync(deleteObjectRequest);
            _logger.LogInformation("Successfully deleted file from S3, key ref {KeyRef}", KeyRef(s3Key));
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError("AWS S3 Error deleting file from S3 ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw new Exception("Error deleting file from S3", TypeOnly(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError("Unexpected error deleting file from S3 ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw;
        }
    }

    public bool IsValidFile(IFormFile file, string[] allowedExtensions, long maxSizeInBytes)
    {
        if (file == null || file.Length == 0)
        {
            return false;
        }

        if (file.Length > maxSizeInBytes)
        {
            return false;
        }

        if (IsSvg(file.FileName, file.ContentType))
        {
            return false;
        }

        var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
        foreach (var extension in allowedExtensions)
        {
            if (fileExtension.Equals(extension, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    // SigV4 links cannot outlive seven days; asking for longer makes AWSSDK fall back to SigV2, which R2 rejects.
    public const int MaxPresignMinutes = 7 * 24 * 60 - 60;

    public Task<string> GetPreSignedUrlAsync(string fileKey, int expirationMinutes = 15)
    {
        string? s3Key = null;
        try
        {
            s3Key = ExtractS3KeyFromUrl(fileKey);


            // R2 rejects SigV2; force V4 immediately before signing (custom ServiceURL endpoints).
            Amazon.AWSConfigsS3.UseSignatureVersion4 = true;

            var request = new GetPreSignedUrlRequest
            {
                BucketName = _bucketName,
                Key = s3Key,
                Expires = DateTime.UtcNow.AddMinutes(Math.Min(expirationMinutes, MaxPresignMinutes)),
                Protocol = Protocol.HTTPS,
                Verb = HttpVerb.GET
            };

            var url = _s3Client.GetPreSignedURL(request);
            _logger.LogInformation("Generated pre-signed URL, key ref {KeyRef}", KeyRef(s3Key));

            return Task.FromResult(FixDoubledBucketHost(url));
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError("AWS S3 Error getting pre-signed URL ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw new Exception("Error getting pre-signed URL", TypeOnly(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError("Unexpected error getting pre-signed URL ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw;
        }
    }

    public Task<PresignedPutUrlResult> CreatePresignedPutUrlAsync(
        string key,
        string contentType,
        long contentLength,
        int expirationMinutes = 15)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Key cannot be null or empty", nameof(key));
        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("Content type cannot be null or empty", nameof(contentType));
        if (contentLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(contentLength), "Content length must be greater than zero");

        RejectSvg(key, contentType, nameof(contentType));

        var s3Key = key.TrimStart('/');
        try
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = _bucketName,
                Key = s3Key,
                Expires = DateTime.UtcNow.AddMinutes(Math.Min(expirationMinutes, MaxPresignMinutes)),
                Protocol = Protocol.HTTPS,
                Verb = HttpVerb.PUT,
                ContentType = contentType
            };
            request.Headers.ContentLength = contentLength;

            var putUrl = FixDoubledBucketHost(_s3Client.GetPreSignedURL(request));
            _logger.LogInformation("Generated presigned PUT URL, key ref {KeyRef}", KeyRef(s3Key));

            return Task.FromResult(new PresignedPutUrlResult
            {
                PutUrl = putUrl,
                PublicUrl = GetCdnUrl(s3Key),
                Key = s3Key
            });
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError("AWS S3 Error creating presigned PUT URL ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRef(s3Key));
            throw new Exception("Error creating presigned PUT URL", TypeOnly(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError("Unexpected error creating presigned PUT URL ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRef(s3Key));
            throw;
        }
    }

    private string FixDoubledBucketHost(string url)
    {
        if (url.Contains($"{_bucketName}.{_bucketName}."))
        {
            _logger.LogInformation("Fixed a pre-signed URL with a doubled bucket name");
            return url.Replace($"{_bucketName}.{_bucketName}.", $"{_bucketName}.");
        }

        return url;
    }

    public string GetCdnUrl(string s3Key) => BlobCdnUrl.FromKey(_options, s3Key);

    private async Task<FileUploadResponse> ToResponseAsync(string s3Key) => new()
    {
        Key = s3Key,
        SaveUrl = GetCdnUrl(s3Key),
        Url = await GetPreSignedUrlAsync(s3Key, 60)
    };

    private string ExtractS3KeyFromUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            throw new ArgumentException("URL cannot be null or empty", nameof(url));
        }

        if (!url.StartsWith("http"))
        {
            return url;
        }

        try
        {
            var uri = new Uri(url);

            var path = uri.AbsolutePath.TrimStart('/');

            return path;
        }
        catch (Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "Error extracting S3 key from a URL");
            throw new ArgumentException("Invalid URL format", nameof(url), TypeOnly(ex));
        }
    }

    public async Task<FileUploadResponse> UploadBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null, bool isPublic = false)
    {
        if (string.IsNullOrEmpty(base64Image))
        {
            throw new ArgumentException("Base64 image string is empty or null", nameof(base64Image));
        }

        string? s3Key = null;
        try
        {
            string base64Data = base64Image;
            string extractedContentType = null;

            if (base64Image.Contains(","))
            {
                var parts = base64Image.Split(',');
                if (parts.Length > 1)
                {
                    base64Data = parts[1];

                    if (parts[0].Contains("data:") && parts[0].Contains(";base64"))
                    {
                        extractedContentType = parts[0].Substring(5, parts[0].IndexOf(";") - 5);
                        _logger.LogInformation("Extracted content type from data URI: {ContentType}", extractedContentType);
                    }
                }
            }

            if (string.IsNullOrEmpty(contentType) && !string.IsNullOrEmpty(extractedContentType))
            {
                contentType = extractedContentType;
            }

            if (string.IsNullOrEmpty(contentType))
            {
                contentType = "image/jpeg";
                _logger.LogInformation("No content type provided, defaulting to: {ContentType}", contentType);
            }

            RejectSvg(fileName, contentType, nameof(contentType));

            string extension = DetermineFileExtension(contentType);

            fileName = string.IsNullOrEmpty(fileName)
                ? $"{Guid.NewGuid()}{extension}"
                : $"{fileName}{extension}";

            s3Key = string.IsNullOrEmpty(folder) ? fileName : $"{folder.TrimEnd('/')}/{fileName}";

            _logger.LogInformation("Attempting to upload Base64 image to S3, key ref {KeyRef}", KeyRef(s3Key));

            byte[] imageBytes;
            try
            {
                imageBytes = Convert.FromBase64String(base64Data);
                _logger.LogInformation("Successfully converted Base64 string to byte array, size: {Size} bytes", imageBytes.Length);
            }
            catch (FormatException ex)
            {
                _logger.LogError(TypeOnly(ex), "Invalid Base64 string format");
                throw new ArgumentException("Invalid Base64 string format", nameof(base64Image), TypeOnly(ex));
            }

            using var memoryStream = new MemoryStream(imageBytes);

            await UploadObjectAsync(memoryStream, s3Key, contentType, isPublic);

            _logger.LogInformation("Successfully uploaded Base64 image to S3, key ref {KeyRef}", KeyRef(s3Key));

            return await ToResponseAsync(s3Key);
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "AWS S3 Error uploading Base64 image to S3. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}",
                ex.StatusCode, ex.ErrorCode);
            throw new Exception("Error uploading Base64 image to S3", TypeOnly(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError("Unexpected error uploading Base64 image to S3 ({ExceptionType}), key ref {KeyRef}",
                ex.GetType().Name, KeyRefOrNone(s3Key));
            throw;
        }
    }

    private string DetermineFileExtension(string contentType)
    {
        string extension = ".jpg";
        switch (contentType.ToLower())
        {
            case "image/png":
                extension = ".png";
                break;
            case "image/gif":
                extension = ".gif";
                break;
            case "image/bmp":
                extension = ".bmp";
                break;
            case "image/webp":
                extension = ".webp";
                break;
            case "image/svg+xml":
                throw new ArgumentException("SVG uploads are not allowed.", nameof(contentType));
            case "image/jpeg":
            case "image/jpg":
                extension = ".jpg";
                break;
        }
        _logger.LogInformation("Determined file extension for content type {ContentType}: {Extension}", contentType, extension);
        return extension;
    }

    public async Task<FileUploadResponse> UploadPublicFileAsync(IFormFile file, string folder, string fileName = null)
    {
        return await UploadFileAsync(file, folder, fileName, isPublic: true);
    }

    public async Task<FileUploadResponse> UploadPublicBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null)
    {
        return await UploadBase64ImageAsync(base64Image, folder, fileName, contentType, isPublic: true);
    }

    public async Task<FileUploadResponse> UploadPrivateFileAsync(IFormFile file, string folder, string fileName = null)
    {
        return await UploadFileAsync(file, folder, fileName, isPublic: false);
    }

    public async Task<FileUploadResponse> UploadPrivateBase64ImageAsync(string base64Image, string folder, string fileName = null, string contentType = null)
    {
        return await UploadBase64ImageAsync(base64Image, folder, fileName, contentType, isPublic: false);
    }

    public async Task<string?> GetObjectContentAsync(string s3Key, CancellationToken cancellationToken = default)
    {
        var bytes = await GetObjectBytesAsync(s3Key, cancellationToken);
        if (bytes is null)
        {
            return null;
        }

        return Encoding.UTF8.GetString(bytes);
    }

    public async Task<byte[]?> GetObjectBytesAsync(string s3Key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(s3Key))
            throw new ArgumentException("S3 key cannot be null or empty", nameof(s3Key));

        try
        {
            var request = new GetObjectRequest
            {
                BucketName = _bucketName,
                Key = s3Key
            };
            using var response = await _s3Client.GetObjectAsync(request, cancellationToken);
            using var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream, cancellationToken);
            return memoryStream.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound ||
                                           ex.StatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            // AWS returns 404 for NoSuchKey; MinIO may return 400 for non-existent objects
            _logger.LogDebug("Object not found, key ref {KeyRef} (StatusCode: {StatusCode})", KeyRef(s3Key), ex.StatusCode);
            return null;
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "S3 error getting object, key ref {KeyRef}. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}", KeyRef(s3Key), ex.StatusCode, ex.ErrorCode);
            throw;
        }
    }

    public async Task UploadContentAsync(string content, string s3Key, string contentType = "text/html", CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(s3Key))
            throw new ArgumentException("S3 key cannot be null or empty", nameof(s3Key));

        RejectSvg(s3Key, contentType, nameof(contentType));

        try
        {
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = s3Key,
                ContentBody = content,
                ContentType = contentType
            };
            await _s3Client.PutObjectAsync(request, cancellationToken);
            _logger.LogInformation("Uploaded content to S3, key ref {KeyRef}", KeyRef(s3Key));
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "S3 error uploading content, key ref {KeyRef}. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}", KeyRef(s3Key), ex.StatusCode, ex.ErrorCode);
            throw;
        }
    }

    public async Task UploadStreamAsync(Stream stream, string s3Key, string contentType, CancellationToken cancellationToken = default)
    {
        if (stream == null)
            throw new ArgumentException("Stream cannot be null", nameof(stream));
        if (string.IsNullOrEmpty(s3Key))
            throw new ArgumentException("S3 key cannot be null or empty", nameof(s3Key));

        RejectSvg(s3Key, contentType, nameof(contentType));

        try
        {
            _logger.LogInformation("Attempting to stream-upload to S3, key ref {KeyRef}", KeyRef(s3Key));

            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            buffer.Position = 0;

            await UploadObjectAsync(buffer, s3Key, contentType, isPublic: false, cancellationToken);

            _logger.LogInformation("Successfully streamed upload to S3, key ref {KeyRef}", KeyRef(s3Key));
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(TypeOnly(ex), "S3 error streaming upload, key ref {KeyRef}. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}", KeyRef(s3Key), ex.StatusCode, ex.ErrorCode);
            throw;
        }
    }

    public async Task<ProfileImageVariants> UploadProfileImageVariantsAsync(
        IFormFile file,
        string folder,
        string baseFileName,
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
            throw new ArgumentException("File is empty or null", nameof(file));

        RejectSvg(file.FileName, file.ContentType, nameof(file));
        RejectSvg(baseFileName, null, nameof(baseFileName));

        byte[] sourceBytes;
        using (var readStream = new MemoryStream())
        {
            await file.CopyToAsync(readStream, cancellationToken);
            sourceBytes = readStream.ToArray();
        }

        var extension = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(extension)) extension = "jpg";

        var variants = new[]
        {
            (name: "thumb", width: 48,  height: 48),
            (name: "sm",    width: 96,  height: 96),
            (name: "md",    width: 256, height: 256),
            (name: "lg",    width: 512, height: 512),
        };

        // Every copy is made before anything is stored, so a refused picture leaves no file behind.
        var copies = new List<(string name, byte[] bytes)>();
        foreach (var v in variants)
        {
            using var srcStream = new MemoryStream(sourceBytes);
            copies.Add((v.name, await _imageResizeService.ResizeToWebPAsync(srcStream, v.width, v.height, 85, cancellationToken)));
        }

        var variantTasks = copies.Select(async copy =>
        {
            var s3Key = $"{folder.TrimEnd('/')}/{baseFileName}_{copy.name}.webp";
            var cdnUrl = await UploadBytesPublicAsync(copy.bytes, s3Key, "image/webp", cancellationToken);
            return (copy.name, cdnUrl);
        }).ToList();

        var originalKey = $"{folder.TrimEnd('/')}/{baseFileName}_original.{extension}";
        var originalTask = UploadBytesPublicAsync(sourceBytes, originalKey, file.ContentType ?? "application/octet-stream", cancellationToken);

        await Task.WhenAll(variantTasks.Concat(new[] { originalTask.ContinueWith(_ => ("original", _.Result), cancellationToken) }));

        var variantResults = await Task.WhenAll(variantTasks);
        var originalUrl = await originalTask;

        var dict = variantResults.ToDictionary(r => r.name, r => r.cdnUrl);

        return new ProfileImageVariants
        {
            Thumb = dict.GetValueOrDefault("thumb"),
            Sm = dict.GetValueOrDefault("sm"),
            Md = dict.GetValueOrDefault("md"),
            Lg = dict.GetValueOrDefault("lg"),
            Original = originalUrl,
        };
    }

    private async Task<string> UploadBytesPublicAsync(byte[] bytes, string s3Key, string contentType, CancellationToken cancellationToken)
    {
        using var memoryStream = new MemoryStream(bytes);

        await UploadObjectAsync(memoryStream, s3Key, contentType, isPublic: false, cancellationToken);

        _logger.LogInformation("Uploaded variant to S3, key ref {KeyRef}", KeyRef(s3Key));

        var expiryMinutes = _options.UrlExpirationMinutes > 0 ? _options.UrlExpirationMinutes : 43200;
        return (await GetPreSignedUrlAsync(s3Key, expiryMinutes));
    }

    private async Task UploadObjectAsync(Stream stream, string s3Key, string contentType, bool isPublic, CancellationToken cancellationToken = default)
    {
        var putRequest = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = s3Key,
            InputStream = stream,
            ContentType = contentType,
            // R2 and other S3-compatible stores reject SigV4 streaming uploads.
            UseChunkEncoding = false
        };
        if (SupportsCannedAcl())
        {
            putRequest.CannedACL = isPublic ? S3CannedACL.PublicRead : S3CannedACL.Private;
        }
        await _s3Client.PutObjectAsync(putRequest, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListObjectKeysAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var keys = new List<string>();
        var normalizedPrefix = string.IsNullOrEmpty(prefix) ? "" : prefix.TrimEnd('/') + "/";
        var request = new ListObjectsV2Request
        {
            BucketName = _bucketName,
            Prefix = normalizedPrefix
        };

        ListObjectsV2Response response;
        do
        {
            response = await _s3Client.ListObjectsV2Async(request, cancellationToken);

            keys.AddRange(response.S3Objects.Select(o => o.Key));

            request.ContinuationToken = response.NextContinuationToken;
        } while (response.IsTruncated);

        return keys;
    }
}