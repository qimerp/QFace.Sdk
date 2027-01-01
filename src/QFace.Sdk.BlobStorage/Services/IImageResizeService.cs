namespace QFace.Sdk.BlobStorage.Services;

public interface IImageResizeService
{
    /// <summary>Decodes <paramref name="imageStream"/>, scales to fit within <paramref name="width"/>×<paramref name="height"/> (maintains aspect ratio), and returns the result encoded as WebP at the given quality.</summary>
    /// <exception cref="InvalidOperationException">The stream is not a readable picture, or it has more than <see cref="ImageResizeService.MaxSourcePixels"/> pixels.</exception>
    Task<byte[]> ResizeToWebPAsync(
        Stream imageStream,
        int width,
        int height,
        int quality = 85,
        CancellationToken cancellationToken = default);
}
