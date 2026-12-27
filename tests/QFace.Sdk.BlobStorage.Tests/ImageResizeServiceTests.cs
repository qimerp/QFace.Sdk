using System.Buffers.Binary;
using Amazon.S3;
using Amazon.S3.Model;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using QFace.Sdk.BlobStorage.Models;
using QFace.Sdk.BlobStorage.Services;
using SkiaSharp;
using Xunit;

namespace QFace.Sdk.BlobStorage.Tests;

public sealed class ImageResizeServiceTests
{
    private readonly ImageResizeService _service = new(NullLogger<ImageResizeService>.Instance);

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, 1200, 800, 256, 171)]
    [InlineData(SKEncodedImageFormat.Png, 800, 1200, 171, 256)]
    [InlineData(SKEncodedImageFormat.Webp, 64, 32, 256, 128)]
    public async Task ResizeToWebP_Fits_The_Box_And_Keeps_The_Shape(
        SKEncodedImageFormat format, int width, int height, int expectedWidth, int expectedHeight)
    {
        using var source = new MemoryStream(Picture(width, height, format, (_, _) => new SKColor(200, 60, 30)));

        var resized = await _service.ResizeToWebPAsync(source, 256, 256);

        using var codec = SKCodec.Create(new MemoryStream(resized));
        codec.EncodedFormat.Should().Be(SKEncodedImageFormat.Webp);
        (codec.Info.Width, codec.Info.Height).Should().Be((expectedWidth, expectedHeight));
        using var bitmap = SKBitmap.Decode(resized);
        var centre = bitmap.GetPixel(expectedWidth / 2, expectedHeight / 2);
        ((int)centre.Red).Should().BeCloseTo(200, 6);
        ((int)centre.Green).Should().BeCloseTo(60, 6);
        ((int)centre.Blue).Should().BeCloseTo(30, 6);
    }

    [Fact]
    public async Task ResizeToWebP_Averages_Fine_Detail_Instead_Of_Skipping_It()
    {
        // One white line in every eight averages to 32 everywhere; a filter that skips pixels returns black and white bands.
        using var source = new MemoryStream(Picture(2000, 2000, SKEncodedImageFormat.Png,
            (x, _) => x % 8 == 0 ? SKColors.White : SKColors.Black));

        var resized = await _service.ResizeToWebPAsync(source, 48, 48);

        using var bitmap = SKBitmap.Decode(resized);
        var levels = bitmap.Pixels.Select(pixel => (int)pixel.Green).ToList();
        levels.Min().Should().BeGreaterThan(15);
        levels.Max().Should().BeLessThan(50);
    }

    [Fact]
    public async Task ResizeToWebP_Smooths_Edges_When_Enlarging()
    {
        using var source = new MemoryStream(Picture(32, 32, SKEncodedImageFormat.Png,
            (x, _) => x < 16 ? SKColors.Black : SKColors.White));

        var resized = await _service.ResizeToWebPAsync(source, 256, 256);

        using var bitmap = SKBitmap.Decode(resized);
        Enumerable.Range(0, bitmap.Width).Count(x => bitmap.GetPixel(x, 128).Green is > 40 and < 215)
            .Should().BeGreaterThan(3);
    }

    [Fact]
    public async Task ResizeToWebP_Refuses_A_File_That_Is_Not_A_Picture()
    {
        using var source = new MemoryStream("not a picture"u8.ToArray());

        var act = () => _service.ResizeToWebPAsync(source, 48, 48);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(5000, 5000, true)]
    [InlineData(5000, 5001, false)]
    [InlineData(65000, 65000, false)]
    public async Task ResizeToWebP_Refuses_A_Picture_That_Claims_Too_Many_Pixels(int width, int height, bool accepted)
    {
        using var source = new MemoryStream(JpegClaiming(width, height));

        var act = () => _service.ResizeToWebPAsync(source, 48, 48);

        if (accepted)
            await act.Should().NotThrowAsync();
        else
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The picture is too large*");
    }

    [Fact]
    public async Task UploadProfileImageVariants_Stores_Nothing_When_The_Picture_Is_Too_Large()
    {
        var storage = new Mock<IAmazonS3>();
        var uploads = new FileUploadService(
            storage.Object,
            Options.Create(new BlobStorageOptions
            {
                Provider = "CloudflareR2",
                Region = "auto",
                ServiceURL = "https://example.r2.cloudflarestorage.com",
                Bucket = new BlobStorageBucketOptions { Name = "qimerp-bucket", CdnBaseDomain = "cdn.example" }
            }),
            NullLogger<FileUploadService>.Instance,
            _service);
        var bytes = JpegClaiming(5000, 5001);
        var file = new Mock<IFormFile>();
        file.SetupGet(f => f.FileName).Returns("photo.jpg");
        file.SetupGet(f => f.ContentType).Returns("image/jpeg");
        file.SetupGet(f => f.Length).Returns(bytes.Length);
        file.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns<Stream, CancellationToken>((target, ct) => target.WriteAsync(bytes, ct).AsTask());

        var act = () => uploads.UploadProfileImageVariantsAsync(file.Object, "profiles", "u1");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The picture is too large*");
        storage.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static byte[] JpegClaiming(int width, int height)
    {
        var jpeg = Picture(64, 64, SKEncodedImageFormat.Jpeg, (_, _) => SKColors.Gray);
        var frame = jpeg.AsSpan().IndexOf(new byte[] { 0xFF, 0xC0 });
        BinaryPrimitives.WriteUInt16BigEndian(jpeg.AsSpan(frame + 5), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(jpeg.AsSpan(frame + 7), (ushort)width);
        return jpeg;
    }

    private static byte[] Picture(int width, int height, SKEncodedImageFormat format, Func<int, int, SKColor> colour)
    {
        using var bitmap = new SKBitmap(width, height);
        var pixels = new SKColor[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = colour(x, y);
        bitmap.Pixels = pixels;
        using var data = bitmap.Encode(format, 95);
        return data.ToArray();
    }
}
