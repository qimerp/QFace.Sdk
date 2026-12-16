using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using QFace.Sdk.BlobStorage.Models;
using QFace.Sdk.BlobStorage.Services;
using Xunit;

namespace QFace.Sdk.BlobStorage.Tests;

public sealed class FileUploadServiceSvgRejectionTests
{
    private static readonly byte[] SvgBytes = Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>");

    private static (FileUploadService Service, Mock<IAmazonS3> S3) CreateService()
    {
        var s3 = new Mock<IAmazonS3>();
        var service = new FileUploadService(
            s3.Object,
            Options.Create(new BlobStorageOptions
            {
                Provider = "CloudflareR2",
                Region = "auto",
                ServiceURL = "https://example.r2.cloudflarestorage.com",
                Bucket = new BlobStorageBucketOptions { Name = "qimerp-bucket", CdnBaseDomain = "cdn.example" }
            }),
            NullLogger<FileUploadService>.Instance,
            Mock.Of<IImageResizeService>());
        return (service, s3);
    }

    private static IFormFile CreateFile(string fileName, string contentType)
    {
        var file = new Mock<IFormFile>();
        file.SetupGet(f => f.FileName).Returns(fileName);
        file.SetupGet(f => f.ContentType).Returns(contentType);
        file.SetupGet(f => f.Length).Returns(SvgBytes.Length);
        file.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns<Stream, CancellationToken>((target, ct) => target.WriteAsync(SvgBytes, ct).AsTask());
        return file.Object;
    }

    [Theory]
    [InlineData("avatar.svg", "image/png")]
    [InlineData("avatar.SVG", "application/octet-stream")]
    [InlineData("avatar.svgz", "application/octet-stream")]
    [InlineData("avatar.png", "image/svg+xml")]
    [InlineData("avatar.png", "image/svg+xml; charset=utf-8")]
    public async Task UploadFileAsync_Rejects_Svg_Files_And_ContentTypes(string fileName, string contentType)
    {
        var (service, s3) = CreateService();

        var act = () => service.UploadFileAsync(CreateFile(fileName, contentType), "uploads");

        await act.Should().ThrowAsync<ArgumentException>();
        s3.Verify(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void IsValidFile_Rejects_Svg_Even_When_Listed_In_AllowedExtensions()
    {
        var (service, _) = CreateService();

        service.IsValidFile(CreateFile("logo.svg", "image/svg+xml"), [".svg", ".png"], 1024 * 1024).Should().BeFalse();
        service.IsValidFile(CreateFile("logo.png", "image/svg+xml"), [".png"], 1024 * 1024).Should().BeFalse();
        service.IsValidFile(CreateFile("logo.png", "image/png"), [".png"], 1024 * 1024).Should().BeTrue();
    }

    [Fact]
    public async Task CreatePresignedPutUrlAsync_Rejects_Svg()
    {
        var (service, s3) = CreateService();

        var byMime = () => service.CreatePresignedPutUrlAsync("uploads/file.bin", "image/svg+xml", 128);
        var byExt = () => service.CreatePresignedPutUrlAsync("uploads/file.svg", "image/png", 128);

        await byMime.Should().ThrowAsync<ArgumentException>();
        await byExt.Should().ThrowAsync<ArgumentException>();
        s3.Verify(c => c.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Never);
    }

    [Fact]
    public async Task UploadBase64ImageAsync_Rejects_Svg_DataUri_And_ContentType()
    {
        var (service, s3) = CreateService();
        var dataUri = $"data:image/svg+xml;base64,{Convert.ToBase64String(SvgBytes)}";

        var fromDataUri = () => service.UploadBase64ImageAsync(dataUri, "uploads");
        var fromParam = () => service.UploadBase64ImageAsync(Convert.ToBase64String(SvgBytes), "uploads", "pic", "image/svg+xml");

        await fromDataUri.Should().ThrowAsync<ArgumentException>();
        await fromParam.Should().ThrowAsync<ArgumentException>();
        s3.Verify(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadContent_Stream_And_ProfileVariants_Reject_Svg()
    {
        var (service, s3) = CreateService();

        await ((Func<Task>)(() => service.UploadContentAsync("<svg/>", "uploads/a.svg", "image/svg+xml")))
            .Should().ThrowAsync<ArgumentException>();
        await ((Func<Task>)(() => service.UploadStreamAsync(new MemoryStream(SvgBytes), "uploads/a.svg", "image/png")))
            .Should().ThrowAsync<ArgumentException>();
        await ((Func<Task>)(() => service.UploadProfileImageVariantsAsync(CreateFile("a.svg", "image/svg+xml"), "profiles", "u1")))
            .Should().ThrowAsync<ArgumentException>();

        s3.Verify(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
