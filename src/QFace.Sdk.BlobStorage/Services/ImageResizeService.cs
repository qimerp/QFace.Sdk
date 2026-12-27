using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace QFace.Sdk.BlobStorage.Services;

public sealed class ImageResizeService : IImageResizeService
{
    /// <summary>The largest width × height that is decoded.</summary>
    public const long MaxSourcePixels = 25_000_000;

    // A cubic filter skips source pixels when shrinking, so small copies need mipmaps.
    private static readonly SKSamplingOptions Shrink = new(SKFilterMode.Linear, SKMipmapMode.Nearest);
    private static readonly SKSamplingOptions Enlarge = new(SKCubicResampler.Mitchell);

    private readonly ILogger<ImageResizeService> _logger;

    public ImageResizeService(ILogger<ImageResizeService> logger)
    {
        _logger = logger;
    }

    public Task<byte[]> ResizeToWebPAsync(
        Stream imageStream,
        int width,
        int height,
        int quality = 85,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var sourceBitmap = Decode(imageStream);
            if (sourceBitmap is null)
            {
                _logger.LogError("The picture could not be decoded — the stream may not be a supported image format");
                throw new InvalidOperationException("Failed to decode image: unsupported format or corrupt data.");
            }

            var scaleX = (float)width / sourceBitmap.Width;
            var scaleY = (float)height / sourceBitmap.Height;
            var scale = Math.Min(scaleX, scaleY);

            var targetWidth = (int)Math.Round(sourceBitmap.Width * scale);
            var targetHeight = (int)Math.Round(sourceBitmap.Height * scale);

            using var resizedBitmap = sourceBitmap.Resize(
                new SKImageInfo(targetWidth, targetHeight),
                scale < 1f ? Shrink : Enlarge);

            if (resizedBitmap is null)
            {
                _logger.LogError("SKBitmap.Resize returned null for target size {W}x{H}", targetWidth, targetHeight);
                throw new InvalidOperationException("Failed to resize image.");
            }

            using var image = SKImage.FromBitmap(resizedBitmap);
            using var data = image.Encode(SKEncodedImageFormat.Webp, quality);

            return Task.FromResult(data.ToArray());
        }
        catch (Exception ex) when (ex is not InvalidOperationException && ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unexpected error resizing image to {W}x{H}", width, height);
            throw;
        }
    }

    private SKBitmap? Decode(Stream imageStream)
    {
        using var codec = SKCodec.Create(imageStream);
        if (codec is null)
            return null;

        if ((long)codec.Info.Width * codec.Info.Height > MaxSourcePixels)
        {
            _logger.LogWarning("Refused to decode a {W}x{H} picture: the limit is {MaxPixels} pixels",
                codec.Info.Width, codec.Info.Height, MaxSourcePixels);
            throw new InvalidOperationException($"The picture is too large. Use one with at most {MaxSourcePixels / 1_000_000} million pixels.");
        }

        return SKBitmap.Decode(codec);
    }
}
