using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using QFace.Sdk.BlobStorage.Services;
using QimErp.Shared.Common.Features.Files;
using QimErp.Shared.Common.Tests.Logging;
using Xunit;

namespace QimErp.Shared.Common.Tests.Features;

public sealed class UploadFileHandlerTests
{
    [Fact]
    public async Task Handle_OnUploadFailure_ReturnsSafeFixedErrorAndLogsExceptionServerSide()
    {
        var secretError = "S3 bucket arn:aws:s3:::internal-prod-bucket denied with secret-key-xyz";
        var uploadService = new Mock<IFileUploadService>();
        uploadService
            .Setup(s => s.UploadPublicFileAsync(It.IsAny<IFormFile>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException(secretError));

        var file = new Mock<IFormFile>();
        file.SetupGet(f => f.FileName).Returns("avatar.png");
        file.SetupGet(f => f.Length).Returns(1024);
        file.SetupGet(f => f.ContentType).Returns("image/png");

        var sink = new LogSink();
        var handler = new UploadFile.Handler(uploadService.Object, sink.Logger<UploadFile.Handler>());

        var result = await handler.Handle(new UploadFile.Command(file.Object, "profile-picture"), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("UploadFile.Error");
        result.Error.Message.Should().NotContain(secretError);
        result.Error.Message.Should().Be("Failed to upload file. Please try again.");

        sink.Entries.Should().Contain(e => e.Level == LogLevel.Error && e.Exception!.Contains(secretError));
    }
}
